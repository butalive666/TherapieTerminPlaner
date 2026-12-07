using System.Security.Cryptography;
using System.Text;
using MailKit;
using MailKit.Net.Imap;
using MimeKit;

namespace TherapieTerminPlaner
{
    /// <summary>
    /// Mailabruf, regelbasierte Auswertung und Postausgang. Logik 1:1 aus MainForm
    /// (MainForm.cs / MainForm.MailAutomation.cs) der WinForms-Version übernommen,
    /// aber ohne Abhängigkeit zur Oberfläche.
    /// </summary>
    public sealed class MailWorkflowService
    {
        public const int MaxMailsPerSendRun = 5;
        private const int AnalysisVersion = 2;

        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeTaskGenerationService _taskGenerationService = new();
        private readonly MailHistoryStore _mailHistoryStore = new();
        private readonly MailService _mailService = new();
        private readonly SemaphoreSlim _replyImportLock = new(1, 1);
        private List<PracticeEntry> _practices = new();

        public List<MailAnalysisResult> LastMailAnalysisResults { get; } = new();
        public bool IsSendingOutbox { get; private set; }
        public bool IsResetting { get; set; }
        public DateTime OutboxRetryAfter { get; set; }
        public SemaphoreSlim ReplyImportLock => _replyImportLock;

        public IReadOnlyList<PracticeEntry> Practices => _practices;

        public void ReloadPractices()
        {
            _practices = _practiceDataStore.LoadPractices();
            foreach (PracticeEntry practice in _practices)
            {
                PracticeRules.NormalizePracticeDates(practice);
                practice.Prioritaet = PracticeRules.CalculatePriority(practice);
            }
        }

        public int EnsureInitialTasksForAllPractices()
        {
            return _taskGenerationService.EnsureInitialTasks(_practiceDataStore.LoadPractices());
        }

        private static int LoadWaitingListFollowUpDays()
        {
            try
            {
                return Math.Clamp(new AppSettingsStore().Load().Workflow.WaitingListFollowUpDays, 1, 365);
            }
            catch
            {
                return 30;
            }
        }

        // ---------------------------------------------------------------- Abruf

        public async Task<int> ImportPracticeRepliesAsync(MailSettings settings, string password, CancellationToken token)
        {
            await _replyImportLock.WaitAsync(token);
            try
            {
                if (IsResetting) return 0;
                ReloadPractices();
                List<MailInboxMessage> messages = await FetchNewMailsAsync(settings, password, token);
                token.ThrowIfCancellationRequested();
                ReloadPractices();
                int analyzed = AnalyzePracticeReplies(messages);
                if (analyzed > 0)
                {
                    EnsureInitialTasksForAllPractices();
                }

                return analyzed;
            }
            finally
            {
                _replyImportLock.Release();
            }
        }

        private async Task<List<MailInboxMessage>> FetchNewMailsAsync(
            MailSettings mailSettings, string password, CancellationToken cancellationToken = default)
        {
            List<MailInboxMessage> messages = new();
            Dictionary<string, PracticeEntry> contactedPracticesByEmail = BuildContactedPracticesByEmail();
            DateTimeOffset? mailCutoff = LocalDataReset.ReadMailCutoff();

            MailDiagnostics.Write(MailDebugArea.Empfang,
                $"Neue Mails abrufen – {contactedPracticesByEmail.Count} kontaktierte Praxisadresse(n) bekannt.");

            HashSet<string> loadedMessageIds = new(StringComparer.OrdinalIgnoreCase);
            HashSet<string> loadedImapUids = new(StringComparer.OrdinalIgnoreCase);
            HashSet<string> loadedFingerprints = new(StringComparer.OrdinalIgnoreCase);

            foreach (MailHistoryEntry historyEntry in _mailHistoryStore.Load())
            {
                if (!string.Equals(historyEntry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                AddIfNotEmpty(loadedMessageIds, historyEntry.SourceMessageId);
                AddIfNotEmpty(loadedImapUids, historyEntry.SourceImapUid);
                AddIfNotEmpty(loadedFingerprints, historyEntry.SourceFingerprint);
                if (string.IsNullOrWhiteSpace(historyEntry.SourceFingerprint))
                {
                    AddIfNotEmpty(loadedFingerprints,
                        BuildMailFingerprint(historyEntry.From, historyEntry.Subject, historyEntry.SentOrReceivedAt));
                }
            }

            using ImapClient imapClient = await _mailService.OpenInboxAsync(
                mailSettings, password, FolderAccess.ReadOnly, cancellationToken);

            if (imapClient.Inbox.Count == 0)
            {
                return messages;
            }

            IList<IMessageSummary> summaries = await imapClient.Inbox.FetchAsync(0, -1,
                MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.InternalDate,
                cancellationToken);

            int unrelated = 0;
            int duplicates = 0;
            int unassignedDeliveryReports = 0;
            foreach (IMessageSummary summary in summaries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (mailCutoff is { } cutoff && (summary.InternalDate ?? summary.Envelope?.Date) is { } received &&
                    received <= cutoff)
                {
                    continue;
                }

                MailboxAddress? fromMailbox = summary.Envelope?.From.Mailboxes.FirstOrDefault();
                string fromAddress = fromMailbox?.Address?.Trim() ?? "";
                string normalizedFromAddress = PracticeRules.NormalizeEmailAddress(fromAddress);
                bool isFromContactedPractice = !string.IsNullOrWhiteSpace(normalizedFromAddress) &&
                    contactedPracticesByEmail.ContainsKey(normalizedFromAddress);
                bool isLikelyDeliveryStatusMessage = IsLikelyDeliveryStatusMessage(fromAddress, summary.Envelope?.Subject ?? "");

                string messageId = summary.Envelope?.MessageId ?? "";
                string imapUid = $"{mailSettings.ImapHost}:{mailSettings.ImapPort}|{mailSettings.UserName}|" +
                    $"{imapClient.Inbox.UidValidity}:{summary.UniqueId.Id}";
                string subject = summary.Envelope?.Subject ?? "";
                string dateSortTimestamp = GetMailSummarySortTimestamp(summary);
                string sourceFingerprint = BuildMailFingerprint(fromAddress, subject, dateSortTimestamp);

                if (IsAlreadyLoadedMail(loadedMessageIds, loadedImapUids, loadedFingerprints, messageId, imapUid, sourceFingerprint))
                {
                    duplicates++;
                    continue;
                }

                using MimeMessage message = await imapClient.Inbox.GetMessageAsync(summary.UniqueId, cancellationToken);
                MailboxAddress? loadedFromMailbox = message.From.Mailboxes.FirstOrDefault();

                string loadedMessageId = message.MessageId ?? messageId;
                string loadedDateText = DateTextFormatter.FormatDate(message.Date.LocalDateTime);
                string loadedSortTimestamp = DateTextFormatter.FormatSortTimestamp(message.Date.LocalDateTime);
                string loadedBodyText = _mailService.GetReadableMailBody(message);
                string loadedFingerprint = BuildMailFingerprint(loadedFromMailbox?.Address ?? fromAddress,
                    message.Subject ?? subject, loadedSortTimestamp);

                bool canAssignToPractice = isFromContactedPractice;
                if (!canAssignToPractice && isLikelyDeliveryStatusMessage)
                {
                    canAssignToPractice = TryFindContactedPracticeReferencedInMail(
                        message.Subject ?? subject, loadedBodyText, contactedPracticesByEmail, out _);
                    if (!canAssignToPractice) unassignedDeliveryReports++;
                }

                MailInboxMessage inboxMessage = new()
                {
                    CanAssignToPractice = canAssignToPractice,
                    FromName = loadedFromMailbox?.Name ?? fromMailbox?.Name ?? "",
                    FromAddress = loadedFromMailbox?.Address ?? fromAddress,
                    Subject = message.Subject ?? "",
                    DateText = loadedDateText,
                    SortTimestamp = loadedSortTimestamp,
                    BodyText = loadedBodyText,
                    MessageId = loadedMessageId,
                    ImapUid = imapUid,
                    SourceFingerprint = loadedFingerprint
                };

                if (message.Attachments.Any() && FindPossiblePracticeForMail(inboxMessage) is { } documentPractice &&
                    !string.Equals(documentPractice.Status, "Archiv", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(PracticeRules.NormalizeEmailAddress(documentPractice.Email),
                        PracticeRules.NormalizeEmailAddress(inboxMessage.FromAddress), StringComparison.OrdinalIgnoreCase))
                {
                    List<SavedPracticeAttachment> attachments = await Task.Run(
                        () => PracticeAttachmentStore.Save(message, documentPractice, cancellationToken), cancellationToken);
                    inboxMessage.AttachmentPaths = attachments.Select(attachment => attachment.Path)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    inboxMessage.AttachmentFileNames = attachments.Select(attachment => attachment.FileName).ToList();
                    inboxMessage.CanAssignToPractice |= attachments.Count > 0;
                }

                if (!inboxMessage.CanAssignToPractice) unrelated++;
                messages.Add(inboxMessage);
                MailDiagnostics.Write(MailDebugArea.Empfang,
                    $"Zur Auswertung geladen – UID {summary.UniqueId.Id}, {inboxMessage.FromAddress} – " +
                    $"{MailDiagnostics.OneLine(inboxMessage.Subject, 200)}, {inboxMessage.AttachmentPaths.Count} gespeicherte Anhangdatei(en) zugeordnet." +
                    MailDiagnostics.Reference(inboxMessage.MessageId, inboxMessage.ImapUid));

                AddIfNotEmpty(loadedMessageIds, loadedMessageId);
                AddIfNotEmpty(loadedImapUids, imapUid);
                AddIfNotEmpty(loadedFingerprints, loadedFingerprint);
            }

            MailDiagnostics.Write(MailDebugArea.Empfang,
                $"{summaries.Count} Nachricht(en) geprüft, {messages.Count} neu, {duplicates} bereits erfasst, " +
                $"{unrelated} ohne Praxiszuordnung, darunter {unassignedDeliveryReports} unzugeordnete Zustellmeldungen.");
            return messages;
        }

        private Dictionary<string, PracticeEntry> BuildContactedPracticesByEmail()
        {
            Dictionary<string, PracticeEntry> practicesByEmail = new(StringComparer.OrdinalIgnoreCase);
            List<MailHistoryEntry> historyEntries = _mailHistoryStore.Load();

            foreach (PracticeEntry practice in _practices)
            {
                string normalizedEmail = PracticeRules.NormalizeEmailAddress(practice.Email);
                if (string.IsNullOrWhiteSpace(normalizedEmail))
                {
                    continue;
                }

                bool hasBeenContacted =
                    !string.IsNullOrWhiteSpace(practice.ErsteAnfrageAm) ||
                    !string.IsNullOrWhiteSpace(practice.LetzteAnfrageAm) ||
                    historyEntries.Any(entry =>
                        string.Equals(entry.Direction, "Ausgehend", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(entry.PracticeKey, MailHistoryStore.CreatePracticeKey(practice), StringComparison.OrdinalIgnoreCase));

                if (hasBeenContacted)
                {
                    practicesByEmail[normalizedEmail] = practice;
                }
            }

            return practicesByEmail;
        }

        private static string GetMailSummarySortTimestamp(IMessageSummary summary)
        {
            if (summary.Envelope?.Date != null)
                return DateTextFormatter.FormatSortTimestamp(summary.Envelope.Date.Value.LocalDateTime);
            if (summary.InternalDate != null)
                return DateTextFormatter.FormatSortTimestamp(summary.InternalDate.Value.LocalDateTime);
            return "";
        }

        private static bool IsAlreadyLoadedMail(HashSet<string> loadedMessageIds, HashSet<string> loadedImapUids,
            HashSet<string> loadedFingerprints, string messageId, string imapUid, string sourceFingerprint)
        {
            return (!string.IsNullOrWhiteSpace(imapUid) && loadedImapUids.Contains(imapUid)) ||
                (string.IsNullOrWhiteSpace(messageId)
                    ? !string.IsNullOrWhiteSpace(sourceFingerprint) && loadedFingerprints.Contains(sourceFingerprint)
                    : loadedMessageIds.Contains(messageId));
        }

        private static bool TryFindContactedPracticeReferencedInMail(string subject, string bodyText,
            Dictionary<string, PracticeEntry> contactedPracticesByEmail, out PracticeEntry? practice)
        {
            string searchableText = ((subject ?? "") + "\n" + (bodyText ?? "")).ToLowerInvariant();
            foreach (KeyValuePair<string, PracticeEntry> contactedPractice in contactedPracticesByEmail)
            {
                if (!string.IsNullOrWhiteSpace(contactedPractice.Key) &&
                    searchableText.Contains(contactedPractice.Key.ToLowerInvariant()))
                {
                    practice = contactedPractice.Value;
                    return true;
                }
            }

            practice = null;
            return false;
        }

        private static bool IsLikelyDeliveryStatusMessage(string fromAddress, string subject)
        {
            string normalizedFrom = PracticeRules.NormalizeEmailAddress(fromAddress);
            string normalizedSubject = (subject ?? "").Trim().ToLowerInvariant();

            bool deliverySender = normalizedFrom.Contains("mailer-daemon") || normalizedFrom.Contains("postmaster") ||
                normalizedFrom.Contains("mail delivery") || normalizedFrom.Contains("delivery-status");
            bool deliverySubject = normalizedSubject.Contains("undelivered") || normalizedSubject.Contains("unzustellbar") ||
                normalizedSubject.Contains("delivery status") || normalizedSubject.Contains("mail delivery failed") ||
                normalizedSubject.Contains("zustellung fehlgeschlagen");
            return deliverySender && deliverySubject;
        }

        private static string BuildMailFingerprint(string fromAddress, string subject, string dateText)
        {
            return $"{PracticeRules.NormalizeEmailAddress(fromAddress)}|{(subject ?? "").Trim()}|{(dateText ?? "").Trim()}";
        }

        private static void AddIfNotEmpty(HashSet<string> values, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                values.Add(value.Trim());
            }
        }

        // ---------------------------------------------------------------- Auswertung

        private int AnalyzePracticeReplies(List<MailInboxMessage> fetchedMessages)
        {
            int waitingListFollowUpDays = LoadWaitingListFollowUpDays();
            MailDiagnostics.Write(MailDebugArea.Auswertung, $"Auswertung startet mit {fetchedMessages.Count} neu geladenen Nachricht(en).");
            LastMailAnalysisResults.Clear();
            RuleBasedMailAnalyzer analyzer = new();
            PracticeMailTaskService taskService = new(_taskStore);
            List<MailHistoryEntry> existing = _mailHistoryStore.Load().Where(entry => entry.Direction == "Eingehend").ToList();

            foreach (MailInboxMessage mail in fetchedMessages.OrderBy(mail =>
                         DateTextFormatter.ParseSortTimestamp(mail.SortTimestamp) ?? MailActionRecognition.GetMailDate(mail)))
            {
                PracticeEntry? practice = mail.CanAssignToPractice ? FindPossiblePracticeForMail(mail) : null;
                if (string.Equals(practice?.Status, "Archiv", StringComparison.OrdinalIgnoreCase)) practice = null;

                string identity = !string.IsNullOrWhiteSpace(mail.MessageId) ? mail.MessageId :
                    !string.IsNullOrWhiteSpace(mail.ImapUid) ? mail.ImapUid : mail.SourceFingerprint;
                string historyId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{practice?.Id}|{identity}")));

                MailHistoryEntry entry = new()
                {
                    Id = historyId,
                    PracticeKey = practice?.Id ?? "",
                    PracticeName = practice?.Name ?? "",
                    PracticeEmail = practice?.Email ?? "",
                    Direction = "Eingehend",
                    From = FormatMailSender(mail),
                    Subject = mail.Subject,
                    BodyText = practice == null ? "" : mail.BodyText,
                    SentOrReceivedAt = mail.DateText,
                    SortTimestamp = mail.SortTimestamp,
                    SourceMessageId = mail.MessageId,
                    SourceImapUid = mail.ImapUid,
                    SourceFingerprint = mail.SourceFingerprint,
                    AttachmentFileNames = mail.AttachmentFileNames.ToList(),
                    AttachmentPaths = mail.AttachmentPaths.ToList()
                };
                Process(entry, mail, practice, fromHistory: false);
                existing.Add(entry);
            }

            // Fehlende Erstauswertungen und betroffene Terminaufgaben aus der vorherigen Version nachziehen.
            HashSet<string> oldConfirmations = existing.Any(entry => entry.TaskAnalysisVersion == 1)
                ? _taskStore.LoadOpenTasks()
                    .Where(task => task.Type == PracticeTaskTypes.ConfirmAppointment && task.Channel == "Mail" &&
                                   task.Source == PracticeMailTaskService.Source &&
                                   task.Status is PracticeTaskStatus.Open or PracticeTaskStatus.Waiting)
                    .Select(task => task.Id).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : new(StringComparer.OrdinalIgnoreCase);
            var unprocessedLatest = existing.Where(entry => !string.IsNullOrWhiteSpace(entry.PracticeKey))
                .GroupBy(entry => entry.PracticeKey, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.OrderByDescending(GetHistoryDate).First())
                .Where(entry => entry.TaskAnalysisVersion == 0);
            var candidatesForCorrection = existing.Where(entry => entry.TaskAnalysisVersion == 1 &&
                oldConfirmations.Contains($"{entry.Id}-{PracticeTaskTypes.ConfirmAppointment}"));
            foreach (MailHistoryEntry entry in unprocessedLatest.Concat(candidatesForCorrection).ToList())
            {
                PracticeEntry? practice = FindPracticeForHistoryEntry(entry);
                if (practice == null || string.Equals(practice.Status, "Archiv", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Process(entry, new MailInboxMessage
                {
                    FromAddress = PracticeRules.NormalizeEmailAddress(entry.From),
                    Subject = entry.Subject,
                    BodyText = entry.BodyText,
                    DateText = entry.SentOrReceivedAt,
                    SortTimestamp = entry.SortTimestamp,
                    MessageId = entry.SourceMessageId,
                    ImapUid = entry.SourceImapUid,
                    SourceFingerprint = entry.SourceFingerprint
                }, practice, fromHistory: true);
            }

            MailDiagnostics.Write(MailDebugArea.Auswertung, $"Auswertung beendet, {LastMailAnalysisResults.Count} Nachricht(en) im Praxisverlauf gespeichert.");
            return LastMailAnalysisResults.Count;

            void Process(MailHistoryEntry entry, MailInboxMessage mail, PracticeEntry? practice, bool fromHistory)
            {
                MailAnalysisResult result = analyzer.Analyze(mail, practice);
                string reference = MailDiagnostics.Reference(mail.MessageId, mail.ImapUid);
                if (MailDiagnostics.IsEnabled)
                {
                    MailDiagnostics.Write(MailDebugArea.Auswertung,
                        $"{(fromHistory ? "Nachträglich aus dem Praxisverlauf" : "Neue Nachricht")} – {practice?.Name ?? "ohne Praxiszuordnung"} – " +
                        $"{MailDiagnostics.OneLine(mail.Subject, 200)}.{reference}");
                    MailDiagnostics.Write(MailDebugArea.Auswertung,
                        $"Schlüsselwortanalyse – {result.Category}, Vertrauenswert {result.Confidence}" +
                        $"{(result.IsAmbiguous ? ", mehrdeutig" : "")}. {result.Reason}{reference}");
                    foreach (MailAnalysisKeywordHit hit in result.KeywordHits)
                    {
                        MailDiagnostics.Write(MailDebugArea.Auswertung,
                            $"Regeltreffer – „{MailDiagnostics.OneLine(hit.Keyword, 100)}“, {hit.Category}, " +
                            $"{hit.Weight:+0;-0;0} Punkte. {MailDiagnostics.OneLine(hit.Comment, 160)}{reference}");
                    }
                    foreach (MailActionFinding action in result.Actions)
                    {
                        string date = action.Date is { } value ? $", Datum {value:dd.MM.yyyy HH:mm}" : "";
                        string condition = action.WaitForDocuments ? ", wartet auf Unterlagenbestätigung" : "";
                        MailDiagnostics.Write(MailDebugArea.Auswertung,
                            $"Kernaussage – {action.Kind}, {action.Weight} Punkte{date}{condition}. " +
                            $"„{MailDiagnostics.OneLine(action.Evidence, 180)}“{reference}");
                    }
                    if (result.Actions.Count == 0)
                        MailDiagnostics.Write(MailDebugArea.Auswertung, $"Keine handlungsrelevante Kernaussage erkannt.{reference}");
                    if (result.DetectedOfficeHours.Count > 0)
                        MailDiagnostics.Write(MailDebugArea.Auswertung,
                            $"{result.DetectedOfficeHours.Count} Hinweis(e) auf Erreichbarkeit erkannt.{reference}");
                }

                DateTime? lastReply = PracticeRules.TryParseDate(practice?.LetzteAntwortAm ?? "");
                if (practice != null && fromHistory && entry.TaskAnalysisVersion == 1)
                {
                    if (!taskService.CorrectExistingPhoneConfirmation(practice, result, entry.Id, DateTime.Now))
                    {
                        entry.TaskAnalysisVersion = AnalysisVersion;
                        _mailHistoryStore.Update(entry);
                        return;
                    }

                    if (practice.NaechsteAktion == "Terminangebot prüfen" &&
                        (!lastReply.HasValue || MailActionRecognition.GetMailDate(mail) >= lastReply.Value.Date))
                    {
                        practice.NaechsteAktion = PracticeMailTaskService.PhoneConfirmationTitle;
                        _practiceDataStore.SavePractices(new[] { practice });
                    }
                }
                else if (practice != null && (!lastReply.HasValue || MailActionRecognition.GetMailDate(mail) >= lastReply.Value.Date))
                {
                    taskService.Apply(practice, result, entry.Id, waitingListFollowUpDays, DateTime.Now);
                    practice.Prioritaet = PracticeRules.CalculatePriority(practice);
                    _practiceDataStore.SavePractices(new[] { practice });
                    MailDiagnostics.Write(MailDebugArea.Aufgaben,
                        $"Praxisstatus nach Auswertung – {practice.Status}. Nächste Aktion – {practice.NaechsteAktion}." +
                        (result.AssignedTasks.Count == 0 ? " Keine neue Aufgabe zugewiesen." : "") + reference);
                }
                else if (practice != null)
                {
                    MailDiagnostics.Write(MailDebugArea.Aufgaben,
                        $"Ältere Antwort nur im Verlauf erfasst, es liegt bereits eine neuere Praxisantwort vor.{reference}");
                }

                if (practice != null && result.Category is not (MailAnalysisCategory.Eingangsbestaetigung or MailAnalysisCategory.Unzustellbar) &&
                    !result.Actions.Any(action => action.Kind == MailActionKind.DeliveryFailure) &&
                    DateTextFormatter.ParseSortTimestamp(entry.SortTimestamp) is DateTime receivedAt &&
                    _taskStore.CompleteWaitingForPracticeMail(practice.Id, receivedAt.ToLocalTime(), DateTime.Now) > 0)
                {
                    result.AssignedTasks.Add("Warten auf Mailantwort beendet");
                }

                entry.MailType = result.Category.ToString();
                entry.AnalysisSummary = string.Join(" | ", new[]
                {
                    result.MatchedText,
                    result.Actions.Count == 0 ? "" : "Erkannte Aussagen: " +
                        string.Join(", ", result.Actions.Select(action => $"{action.Kind} ({action.Weight} Punkte)")),
                    result.AssignedTasks.Count == 0 ? "" : "Aufgaben: " + string.Join(", ", result.AssignedTasks)
                }.Where(text => !string.IsNullOrWhiteSpace(text)));
                entry.TaskAnalysisVersion = AnalysisVersion;
                _mailHistoryStore.Update(entry);
                LastMailAnalysisResults.Add(result);
            }

            static DateTime GetHistoryDate(MailHistoryEntry entry) =>
                DateTextFormatter.ParseSortTimestamp(entry.SortTimestamp) ??
                MailActionRecognition.GetMailDate(new MailInboxMessage { DateText = entry.SentOrReceivedAt });
        }

        public PracticeEntry? FindPossiblePracticeForMail(MailInboxMessage mail)
        {
            string fromAddress = (mail.FromAddress ?? "").Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(fromAddress))
            {
                List<PracticeEntry> emailMatches = _practices.Where(practice =>
                    !string.IsNullOrWhiteSpace(practice.Email) &&
                    practice.Email.Trim().Equals(fromAddress, StringComparison.OrdinalIgnoreCase)).ToList();
                if (emailMatches.Count == 1)
                {
                    return emailMatches[0];
                }
            }

            string searchableMailText = ((mail.Subject ?? "") + "\n" + (mail.BodyText ?? "")).ToLowerInvariant();
            List<PracticeEntry> referencedEmailMatches = _practices.Where(practice =>
                    !string.IsNullOrWhiteSpace(practice.Email) &&
                    searchableMailText.Contains(practice.Email.Trim().ToLowerInvariant()))
                .Take(2).ToList();
            if (referencedEmailMatches.Count == 1)
            {
                return referencedEmailMatches[0];
            }

            List<PracticeEntry> nameMatches = _practices.Where(practice =>
                    !string.IsNullOrWhiteSpace(practice.Name) &&
                    searchableMailText.Contains(practice.Name.Trim().ToLowerInvariant()))
                .Take(2).ToList();
            return nameMatches.Count == 1 ? nameMatches[0] : null;
        }

        private static string FormatMailSender(MailInboxMessage mail)
        {
            if (!string.IsNullOrWhiteSpace(mail.FromName) && !string.IsNullOrWhiteSpace(mail.FromAddress))
                return $"{mail.FromName} <{mail.FromAddress}>";
            if (!string.IsNullOrWhiteSpace(mail.FromAddress))
                return mail.FromAddress;
            return "(unbekannter Absender)";
        }

        public PracticeEntry? FindPracticeForHistoryEntry(MailHistoryEntry historyEntry)
        {
            return _practices.FirstOrDefault(practice =>
                string.Equals(MailHistoryStore.CreatePracticeKey(practice), historyEntry.PracticeKey, StringComparison.OrdinalIgnoreCase));
        }

        // ---------------------------------------------------------------- Postausgang

        public List<MailActionItem> CreateQueuedReplyMailActions()
        {
            List<MailActionItem> actions = new();
            foreach (MailHistoryEntry queuedEntry in _mailHistoryStore.LoadQueuedOutgoingReplies())
            {
                PracticeEntry? practice = FindPracticeForHistoryEntry(queuedEntry);
                string address = string.IsNullOrWhiteSpace(queuedEntry.To)
                    ? practice?.Email ?? queuedEntry.PracticeEmail : queuedEntry.To.Trim();
                if (string.IsNullOrWhiteSpace(address))
                {
                    continue;
                }

                actions.Add(new MailActionItem
                {
                    Practice = practice,
                    ShouldSend = !queuedEntry.RequiresManualRetry,
                    RequiresManualRetry = queuedEntry.RequiresManualRetry,
                    Aktion = "Antwort senden",
                    PraxisName = practice?.Name ?? queuedEntry.PracticeName,
                    Ort = practice?.Ort ?? "",
                    Email = address,
                    Status = practice?.Status ?? "",
                    Mailart = string.IsNullOrWhiteSpace(queuedEntry.MailType) ? "Individuelle Antwort" : queuedEntry.MailType,
                    Grund = queuedEntry.OutboxStatus,
                    FaelligSeit = queuedEntry.SentOrReceivedAt,
                    SubjectOverride = queuedEntry.Subject,
                    BodyOverride = queuedEntry.BodyText,
                    AttachmentPaths = queuedEntry.AttachmentPaths.ToList(),
                    QueuedHistoryEntryId = queuedEntry.Id,
                    ReplyToHistoryEntryId = queuedEntry.ReplyToHistoryEntryId,
                    InReplyToMessageId = queuedEntry.InReplyToMessageId,
                    Priority = 980
                });
            }

            return actions;
        }

        public List<MailHistoryEntry> LoadSentMails() => _mailHistoryStore.LoadSentMails();

        /// <summary>Sendet einen Stapel. Liefert null, wenn gerade nicht gesendet werden darf.</summary>
        public async Task<MailSendBatchResult?> RunOutboxBatchAsync(IReadOnlyList<MailActionItem> batch, Action<int, int, string>? progress)
        {
            if (IsResetting || IsSendingOutbox) return null;
            IsSendingOutbox = true;
            try
            {
                MailSettings settings = new AppSettingsStore().Load().Mail;
                string password = MailService.GetConfiguredSmtpPassword(settings);
                List<MailSendItem> items = batch.Select(action => new MailSendItem(
                    action.PraxisName, action.Email,
                    () => CreateMimeMessageForAction(action, settings),
                    message => AddOutgoingMailHistory(action, message),
                    () => MarkQueuedMailAsSending(action))).ToList();

                MailSendBatchResult result = await _mailService.SendBatchAsync(settings, password, items, p =>
                {
                    int number = p.Index + 1;
                    string text = p.Phase switch
                    {
                        MailSendPhase.Sending => $"Sende {number} von {items.Count}: {p.RecipientName}",
                        MailSendPhase.Sent => $"Gesendet {number} von {items.Count}: {p.RecipientName}",
                        MailSendPhase.Failed => $"Fehler bei Mail {number} von {items.Count}: {p.RecipientName}",
                        MailSendPhase.Waiting => $"Nächste Mail in {p.SecondsUntilNext} Sekunden.",
                        _ => ""
                    };
                    progress?.Invoke(p.Phase is MailSendPhase.Sending or MailSendPhase.Waiting ? p.Index : number, items.Count, text);
                });

                foreach (MailSendFailure failure in result.Failures)
                {
                    SaveOutboxFailure(batch[failure.ItemIndex], failure.ErrorMessage, failure.CanRetryAutomatically);
                }
                foreach (MailSendFailure failure in result.RecordingFailures)
                {
                    SaveOutboxFailure(batch[failure.ItemIndex],
                        $"Vom SMTP-Server angenommen. Die lokale Speicherung ist fehlgeschlagen. {failure.ErrorMessage}", false);
                }

                bool failed = result.FailureCount > 0 || result.RecordingFailures.Count > 0 || result.StoppedEarly;
                if (failed) OutboxRetryAfter = DateTime.Now.AddMinutes(1);
                return result;
            }
            catch (Exception error)
            {
                OutboxRetryAfter = DateTime.Now.AddMinutes(1);
                MailDiagnostics.Failure(MailDebugArea.Versand, "Postausgang konnte nicht gesendet werden", error);
                throw;
            }
            finally
            {
                IsSendingOutbox = false;
            }
        }

        private MimeMessage CreateMimeMessageForAction(MailActionItem action, MailSettings settings)
        {
            if (string.IsNullOrWhiteSpace(action.SubjectOverride) || string.IsNullOrWhiteSpace(action.BodyOverride))
            {
                throw new InvalidOperationException("Im Entwurf fehlt der Betreff oder der Mailtext.");
            }

            MimeMessage message = _mailService.CreateMessage(settings, action.PraxisName, action.Email,
                action.SubjectOverride, action.BodyOverride, action.AttachmentPaths);
            if (message.Attachments.Count() != action.AttachmentPaths.Count)
            {
                message.Dispose();
                throw new InvalidOperationException("Mindestens ein ausgewählter Anhang ist nicht mehr verfügbar.");
            }

            string replyId = action.InReplyToMessageId;
            if (string.IsNullOrWhiteSpace(replyId) && action.Practice != null &&
                !string.IsNullOrWhiteSpace(action.ReplyToHistoryEntryId))
            {
                MailHistoryEntry? source = _mailHistoryStore.LoadForPractice(action.Practice)
                    .FirstOrDefault(entry => entry.Id == action.ReplyToHistoryEntryId);
                replyId = source?.SourceMessageId ?? "";
            }

            if (!string.IsNullOrWhiteSpace(replyId))
            {
                message.InReplyTo = replyId;
                message.References.Add(replyId);
            }

            return message;
        }

        private void AddOutgoingMailHistory(MailActionItem action, MimeMessage message)
        {
            MailHistoryEntry queued = FindQueuedMail(action)
                ?? throw new InvalidOperationException("Der vorbereitete Maileintrag konnte nicht gefunden werden.");
            _mailHistoryStore.RecordSentMail(action.Practice, message, action.Mailart, DateTime.Now,
                queuedEntry: queued, attachmentPaths: action.AttachmentPaths);
        }

        private MailHistoryEntry? FindQueuedMail(MailActionItem action)
        {
            return (action.Practice == null ? null : _mailHistoryStore.LoadForPractice(action.Practice)
                       .FirstOrDefault(entry => entry.IsQueuedForSend && entry.Id == action.QueuedHistoryEntryId))
                   ?? _mailHistoryStore.LoadQueuedOutgoingReplies().FirstOrDefault(entry => entry.Id == action.QueuedHistoryEntryId);
        }

        private void MarkQueuedMailAsSending(MailActionItem action)
        {
            MailHistoryEntry entry = FindQueuedMail(action)
                ?? throw new InvalidOperationException("Die Mail ist nicht mehr im Postausgang.");
            entry.RequiresManualRetry = true;
            entry.OutboxStatus = "Versand unterbrochen oder noch unklar. Vor einem erneuten Versand prüfen.";
            _mailHistoryStore.Update(entry);
        }

        private void SaveOutboxFailure(MailActionItem action, string error, bool retryAutomatically)
        {
            try
            {
                MailHistoryEntry? entry = FindQueuedMail(action);
                if (entry == null) return;
                entry.RequiresManualRetry = !retryAutomatically;
                entry.OutboxStatus = error;
                _mailHistoryStore.Update(entry);
            }
            catch (Exception storageError)
            {
                MailDiagnostics.Failure(MailDebugArea.Versand, "Versandfehler konnte nicht gespeichert werden", storageError);
            }
        }

        /// <summary>Bereitet eine Antwort auf eine Posteingangsnachricht vor (Quelle für den Antwortentwurf).</summary>
        public (PracticeEntry? Practice, MailHistoryEntry Source, MailboxAddress? Recipient) PrepareInboxReply(MimeMessage message)
        {
            MailboxAddress? sender = message.From.Mailboxes.FirstOrDefault();
            MailboxAddress? recipient = message.ReplyTo.Mailboxes.FirstOrDefault() ?? sender;
            PracticeEntry? practice = _practices.FirstOrDefault(entry =>
                string.Equals(PracticeRules.NormalizeEmailAddress(entry.Email), sender?.Address, StringComparison.OrdinalIgnoreCase));
            MailHistoryEntry source = new()
            {
                Subject = message.Subject ?? "",
                BodyText = _mailService.GetReadableMailBody(message),
                SourceMessageId = message.MessageId ?? ""
            };
            return (practice, source, recipient);
        }

        public void AppendHistory(MailHistoryEntry entry) => _mailHistoryStore.Append(entry);
    }
}
