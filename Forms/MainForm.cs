using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.VisualBasic.FileIO;
using System.Text.Json;
using System.Net;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using MimeKit;

namespace TherapieTerminPlaner
{
    public partial class MainForm : Form
    {
        private readonly BindingList<PracticeEntry> _practices = new();
        private readonly BindingList<PracticeEntry> _visiblePractices = new();
        private readonly BindingList<MailActionItem> _mailActions = new();

        private readonly List<MailAnalysisResult> _lastMailAnalysisResults = new();

        private int _noResponseFollowUpDays = 14;
        private int _waitingListFollowUpDays = 30;
        private const int MaxMailsPerSendRun = 5;
        private bool _sendingOutbox;
        private MailDebugForm? _mailDebugForm;

        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeTaskGenerationService _taskGenerationService = new();
        private readonly MailHistoryStore _mailHistoryStore = new();
        private readonly MailService _mailService = new();
        private readonly SemaphoreSlim _replyImportLock = new(1, 1);

        private string _firstContactSubject = "Anfrage ADHS-Diagnostik und Behandlung";

        private string _firstContactTemplate =
            "Sehr geehrte Damen und Herren,\r\n\r\n" +
            "ich suche eine Möglichkeit zur ADHS-Diagnostik im Erwachsenenalter sowie gegebenenfalls eine anschließende ärztliche Behandlung.\r\n\r\n" +
            "Können Sie mir mitteilen, ob Ihre Praxis aktuell entsprechende Diagnostik anbietet und ob eine Aufnahme neuer Patientinnen und Patienten möglich ist?\r\n\r\n" +
            "Falls ja, würde mich interessieren:\r\n" +
            "- mit welcher Wartezeit ungefähr zu rechnen ist\r\n" +
            "- ob gesetzlich Versicherte, privat Versicherte oder Selbstzahler aufgenommen werden\r\n" +
            "- ob vorab Unterlagen benötigt werden\r\n\r\n" +
            "Mit freundlichen Grüßen\r\n";

        private string _followUpSubject = "Nachfrage zur Warteliste ADHS-Diagnostik";

        private string _followUpTemplate =
            "Sehr geehrte Damen und Herren,\r\n\r\n" +
            "ich hatte Sie zuletzt am {LetzteAnfrageAm} bezüglich einer ADHS-Diagnostik im Erwachsenenalter kontaktiert.\r\n\r\n" +
            "Da mir mitgeteilt wurde, dass es eine Warteliste bzw. längere Wartezeit gibt, wollte ich freundlich nachfragen, ob sich inzwischen eine Möglichkeit für einen Termin oder eine Aufnahme ergeben hat.\r\n\r\n" +
            "Der bisherige Stand war:\r\n" +
            "{WartezeitOderTermin}\r\n\r\n" +
            "Ich würde mich über eine kurze Rückmeldung freuen.\r\n\r\n" +
            "Mit freundlichen Grüßen\r\n";

        private string _noResponseFollowUpSubject = "Nachfrage zu meiner Anfrage zur ADHS-Diagnostik";

        private string _noResponseFollowUpTemplate =
            "Sehr geehrte Damen und Herren,\r\n\r\n" +
            "ich hatte Sie am {LetzteAnfrageAm} bezüglich einer ADHS-Diagnostik im Erwachsenenalter kontaktiert.\r\n\r\n" +
            "Da ich bisher keine Rückmeldung erhalten habe, wollte ich freundlich nachfragen, ob meine Anfrage bei Ihnen eingegangen ist und ob grundsätzlich eine Diagnostik bzw. Aufnahme möglich wäre.\r\n\r\n" +
            "Ich würde mich über eine kurze Rückmeldung freuen.\r\n\r\n" +
            "Mit freundlichen Grüßen\r\n";

        public MainForm()
        {
            InitializeComponent();

            InitializeEvents();
            Shown += (_, _) => ShowFirstStartGuide();
            InitializeMailAutomation();

            LoadWorkflowSettings();
            ApplyMailDebugSettings(LoadAppSettings().ShowMailDebugWindow, openWindow: false);
            Shown += (_, _) => ShowMailDebugWindow();
            LoadPracticesOnStartup();
            EnsureInitialTasksForAllPractices();
            RefreshTaskViews();
            RefreshMailActions();
        }

        private void InitializeEvents()
        {
            btnRawData.Click -= btnRawData_Click;
            btnRawData.Click += btnRawData_Click;

            btnSettings.Click -= btnSettings_Click;
            btnSettings.Click += btnSettings_Click;

            btnOnlineSearch.Click -= btnOnlineSearch_Click;
            btnOnlineSearch.Click += btnOnlineSearch_Click;

            tabWorkspace.DrawItem -= tabWorkspace_DrawItem;
            tabWorkspace.DrawItem += tabWorkspace_DrawItem;

            tabWorkspace.MouseDown -= tabWorkspace_MouseDown;
            tabWorkspace.MouseDown += tabWorkspace_MouseDown;
            FormClosing += (_, args) => args.Cancel |= _sendingOutbox || _resettingLocalData;
            FormClosed += (_, _) => MailDiagnostics.SetEnabled(false);
        }

        private void ApplyMailDebugSettings(bool enabled, bool openWindow)
        {
            bool changed = enabled != MailDiagnostics.IsEnabled;
            MailDiagnostics.SetEnabled(enabled);
            btnMailDebug.Visible = enabled;
            if (!enabled)
            {
                _mailDebugForm?.Close();
            }
            else if (changed && openWindow)
            {
                ShowMailDebugWindow();
            }
        }

        private void ShowMailDebugWindow()
        {
            if (!MailDiagnostics.IsEnabled) return;
            if (_mailDebugForm is { IsDisposed: false } current)
            {
                if (current.WindowState == FormWindowState.Minimized) current.WindowState = FormWindowState.Normal;
                current.Activate();
                return;
            }

            _mailDebugForm = new MailDebugForm();
            _mailDebugForm.Show(this);
        }

        private async Task<MailSendBatchResult> SendSelectedMailActionsAsync(
            IReadOnlyList<MailActionItem> actions, MailSettings settings, string password)
        {
            List<MailSendItem> items = actions.Select(action => new MailSendItem(
                action.PraxisName, action.Email,
                () => CreateMimeMessageForAction(action, settings),
                message => AddOutgoingMailHistory(action, message),
                () => MarkQueuedMailAsSending(action)
            )).ToList();

            return await _mailService.SendBatchAsync(settings, password, items, progress =>
            {
                int number = progress.Index + 1;
                string text = progress.Phase switch
                {
                    MailSendPhase.Sending => $"Sende {number} von {items.Count}: {progress.RecipientName}",
                    MailSendPhase.Sent => $"Gesendet {number} von {items.Count}: {progress.RecipientName}",
                    MailSendPhase.Failed => $"Fehler bei Mail {number} von {items.Count}: {progress.RecipientName}",
                    MailSendPhase.Waiting => $"Nächste Mail in {progress.SecondsUntilNext} Sekunden.",
                    _ => ""
                };
                UpdateMailSendProgress(progress.Phase is MailSendPhase.Sending or MailSendPhase.Waiting ? progress.Index : number,
                    items.Count, text);
            });
        }

        private void PrepareMailSendProgress(int totalCount)
        {
            int safeTotal = Math.Max(1, totalCount);

            prgMailSend.Minimum = 0;
            prgMailSend.Maximum = safeTotal;
            prgMailSend.Value = 0;

            lblMailSendStatus.Text = $"Bereit zum Versand von {totalCount} Mail(s).";
        }

        private void UpdateMailSendProgress(int completedCount, int totalCount, string statusText)
        {
            int safeTotal = Math.Max(1, totalCount);
            int safeCompleted = Math.Max(0, Math.Min(completedCount, safeTotal));

            if (prgMailSend.Maximum != safeTotal)
            {
                prgMailSend.Maximum = safeTotal;
            }

            prgMailSend.Value = safeCompleted;
            lblMailSendStatus.Text = statusText;

            prgMailSend.Refresh();
            lblMailSendStatus.Refresh();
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

        private void AppendPracticeNote(PracticeEntry practice, string note)
        {
            if (string.IsNullOrWhiteSpace(note))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(practice.Notizen))
            {
                practice.Notizen = note;
                return;
            }

            practice.Notizen += "\r\n" + note;
        }

        private void AddOutgoingMailHistory(MailActionItem action, MimeMessage message)
        {
            MailHistoryEntry queued = FindQueuedMail(action)
                ?? throw new InvalidOperationException("Der vorbereitete Maileintrag konnte nicht gefunden werden.");
            _mailHistoryStore.RecordSentMail(action.Practice, message, action.Mailart, DateTime.Now,
                queuedEntry: queued, attachmentPaths: action.AttachmentPaths);
        }

        private void PrepareInboxReply(MimeMessage message)
        {
            MailboxAddress? sender = message.From.Mailboxes.FirstOrDefault();
            MailboxAddress? recipient = message.ReplyTo.Mailboxes.FirstOrDefault() ?? sender;
            if (recipient == null)
            {
                MessageBox.Show(this, "In der Nachricht ist keine Antwortadresse enthalten.", "Posteingang",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            PracticeEntry? practice = _practices.FirstOrDefault(entry =>
                string.Equals(NormalizeEmailAddress(entry.Email), sender?.Address, StringComparison.OrdinalIgnoreCase));
            try
            {
                MailHistoryEntry source = new()
                {
                    Subject = message.Subject ?? "",
                    BodyText = _mailService.GetReadableMailBody(message),
                    SourceMessageId = message.MessageId ?? ""
                };
                using MailReplyDraftForm form = new(practice, source, recipient.Address);
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    if (practice == null)
                    {
                        form.DraftEntry.PracticeName = string.IsNullOrWhiteSpace(recipient.Name)
                            ? recipient.Address : recipient.Name;
                    }

                    _mailHistoryStore.Append(form.DraftEntry);
                    RefreshMailActionsFromChild();
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Antwort konnte nicht vorbereitet werden", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task<int> ImportPracticeRepliesAsync(MailSettings settings, string password, CancellationToken token)
        {
            await _replyImportLock.WaitAsync(token);
            try
            {
                if (_resettingLocalData) return 0;
                LoadPracticesOnStartup();
                List<MailInboxMessage> messages = await FetchNewMailsAsync(settings, password, token);
                token.ThrowIfCancellationRequested();
                LoadPracticesOnStartup();
                int analyzed = AnalyzePracticeReplies(messages);
                if (analyzed > 0)
                {
                    EnsureInitialTasksForAllPractices();
                    RefreshTaskViews();
                    RefreshMailActions();
                }
                return analyzed;
            }
            finally
            {
                _replyImportLock.Release();
            }
        }

        private async Task CheckMailAsync(bool showNoNewMessage)
        {
            CancellationToken token = _mailAutomationLifetime.Token;
            try
            {
                MailSettings settings = LoadAppSettings().Mail;
                string password = MailService.GetConfiguredImapPassword(settings);
                int analyzed = await ImportPracticeRepliesAsync(settings, password, token);
                token.ThrowIfCancellationRequested();
                if (_resettingLocalData) return;
                if (analyzed > 0 && tabWorkspace.SelectedTab == _mailInboxPage)
                {
                    await _mailInbox.RefreshAfterAutomaticCheckAsync();
                }
                if (showNoNewMessage && !token.IsCancellationRequested)
                {
                    string status = analyzed > 0 ? $"{analyzed} neue Nachricht(en) ausgewertet." : "Keine neuen Nachrichten.";
                    MessageBox.Show(this, status, "Mailabruf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception error)
            {
                if (token.IsCancellationRequested) return;
                MailDiagnostics.Failure(MailDebugArea.Empfang, "Mailabruf oder Auswertung fehlgeschlagen", error);
                _mailInbox.ShowAutomaticCheckError(error.Message);
                if (showNoNewMessage)
                {
                    MessageBox.Show(this, error.Message, "Mailabruf fehlgeschlagen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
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
                    AddIfNotEmpty(
                        loadedFingerprints,
                        BuildMailFingerprint(historyEntry.From, historyEntry.Subject, historyEntry.SentOrReceivedAt)
                    );
                }
            }

            using ImapClient imapClient = await _mailService.OpenInboxAsync(
                mailSettings, password, FolderAccess.ReadOnly, cancellationToken);

            if (imapClient.Inbox.Count == 0)
            {
                return messages;
            }

            IList<IMessageSummary> summaries = await imapClient.Inbox.FetchAsync(
                0,
                -1,
                MessageSummaryItems.UniqueId |
                MessageSummaryItems.Envelope |
                MessageSummaryItems.InternalDate,
                cancellationToken
            );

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
                string normalizedFromAddress = NormalizeEmailAddress(fromAddress);

                bool isFromContactedPractice =
                    !string.IsNullOrWhiteSpace(normalizedFromAddress) &&
                    contactedPracticesByEmail.ContainsKey(normalizedFromAddress);

                bool isLikelyDeliveryStatusMessage = IsLikelyDeliveryStatusMessage(fromAddress, summary.Envelope?.Subject ?? "");

                string messageId = summary.Envelope?.MessageId ?? "";
                string imapUid = $"{mailSettings.ImapHost}:{mailSettings.ImapPort}|{mailSettings.UserName}|" +
                    $"{imapClient.Inbox.UidValidity}:{summary.UniqueId.Id}";
                string subject = summary.Envelope?.Subject ?? "";
                string dateText = GetMailSummaryDateText(summary);
                string dateSortTimestamp = GetMailSummarySortTimestamp(summary);
                string sourceFingerprint = BuildMailFingerprint(fromAddress, subject, dateSortTimestamp);

                if (IsAlreadyLoadedMail(
                        loadedMessageIds,
                        loadedImapUids,
                        loadedFingerprints,
                        messageId,
                        imapUid,
                        sourceFingerprint))
                {
                    duplicates++;
                    continue;
                }

                using MimeMessage message = await imapClient.Inbox.GetMessageAsync(summary.UniqueId, cancellationToken);
                MailboxAddress? loadedFromMailbox = message.From.Mailboxes.FirstOrDefault();

                string loadedMessageId = message.MessageId ?? messageId;
                string loadedDateText = DateTextFormatter.FormatDate(message.Date.LocalDateTime);
                string loadedSortTimestamp = DateTextFormatter.FormatSortTimestamp(message.Date.LocalDateTime);
                string loadedBodyText = GetReadableMailBody(message);
                string loadedFingerprint = BuildMailFingerprint(
                    loadedFromMailbox?.Address ?? fromAddress,
                    message.Subject ?? subject,
                    loadedSortTimestamp
                );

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
                    string.Equals(NormalizeEmailAddress(documentPractice.Email), NormalizeEmailAddress(inboxMessage.FromAddress),
                        StringComparison.OrdinalIgnoreCase))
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
                string normalizedEmail = NormalizeEmailAddress(practice.Email);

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

        private string GetMailSummaryDateText(IMessageSummary summary)
        {
            if (summary.Envelope?.Date != null)
            {
                return DateTextFormatter.FormatDate(summary.Envelope.Date.Value.LocalDateTime);
            }

            if (summary.InternalDate != null)
            {
                return DateTextFormatter.FormatDate(summary.InternalDate.Value.LocalDateTime);
            }

            return "";
        }

        private string GetMailSummarySortTimestamp(IMessageSummary summary)
        {
            if (summary.Envelope?.Date != null)
            {
                return DateTextFormatter.FormatSortTimestamp(summary.Envelope.Date.Value.LocalDateTime);
            }

            if (summary.InternalDate != null)
            {
                return DateTextFormatter.FormatSortTimestamp(summary.InternalDate.Value.LocalDateTime);
            }

            return "";
        }

        private bool IsAlreadyLoadedMail(
            HashSet<string> loadedMessageIds,
            HashSet<string> loadedImapUids,
            HashSet<string> loadedFingerprints,
            string messageId,
            string imapUid,
            string sourceFingerprint)
        {
            return (!string.IsNullOrWhiteSpace(imapUid) && loadedImapUids.Contains(imapUid)) ||
                (string.IsNullOrWhiteSpace(messageId)
                    ? !string.IsNullOrWhiteSpace(sourceFingerprint) && loadedFingerprints.Contains(sourceFingerprint)
                    : loadedMessageIds.Contains(messageId));
        }

        private string NormalizeEmailAddress(string emailAddress)
        {
            string value = (emailAddress ?? "").Trim();
            Match angleMatch = Regex.Match(value, "<(?<email>[^>]+)>");

            if (angleMatch.Success)
            {
                value = angleMatch.Groups["email"].Value;
            }

            return value.Trim().ToLowerInvariant();
        }

        private bool TryFindContactedPracticeReferencedInMail(
            string subject,
            string bodyText,
            Dictionary<string, PracticeEntry> contactedPracticesByEmail,
            out PracticeEntry? practice)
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

        private bool IsLikelyDeliveryStatusMessage(string fromAddress, string subject)
        {
            string normalizedFrom = NormalizeEmailAddress(fromAddress);
            string normalizedSubject = (subject ?? "").Trim().ToLowerInvariant();

            bool deliverySender =
                normalizedFrom.Contains("mailer-daemon") ||
                normalizedFrom.Contains("postmaster") ||
                normalizedFrom.Contains("mail delivery") ||
                normalizedFrom.Contains("delivery-status");

            bool deliverySubject =
                normalizedSubject.Contains("undelivered") ||
                normalizedSubject.Contains("unzustellbar") ||
                normalizedSubject.Contains("delivery status") ||
                normalizedSubject.Contains("mail delivery failed") ||
                normalizedSubject.Contains("zustellung fehlgeschlagen");

            return deliverySender && deliverySubject;
        }

        private string BuildMailFingerprint(string fromAddress, string subject, string dateText)
        {
            return $"{NormalizeEmailAddress(fromAddress)}|{(subject ?? "").Trim()}|{(dateText ?? "").Trim()}";
        }

        private void AddIfNotEmpty(HashSet<string> values, string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                values.Add(value.Trim());
            }
        }

        private SecureSocketOptions GetImapSocketOptions(MailSettings mailSettings)
        {
            if (!mailSettings.ImapUseSsl)
            {
                return SecureSocketOptions.None;
            }

            if (mailSettings.ImapPort == 993)
            {
                return SecureSocketOptions.SslOnConnect;
            }

            return SecureSocketOptions.StartTls;
        }

        private string GetReadableMailBody(MimeMessage message)
        {
            if (!string.IsNullOrWhiteSpace(message.TextBody))
            {
                return message.TextBody.Trim();
            }

            if (!string.IsNullOrWhiteSpace(message.HtmlBody))
            {
                return ConvertHtmlToPlainText(message.HtmlBody);
            }

            return "";
        }

        private string ConvertHtmlToPlainText(string html)
        {
            string text = html ?? "";

            text = Regex.Replace(text, "<br\\s*/?>", "\r\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "</p>", "\r\n\r\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "<.*?>", "");

            return WebUtility.HtmlDecode(text).Trim();
        }

        private int AnalyzePracticeReplies(List<MailInboxMessage> fetchedMessages)
        {
            const int analysisVersion = 2;
            MailDiagnostics.Write(MailDebugArea.Auswertung, $"Auswertung startet mit {fetchedMessages.Count} neu geladenen Nachricht(en).");
            _lastMailAnalysisResults.Clear();
            RuleBasedMailAnalyzer analyzer = new();
            PracticeMailTaskService taskService = new(_taskStore);
            List<MailHistoryEntry> existing = _mailHistoryStore.Load()
                .Where(entry => entry.Direction == "Eingehend").ToList();

            foreach (MailInboxMessage mail in fetchedMessages.OrderBy(mail =>
                         DateTextFormatter.ParseSortTimestamp(mail.SortTimestamp) ?? MailActionRecognition.GetMailDate(mail)))
            {
                PracticeEntry? practice = mail.CanAssignToPractice ? FindPossiblePracticeForMail(mail) : null;
                if (string.Equals(practice?.Status, "Archiv", StringComparison.OrdinalIgnoreCase)) practice = null;

                string identity = !string.IsNullOrWhiteSpace(mail.MessageId) ? mail.MessageId :
                    !string.IsNullOrWhiteSpace(mail.ImapUid) ? mail.ImapUid : mail.SourceFingerprint;
                string historyId = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    Encoding.UTF8.GetBytes($"{practice?.Id}|{identity}")));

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
            foreach (MailHistoryEntry entry in unprocessedLatest.Concat(candidatesForCorrection))
            {
                PracticeEntry? practice = FindPracticeForHistoryEntry(entry);
                if (practice == null || string.Equals(practice.Status, "Archiv", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Process(entry, new MailInboxMessage
                {
                    FromAddress = NormalizeEmailAddress(entry.From),
                    Subject = entry.Subject,
                    BodyText = entry.BodyText,
                    DateText = entry.SentOrReceivedAt,
                    SortTimestamp = entry.SortTimestamp,
                    MessageId = entry.SourceMessageId,
                    ImapUid = entry.SourceImapUid,
                    SourceFingerprint = entry.SourceFingerprint
                }, practice, fromHistory: true);
            }

            MailDiagnostics.Write(MailDebugArea.Auswertung, $"Auswertung beendet, {_lastMailAnalysisResults.Count} Nachricht(en) im Praxisverlauf gespeichert.");
            return _lastMailAnalysisResults.Count;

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

                DateTime? lastReply = TryParseDate(practice?.LetzteAntwortAm ?? "");
                if (practice != null && fromHistory && entry.TaskAnalysisVersion == 1)
                {
                    if (!taskService.CorrectExistingPhoneConfirmation(practice, result, entry.Id, DateTime.Now))
                    {
                        entry.TaskAnalysisVersion = analysisVersion;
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
                    taskService.Apply(practice, result, entry.Id, _waitingListFollowUpDays, DateTime.Now);
                    practice.Prioritaet = CalculatePriority(practice);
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
                entry.TaskAnalysisVersion = analysisVersion;
                _mailHistoryStore.Update(entry);
                _lastMailAnalysisResults.Add(result);
            }

            static DateTime GetHistoryDate(MailHistoryEntry entry) =>
                DateTextFormatter.ParseSortTimestamp(entry.SortTimestamp) ??
                MailActionRecognition.GetMailDate(new MailInboxMessage { DateText = entry.SentOrReceivedAt });
        }

        private PracticeEntry? FindPossiblePracticeForMail(MailInboxMessage mail)
        {
            string fromAddress = (mail.FromAddress ?? "").Trim().ToLowerInvariant();

            if (!string.IsNullOrWhiteSpace(fromAddress))
            {
                List<PracticeEntry> emailMatches = _practices
                    .Where(practice =>
                        !string.IsNullOrWhiteSpace(practice.Email) &&
                        practice.Email.Trim().Equals(fromAddress, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (emailMatches.Count == 1)
                {
                    return emailMatches[0];
                }
            }

            string searchableMailText =
                ((mail.Subject ?? "") + "\n" + (mail.BodyText ?? "")).ToLowerInvariant();

            List<PracticeEntry> referencedEmailMatches = _practices
                .Where(practice =>
                    !string.IsNullOrWhiteSpace(practice.Email) &&
                    searchableMailText.Contains(practice.Email.Trim().ToLowerInvariant()))
                .Take(2)
                .ToList();

            if (referencedEmailMatches.Count == 1)
            {
                return referencedEmailMatches[0];
            }

            List<PracticeEntry> nameMatches = _practices
                .Where(practice =>
                    !string.IsNullOrWhiteSpace(practice.Name) &&
                    searchableMailText.Contains(practice.Name.Trim().ToLowerInvariant()))
                .Take(2)
                .ToList();

            if (nameMatches.Count == 1)
            {
                return nameMatches[0];
            }

            return null;
        }

        private string BuildMailCheckSummary(List<MailInboxMessage> fetchedMessages)
        {
            StringBuilder summary = new();

            summary.AppendLine($"Es wurden {fetchedMessages.Count} neue relevante Mail(s) gefunden.");
            summary.AppendLine();
            summary.AppendLine("Regelbasierte Auswertung:");
            if (_lastMailAnalysisResults.Count == 0)
            {
                summary.AppendLine("Es liegen keine Auswertungsergebnisse vor.");
                return summary.ToString();
            }

            int appliedCount = _lastMailAnalysisResults.Count(result => result.IsSafeForAutomaticApply);
            summary.AppendLine($"Automatisch aktualisierte Praxen: {appliedCount}");
            summary.AppendLine();

            Dictionary<MailAnalysisCategory, int> categoryCounts = _lastMailAnalysisResults
                .GroupBy(result => result.Category)
                .OrderBy(group => group.Key.ToString())
                .ToDictionary(group => group.Key, group => group.Count());

            summary.AppendLine("Kategorien:");
            foreach (KeyValuePair<MailAnalysisCategory, int> categoryCount in categoryCounts)
            {
                summary.AppendLine($"- {categoryCount.Key}: {categoryCount.Value}");
            }

            summary.AppendLine();

            foreach (MailAnalysisResult result in _lastMailAnalysisResults.Take(10))
            {
                string practiceName = result.Practice == null
                    ? "(keine eindeutige Praxiszuordnung)"
                    : result.Practice.Name;

                summary.AppendLine("Von: " + FormatMailSender(result.Mail));
                summary.AppendLine("Datum: " + result.Mail.DateText);
                summary.AppendLine("Betreff: " + result.Mail.Subject);
                summary.AppendLine("Praxis: " + practiceName);
                summary.AppendLine("Kategorie: " + result.Category);
                summary.AppendLine("Sicherheit: " + result.Confidence + "%");
                summary.AppendLine("Automatisch übernommen: " + (result.IsSafeForAutomaticApply ? "Ja" : "Nein"));
                summary.AppendLine("Grund: " + result.Reason);

                if (!string.IsNullOrWhiteSpace(result.MatchedText))
                {
                    summary.AppendLine("Erkannter Hinweis: " + result.MatchedText);
                }

                summary.AppendLine();
            }

            if (_lastMailAnalysisResults.Count > 10)
            {
                summary.AppendLine($"Weitere {_lastMailAnalysisResults.Count - 10} Auswertungsergebnis(se) wurden nicht in dieser Übersicht angezeigt.");
            }

            return summary.ToString();
        }

        private string FormatMailSender(MailInboxMessage mail)
        {
            if (!string.IsNullOrWhiteSpace(mail.FromName) &&
                !string.IsNullOrWhiteSpace(mail.FromAddress))
            {
                return $"{mail.FromName} <{mail.FromAddress}>";
            }

            if (!string.IsNullOrWhiteSpace(mail.FromAddress))
            {
                return mail.FromAddress;
            }

            return "(unbekannter Absender)";
        }

        private AppSettings LoadAppSettings()
        {
            try
            {
                string settingsFilePath = GetSettingsFilePath();

                if (!File.Exists(settingsFilePath))
                {
                    return new AppSettings();
                }

                string json = File.ReadAllText(settingsFilePath, Encoding.UTF8);

                AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(json);

                return settings ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        private bool HasUsableMailSettings(AppSettings settings)
        {
            if (settings == null)
            {
                return false;
            }

            if (settings.Mail == null)
            {
                return false;
            }

            return !string.IsNullOrWhiteSpace(settings.Mail.EmailAddress) &&
                   !string.IsNullOrWhiteSpace(settings.Mail.UserName) &&
                   !string.IsNullOrWhiteSpace(settings.Mail.EncryptedPassword) &&
                   !string.IsNullOrWhiteSpace(settings.Mail.ImapHost) &&
                   settings.Mail.ImapPort > 0;
        }

        private string UnprotectPassword(string encryptedPassword)
        {
            return PasswordProtector.Unprotect(encryptedPassword);
        }

        private int ClampInt(int value, int minimum, int maximum)
        {
            if (value < minimum)
            {
                return minimum;
            }

            if (value > maximum)
            {
                return maximum;
            }

            return value;
        }

        private void LoadWorkflowSettings()
        {
            try
            {
                string settingsFilePath = GetSettingsFilePath();

                if (!File.Exists(settingsFilePath))
                {
                    _noResponseFollowUpDays = 14;
                    _waitingListFollowUpDays = 30;
                    return;
                }

                string json = File.ReadAllText(settingsFilePath, Encoding.UTF8);

                AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(json);

                if (settings == null)
                {
                    _noResponseFollowUpDays = 14;
                    _waitingListFollowUpDays = 30;
                    return;
                }

                _noResponseFollowUpDays = ClampInt(settings.Workflow.NoResponseFollowUpDays, 1, 365);
                _waitingListFollowUpDays = ClampInt(settings.Workflow.WaitingListFollowUpDays, 1, 365);

                ApplyMailTemplateSettings(settings.Templates);
            }
            catch
            {
                _noResponseFollowUpDays = 14;
                _waitingListFollowUpDays = 30;
            }
        }

        private void ApplyMailTemplateSettings(MailTemplateSettings? templates)
        {
            if (templates == null)
            {
                return;
            }

            _firstContactSubject = templates.FirstContactSubject;
            _firstContactTemplate = templates.FirstContactBody;
            _followUpSubject = templates.WaitingListFollowUpSubject;
            _followUpTemplate = templates.WaitingListFollowUpBody;
            _noResponseFollowUpSubject = templates.NoResponseFollowUpSubject;
            _noResponseFollowUpTemplate = templates.NoResponseFollowUpBody;
        }

        private string GetSettingsFilePath()
        {
            return AppPaths.SettingsFilePath;
        }

        private void NormalizePracticeDates(PracticeEntry practice)
        {
            practice.ErsteAnfrageAm = NormalizeDateText(practice.ErsteAnfrageAm);
            practice.LetzteAnfrageAm = NormalizeDateText(practice.LetzteAnfrageAm);
            practice.LetzteAntwortAm = NormalizeDateText(practice.LetzteAntwortAm);
            practice.WiedervorlageAm = NormalizeDateText(practice.WiedervorlageAm);
        }

        private string NormalizeDateText(string dateText)
        {
            if (string.IsNullOrWhiteSpace(dateText))
            {
                return "";
            }

            DateTime? parsedDate = TryParseDate(dateText);

            if (parsedDate.HasValue)
            {
                return parsedDate.Value.ToString("dd.MM.yyyy");
            }

            return dateText.Trim();
        }

        private void InitializeStatusComboBoxes()
        {
            string[] statuses =
            {
                "Neu",
                "AusgewÃ¤hlt",
                "Angefragt",
                "Antwort erhalten",
                "Termin mÃ¶glich",
                "Warteliste",
                "RÃ¼ckruf nÃ¶tig",
                "Unterlagen nÃ¶tig",
                "Absage",
                "Ungeeignet",
                "Wiedervorlage"
            };

            cmbStatus.Items.Clear();

            foreach (string status in statuses)
            {
                cmbStatus.Items.Add(status);
            }

            cmbStatusFilter.Items.Clear();
            cmbStatusFilter.Items.Add("Alle");

            foreach (string status in statuses)
            {
                cmbStatusFilter.Items.Add(status);
            }

            cmbStatusFilter.SelectedItem = "Alle";

            cmbHatAntwort.Items.Clear();
            cmbHatAntwort.Items.Add("");
            cmbHatAntwort.Items.Add("Ja");
            cmbHatAntwort.Items.Add("Nein");
            cmbHatAntwort.SelectedIndex = 0;
        }

        private void InitializePracticeGrid()
        {
            dgvPractices.AutoGenerateColumns = false;
            dgvPractices.DataSource = _visiblePractices;

            dgvPractices.Columns.Clear();

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Prioritaet),
                HeaderText = "Prio",
                Width = 60
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Status),
                HeaderText = "Status",
                Width = 120
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Name),
                HeaderText = "Name",
                Width = 220
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Typ),
                HeaderText = "Typ",
                Width = 160
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Email),
                HeaderText = "E-Mail",
                Width = 220
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Telefon),
                HeaderText = "Telefon",
                Width = 130
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Website),
                HeaderText = "Webseite",
                Width = 220
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Strasse),
                HeaderText = "StraÃŸe",
                Width = 180
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.PLZ),
                HeaderText = "PLZ",
                Width = 70
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Ort),
                HeaderText = "Ort",
                Width = 140
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Quelle),
                HeaderText = "Quelle",
                Width = 160
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.ErsteAnfrageAm),
                HeaderText = "Erstkontakt",
                Width = 110
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.LetzteAnfrageAm),
                HeaderText = "Letzte Anfrage",
                Width = 120
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.HatAntwort),
                HeaderText = "Antwort?",
                Width = 90
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.LetzteAntwortAm),
                HeaderText = "Letzte Antwort",
                Width = 120
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.WartezeitOderTermin),
                HeaderText = "Wartezeit / Termin",
                Width = 180
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.NaechsteAktion),
                HeaderText = "NÃ¤chste Aktion",
                Width = 180
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.WiedervorlageAm),
                HeaderText = "Wiedervorlage",
                Width = 120
            });

            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(PracticeEntry.Notizen),
                HeaderText = "Notizen",
                Width = 300
            });

            dgvPractices.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvPractices.MultiSelect = false;
            dgvPractices.ReadOnly = true;
            dgvPractices.AllowUserToAddRows = false;
            dgvPractices.AllowUserToDeleteRows = false;

            dgvPractices.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            dgvPractices.RowHeadersVisible = false;
        }

        private void InitializeMailActionsGrid()
        {
            dgvMailActions.AutoGenerateColumns = false;
            dgvMailActions.DataSource = _mailActions;

            dgvMailActions.Columns.Clear();

            dgvMailActions.Columns.Add(new DataGridViewCheckBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.ShouldSend),
                HeaderText = "Senden",
                Width = 70,
                ReadOnly = false
            });

            dgvMailActions.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.Aktion),
                HeaderText = "Aktion",
                Width = 160,
                ReadOnly = true
            });

            dgvMailActions.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.PraxisName),
                HeaderText = "Praxis",
                Width = 220,
                ReadOnly = true
            });

            dgvMailActions.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.Ort),
                HeaderText = "Ort",
                Width = 120,
                ReadOnly = true
            });

            dgvMailActions.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.Email),
                HeaderText = "E-Mail",
                Width = 220,
                ReadOnly = true
            });

            dgvMailActions.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.Status),
                HeaderText = "Status",
                Width = 120,
                ReadOnly = true
            });

            dgvMailActions.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.Mailart),
                HeaderText = "Mailart",
                Width = 190,
                ReadOnly = true
            });

            dgvMailActions.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.SubjectOverride),
                HeaderText = "Betreff",
                Width = 360,
                ReadOnly = true
            });

            dgvMailActions.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.FaelligSeit),
                HeaderText = "Vorgemerkt",
                Width = 100,
                ReadOnly = true
            });

            dgvMailActions.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailActionItem.Grund),
                HeaderText = "Versandhinweis",
                Width = 260,
                ReadOnly = true
            });

            dgvMailActions.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvMailActions.MultiSelect = true;
            dgvMailActions.ReadOnly = false;
            dgvMailActions.AllowUserToAddRows = false;
            dgvMailActions.AllowUserToDeleteRows = false;
        }

        private void dgvMailActions_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
        {
            if (dgvMailActions.IsCurrentCellDirty)
            {
                dgvMailActions.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }

        private void LoadPracticesOnStartup()
        {
            _practices.Clear();

            List<PracticeEntry> loadedPractices = _practiceDataStore.LoadPractices();

            foreach (PracticeEntry practice in loadedPractices)
            {
                NormalizePracticeDates(practice);
                practice.Prioritaet = CalculatePriority(practice);
                _practices.Add(practice);
            }
        }

        private void SavePracticesNow()
        {
            _practiceDataStore.SavePractices(_practices);
        }

        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            SavePracticesNow();
        }

        private void RefreshVisiblePracticeList()
        {
            foreach (PracticeEntry practice in _practices)
            {
                practice.Prioritaet = CalculatePriority(practice);
            }

            string searchText = txtSearchFilter.Text.Trim();
            string statusFilter = cmbStatusFilter.SelectedItem?.ToString() ?? "Alle";

            List<PracticeEntry> filteredPractices = _practices
                .Where(practice => MatchesSearchFilter(practice, searchText))
                .Where(practice => statusFilter == "Alle" || practice.Status == statusFilter)
                .OrderByDescending(practice => practice.Prioritaet)
                .ThenBy(practice => practice.Name)
                .ToList();

            _visiblePractices.Clear();

            foreach (PracticeEntry practice in filteredPractices)
            {
                _visiblePractices.Add(practice);
            }
        }

        private bool MatchesSearchFilter(PracticeEntry practice, string searchText)
        {
            if (string.IsNullOrWhiteSpace(searchText))
            {
                return true;
            }

            string text = searchText.Trim();

            return ContainsIgnoreCase(practice.Name, text) ||
                   ContainsIgnoreCase(practice.Typ, text) ||
                   ContainsIgnoreCase(practice.Email, text) ||
                   ContainsIgnoreCase(practice.Telefon, text) ||
                   ContainsIgnoreCase(practice.Website, text) ||
                   ContainsIgnoreCase(practice.Strasse, text) ||
                   ContainsIgnoreCase(practice.PLZ, text) ||
                   ContainsIgnoreCase(practice.Ort, text) ||
                   ContainsIgnoreCase(practice.Quelle, text) ||
                   ContainsIgnoreCase(practice.Status, text) ||
                   ContainsIgnoreCase(practice.Notizen, text);
        }

        private bool ContainsIgnoreCase(string source, string value)
        {
            return (source ?? "").Contains(value, StringComparison.OrdinalIgnoreCase);
        }

        private void FilterControl_Changed(object? sender, EventArgs e)
        {
            RefreshVisiblePracticeList();
        }

        private void btnClearFilter_Click(object? sender, EventArgs e)
        {
            txtSearchFilter.Clear();
            cmbStatusFilter.SelectedItem = "Alle";

            RefreshVisiblePracticeList();
        }

        private void dgvPractices_SelectionChanged(object? sender, EventArgs e)
        {
            PracticeEntry? selectedPractice = GetSelectedPractice();

            if (selectedPractice == null)
            {
                ClearDetails();
                return;
            }

            LoadPracticeIntoDetails(selectedPractice);
        }

        private void dgvPractices_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }

            OpenSelectedPracticeDetails();
        }

        private PracticeEntry? GetSelectedPractice()
        {
            if (dgvPractices.CurrentRow?.DataBoundItem is PracticeEntry practice)
            {
                return practice;
            }

            return null;
        }

        private void LoadPracticeIntoDetails(PracticeEntry practice)
        {
            txtName.Text = practice.Name;
            txtTyp.Text = practice.Typ;
            txtEmail.Text = practice.Email;
            txtPhone.Text = practice.Telefon;
            txtWebsite.Text = practice.Website;
            txtStrasse.Text = practice.Strasse;
            txtPLZ.Text = practice.PLZ;
            txtOrt.Text = practice.Ort;
            txtQuelle.Text = practice.Quelle;

            cmbStatus.Text = string.IsNullOrWhiteSpace(practice.Status) ? "Neu" : practice.Status;

            txtErsteAnfrageAm.Text = NormalizeDateText(practice.ErsteAnfrageAm);
            txtLetzteAnfrageAm.Text = NormalizeDateText(practice.LetzteAnfrageAm);
            cmbHatAntwort.Text = practice.HatAntwort;
            txtLetzteAntwortAm.Text = NormalizeDateText(practice.LetzteAntwortAm);
            txtWartezeitOderTermin.Text = practice.WartezeitOderTermin;
            txtNaechsteAktion.Text = practice.NaechsteAktion;
            txtWiedervorlageAm.Text = NormalizeDateText(practice.WiedervorlageAm);
            txtNotes.Text = practice.Notizen;
        }

        private void SaveDetailsIntoPractice(PracticeEntry practice)
        {
            practice.Name = txtName.Text.Trim();
            practice.Typ = txtTyp.Text.Trim();
            practice.Email = txtEmail.Text.Trim();
            practice.Telefon = txtPhone.Text.Trim();
            practice.Website = txtWebsite.Text.Trim();
            practice.Strasse = txtStrasse.Text.Trim();
            practice.PLZ = txtPLZ.Text.Trim();
            practice.Ort = txtOrt.Text.Trim();
            practice.Quelle = txtQuelle.Text.Trim();

            practice.Status = string.IsNullOrWhiteSpace(cmbStatus.Text)
                ? "Neu"
                : cmbStatus.Text.Trim();

            practice.ErsteAnfrageAm = NormalizeDateText(txtErsteAnfrageAm.Text);
            practice.LetzteAnfrageAm = NormalizeDateText(txtLetzteAnfrageAm.Text);
            practice.HatAntwort = cmbHatAntwort.Text.Trim();
            practice.LetzteAntwortAm = NormalizeDateText(txtLetzteAntwortAm.Text);
            practice.WartezeitOderTermin = txtWartezeitOderTermin.Text.Trim();
            practice.NaechsteAktion = txtNaechsteAktion.Text.Trim();
            practice.WiedervorlageAm = NormalizeDateText(txtWiedervorlageAm.Text);
            practice.Notizen = txtNotes.Text.Trim();

            practice.Prioritaet = CalculatePriority(practice);
        }

        private void ClearDetails()
        {
            txtName.Clear();
            txtTyp.Clear();
            txtEmail.Clear();
            txtPhone.Clear();
            txtWebsite.Clear();
            txtStrasse.Clear();
            txtPLZ.Clear();
            txtOrt.Clear();
            txtQuelle.Clear();

            cmbStatus.Text = "";
            txtErsteAnfrageAm.Clear();
            txtLetzteAnfrageAm.Clear();
            cmbHatAntwort.Text = "";
            txtLetzteAntwortAm.Clear();
            txtWartezeitOderTermin.Clear();
            txtNaechsteAktion.Clear();
            txtWiedervorlageAm.Clear();
            txtNotes.Clear();
        }

        private void btnDgvPracticesListClear_Click(object? sender, EventArgs e)
        {
            if (_practices.Count == 0)
            {
                MessageBox.Show(
                    "Die Praxenliste ist bereits leer.",
                    "Liste leeren",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                return;
            }

            DialogResult result = MessageBox.Show(
                "Soll die komplette Praxenliste wirklich gelÃ¶scht werden?\n\n" +
                "Alle aktuell gespeicherten Praxen, Statusdaten, Notizen und Wiedervorlagen werden entfernt.\n\n" +
                "Diese Aktion setzt die Liste auf einen leeren Startzustand zurÃ¼ck.",
                "Praxenliste vollstÃ¤ndig lÃ¶schen",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (result != DialogResult.Yes)
            {
                return;
            }

            _practices.Clear();
            _visiblePractices.Clear();
            _mailActions.Clear();

            ClearDetails();

            SavePracticesNow();

            MessageBox.Show(
                "Die Praxenliste wurde vollstÃ¤ndig gelÃ¶scht.\n\n" +
                "Du kannst jetzt mit einem neuen CSV-Import oder spÃ¤ter mit einer neuen Online-Suche neu anfangen.",
                "Liste geleert",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }

        private void btnAddPractice_Click(object? sender, EventArgs e)
        {
            PracticeEntry practice = new()
            {
                Name = "Neue Praxis",
                Status = "Neu",
                HatAntwort = "Nein"
            };

            practice.Prioritaet = CalculatePriority(practice);

            _practices.Add(practice);

            RefreshVisiblePracticeList();
            RefreshMailActions();
            SavePracticesNow();

            SelectPracticeInGrid(practice);
            OpenPracticeDetails(practice);
        }

        private void btnDeletePractice_Click(object? sender, EventArgs e)
        {
            PracticeEntry? selectedPractice = GetSelectedPractice();

            if (selectedPractice == null)
            {
                MessageBox.Show(
                    "Bitte wÃ¤hle zuerst eine Praxis aus.",
                    "Keine Praxis ausgewÃ¤hlt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                return;
            }

            DialogResult result = MessageBox.Show(
                $"Soll diese Praxis wirklich gelÃ¶scht werden?\n\n{selectedPractice.Name}",
                "Praxis lÃ¶schen",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (result != DialogResult.Yes)
            {
                return;
            }

            _mailHistoryStore.DeletePracticeData(selectedPractice);
            _practices.Remove(selectedPractice);

            RefreshVisiblePracticeList();
            RefreshMailActions();
            SavePracticesNow();
        }

        private void btnSaveDetails_Click(object? sender, EventArgs e)
        {
            OpenSelectedPracticeDetails();
        }

        private void OpenSelectedPracticeDetails()
        {
            PracticeEntry? selectedPractice = GetSelectedPractice();

            if (selectedPractice == null)
            {
                MessageBox.Show(
                    "Bitte wÃ¤hle zuerst eine Praxis aus.",
                    "Keine Praxis ausgewÃ¤hlt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                return;
            }

            OpenPracticeDetails(selectedPractice);
        }

        private void OpenPracticeDetails(PracticeEntry selectedPractice)
        {
            using PracticeDetailsForm form = new(selectedPractice);
            DialogResult result = form.ShowDialog(this);

            if (result == DialogResult.OK)
            {
                selectedPractice.Prioritaet = CalculatePriority(selectedPractice);
                SavePracticesNow();
            }

            RefreshVisiblePracticeList();
            RefreshMailActions();
            SelectPracticeInGrid(selectedPractice);
        }

        private void SelectPracticeInGrid(PracticeEntry practiceToSelect)
        {
            foreach (DataGridViewRow row in dgvPractices.Rows)
            {
                if (row.DataBoundItem is PracticeEntry practice &&
                    ReferenceEquals(practice, practiceToSelect))
                {
                    row.Selected = true;
                    dgvPractices.CurrentCell = row.Cells[0];
                    return;
                }
            }
        }

        private void btnImportCsv_Click(object? sender, EventArgs e)
        {
            using OpenFileDialog dialog = new()
            {
                Filter = "CSV-Dateien (*.csv)|*.csv|Alle Dateien (*.*)|*.*",
                Title = "Praxen aus CSV importieren"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            int addedCount = 0;
            int mergedCount = 0;
            int skippedCount = 0;

            try
            {
                using TextFieldParser parser = new(dialog.FileName, Encoding.UTF8)
                {
                    TextFieldType = FieldType.Delimited,
                    HasFieldsEnclosedInQuotes = true
                };

                parser.SetDelimiters(";");

                if (parser.EndOfData)
                {
                    MessageBox.Show(
                        "Die CSV-Datei ist leer.",
                        "CSV-Import",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );

                    return;
                }

                string[]? headers = parser.ReadFields();

                if (headers == null || headers.Length == 0)
                {
                    MessageBox.Show(
                        "Die CSV-Datei enthÃ¤lt keine Kopfzeile.",
                        "CSV-Import",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );

                    return;
                }

                Dictionary<string, int> headerIndex = BuildCsvHeaderIndex(headers);

                while (!parser.EndOfData)
                {
                    string[]? fields = parser.ReadFields();

                    if (fields == null)
                    {
                        skippedCount++;
                        continue;
                    }

                    PracticeEntry importedPractice = CreatePracticeFromCsvRow(fields, headerIndex);

                    if (string.IsNullOrWhiteSpace(importedPractice.Name) &&
                        string.IsNullOrWhiteSpace(importedPractice.Email) &&
                        string.IsNullOrWhiteSpace(importedPractice.Website))
                    {
                        skippedCount++;
                        continue;
                    }

                    ImportMergeResult result = _practiceDataStore.AddOrMergePractice(_practices, importedPractice);

                    if (result == ImportMergeResult.Added)
                    {
                        addedCount++;
                    }
                    else
                    {
                        mergedCount++;
                    }
                }

                RefreshVisiblePracticeList();
                RefreshMailActions();
                SavePracticesNow();

                MessageBox.Show(
                    "CSV-Import abgeschlossen.\n\n" +
                    $"Neu hinzugefÃ¼gt: {addedCount}\n" +
                    $"Dubletten ergÃ¤nzt: {mergedCount}\n" +
                    $"Ãœbersprungen: {skippedCount}\n\n" +
                    "Die vorhandene Liste wurde nicht gelÃ¶scht.",
                    "CSV-Import",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Die CSV-Datei konnte nicht importiert werden.\n\n" + ex.Message,
                    "Fehler beim CSV-Import",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private Dictionary<string, int> BuildCsvHeaderIndex(string[] headers)
        {
            Dictionary<string, int> headerIndex = new(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < headers.Length; i++)
            {
                string normalizedHeader = NormalizeCsvHeader(headers[i]);

                if (!headerIndex.ContainsKey(normalizedHeader))
                {
                    headerIndex.Add(normalizedHeader, i);
                }
            }

            return headerIndex;
        }

        private PracticeEntry CreatePracticeFromCsvRow(string[] fields, Dictionary<string, int> headerIndex)
        {
            PracticeEntry practice = new()
            {
                Name = GetCsvValue(fields, headerIndex, "Name"),
                Typ = GetCsvValue(fields, headerIndex, "Typ"),
                Email = GetCsvValue(fields, headerIndex, "Email"),
                Telefon = GetCsvValue(fields, headerIndex, "Telefon"),
                Website = GetCsvValue(fields, headerIndex, "Website"),
                Strasse = GetCsvValue(fields, headerIndex, "Strasse"),
                PLZ = GetCsvValue(fields, headerIndex, "PLZ"),
                Ort = GetCsvValue(fields, headerIndex, "Ort"),
                Quelle = GetCsvValue(fields, headerIndex, "Quelle"),

                Status = GetCsvValue(fields, headerIndex, "Status"),
                ErsteAnfrageAm = NormalizeDateText(GetCsvValue(fields, headerIndex, "ErsteAnfrageAm")),
                LetzteAnfrageAm = NormalizeDateText(GetCsvValue(fields, headerIndex, "LetzteAnfrageAm")),
                HatAntwort = GetCsvValue(fields, headerIndex, "HatAntwort"),
                LetzteAntwortAm = NormalizeDateText(GetCsvValue(fields, headerIndex, "LetzteAntwortAm")),
                WartezeitOderTermin = GetCsvValue(fields, headerIndex, "WartezeitOderTermin"),
                NaechsteAktion = GetCsvValue(fields, headerIndex, "NaechsteAktion"),
                WiedervorlageAm = NormalizeDateText(GetCsvValue(fields, headerIndex, "WiedervorlageAm")),
                Notizen = GetCsvValue(fields, headerIndex, "Notizen")
            };

            if (string.IsNullOrWhiteSpace(practice.Status))
            {
                practice.Status = "Neu";
            }

            if (string.IsNullOrWhiteSpace(practice.HatAntwort))
            {
                practice.HatAntwort = "Nein";
            }

            return practice;
        }

        private string GetCsvValue(string[] fields, Dictionary<string, int> headerIndex, string columnName)
        {
            string normalizedColumnName = NormalizeCsvHeader(columnName);

            if (!headerIndex.TryGetValue(normalizedColumnName, out int index))
            {
                return "";
            }

            if (index < 0 || index >= fields.Length)
            {
                return "";
            }

            return fields[index]?.Trim() ?? "";
        }

        private string NormalizeCsvHeader(string header)
        {
            string value = (header ?? "").Trim();

            value = value.Replace(" ", "");
            value = value.Replace("_", "");
            value = value.Replace("-", "");
            value = value.Replace(".", "");

            value = value.ToLowerInvariant();

            value = value.Replace("emailadresse", "email");
            value = value.Replace("telefonnummer", "telefon");
            value = value.Replace("straÃŸe", "strasse");

            return value;
        }

        private void btnExportCsv_Click(object? sender, EventArgs e)
        {
            using SaveFileDialog dialog = new()
            {
                Filter = "CSV-Dateien (*.csv)|*.csv|Alle Dateien (*.*)|*.*",
                Title = "Praxen als CSV exportieren",
                FileName = "therapie_termin_planer_export.csv"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                List<string> lines = new();

                lines.Add(
                    "Name;Typ;Email;Telefon;Website;Strasse;PLZ;Ort;Quelle;Status;ErsteAnfrageAm;LetzteAnfrageAm;HatAntwort;LetzteAntwortAm;WartezeitOderTermin;NaechsteAktion;WiedervorlageAm;Notizen"
                );

                foreach (PracticeEntry practice in _practices)
                {
                    string line = string.Join(";",
                        EscapeCsv(practice.Name),
                        EscapeCsv(practice.Typ),
                        EscapeCsv(practice.Email),
                        EscapeCsv(practice.Telefon),
                        EscapeCsv(practice.Website),
                        EscapeCsv(practice.Strasse),
                        EscapeCsv(practice.PLZ),
                        EscapeCsv(practice.Ort),
                        EscapeCsv(practice.Quelle),
                        EscapeCsv(practice.Status),
                        EscapeCsv(NormalizeDateText(practice.ErsteAnfrageAm)),
                        EscapeCsv(NormalizeDateText(practice.LetzteAnfrageAm)),
                        EscapeCsv(practice.HatAntwort),
                        EscapeCsv(NormalizeDateText(practice.LetzteAntwortAm)),
                        EscapeCsv(practice.WartezeitOderTermin),
                        EscapeCsv(practice.NaechsteAktion),
                        EscapeCsv(NormalizeDateText(practice.WiedervorlageAm)),
                        EscapeCsv(practice.Notizen)
                    );

                    lines.Add(line);
                }

                File.WriteAllLines(
                    dialog.FileName,
                    lines,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)
                );

                MessageBox.Show(
                    "CSV-Export abgeschlossen.",
                    "CSV-Export",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Die CSV-Datei konnte nicht exportiert werden.\n\n" + ex.Message,
                    "Fehler beim CSV-Export",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private string EscapeCsv(string value)
        {
            value ??= "";

            bool mustQuote = value.Contains(';') ||
                             value.Contains('"') ||
                             value.Contains('\r') ||
                             value.Contains('\n');

            value = value.Replace("\"", "\"\"");

            if (mustQuote)
            {
                return "\"" + value + "\"";
            }

            return value;
        }

        private void btnPrepareMail_Click(object? sender, EventArgs e)
        {
            using MailPreparationForm form = new(
                _firstContactSubject,
                _firstContactTemplate,
                _followUpSubject,
                _followUpTemplate,
                _noResponseFollowUpSubject,
                _noResponseFollowUpTemplate
            );

            if (form.ShowDialog(this) == DialogResult.OK)
            {
                _firstContactSubject = form.FirstContactSubject;
                _firstContactTemplate = form.FirstContactBody;

                _followUpSubject = form.FollowUpSubject;
                _followUpTemplate = form.FollowUpBody;

                _noResponseFollowUpSubject = form.NoResponseFollowUpSubject;
                _noResponseFollowUpTemplate = form.NoResponseFollowUpBody;
            }
        }

        private void btnRawData_Click(object? sender, EventArgs e)
        {
            OpenRawDataTab();
        }

        private void btnSettings_Click(object? sender, EventArgs e)
        {
            OpenSettingsTab();
        }

        private RawDataControl OpenRawDataTab()
        {
            TabPage page = OpenOrSelectTab("Rohdaten", "Rohdaten");

            if (page.Controls.OfType<RawDataControl>().FirstOrDefault() is RawDataControl existingControl)
            {
                existingControl.LoadData();
                return existingControl;
            }

            RawDataControl control = new();
            control.DataChanged += (_, _) =>
            {
                LoadPracticesOnStartup();
                EnsureInitialTasksForAllPractices();
                RefreshTaskViews();
            };
            page.Controls.Add(control);
            return control;
        }

        private void OpenSettingsTab()
        {
            TabPage page = OpenOrSelectTab("Einstellungen", "Einstellungen");

            if (page.Controls.Count > 0)
            {
                return;
            }

            SettingsForm form = new()
            {
                TopLevel = false,
                FormBorderStyle = FormBorderStyle.None,
                Dock = DockStyle.Fill,
                ResetLocalDataAsync = ResetLocalDataAsync
            };

            form.FormClosed += (_, _) =>
            {
                LoadWorkflowSettings();
                if (form.DialogResult == DialogResult.OK)
                {
                    ApplyMailDebugSettings(LoadAppSettings().ShowMailDebugWindow, openWindow: true);
                    _mailInbox.ResetMailbox();
                    ConfigureMailPolling();
                    _outboxRetryAfter = DateTime.MinValue;
                    _ = SendQueuedMailsAutomaticallyAsync();
                }

                if (!page.IsDisposed && tabWorkspace.TabPages.Contains(page))
                {
                    tabWorkspace.TabPages.Remove(page);
                    page.Dispose();
                }
            };

            page.Controls.Add(form);
            form.Show();
        }

        private TabPage OpenOrSelectTab(string key, string title)
        {
            foreach (TabPage existingPage in tabWorkspace.TabPages)
            {
                if (string.Equals(existingPage.Name, key, StringComparison.OrdinalIgnoreCase))
                {
                    tabWorkspace.SelectedTab = existingPage;
                    return existingPage;
                }
            }

            TabPage page = new(title)
            {
                Name = key,
                Padding = new Padding(0)
            };

            tabWorkspace.TabPages.Add(page);
            tabWorkspace.SelectedTab = page;
            return page;
        }

        private void tabWorkspace_DrawItem(object? sender, DrawItemEventArgs e)
        {
            TabPage page = tabWorkspace.TabPages[e.Index];
            Rectangle bounds = e.Bounds;
            bool selected = e.Index == tabWorkspace.SelectedIndex;

            using SolidBrush backgroundBrush = new(selected ? SystemColors.Window : SystemColors.Control);
            e.Graphics.FillRectangle(backgroundBrush, bounds);

            string title = page.Text;
            bool closeable = IsClosableWorkspaceTab(page);
            Rectangle textBounds = closeable
                ? new Rectangle(bounds.Left + 8, bounds.Top + 3, bounds.Width - 28, bounds.Height - 6)
                : new Rectangle(bounds.Left + 8, bounds.Top + 3, bounds.Width - 12, bounds.Height - 6);

            TextRenderer.DrawText(e.Graphics, title, Font, textBounds, SystemColors.ControlText, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);

            if (closeable)
            {
                Rectangle closeBounds = GetTabCloseBounds(bounds);
                TextRenderer.DrawText(e.Graphics, "x", Font, closeBounds, SystemColors.ControlDarkDark, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private void tabWorkspace_MouseDown(object? sender, MouseEventArgs e)
        {
            for (int index = 0; index < tabWorkspace.TabPages.Count; index++)
            {
                TabPage page = tabWorkspace.TabPages[index];

                if (!IsClosableWorkspaceTab(page))
                {
                    continue;
                }

                Rectangle tabBounds = tabWorkspace.GetTabRect(index);

                if (!GetTabCloseBounds(tabBounds).Contains(e.Location))
                {
                    continue;
                }

                tabWorkspace.TabPages.Remove(page);
                if (page != _mailInboxPage && page != _mailOutboxPage)
                {
                    page.Dispose();
                }
                return;
            }
        }

        private static Rectangle GetTabCloseBounds(Rectangle tabBounds)
        {
            return new Rectangle(tabBounds.Right - 22, tabBounds.Top + 4, 16, tabBounds.Height - 8);
        }

        private static bool IsClosableWorkspaceTab(TabPage page)
        {
            return !string.Equals(page.Name, "Dashboard", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(page.Name, "Aufgaben", StringComparison.OrdinalIgnoreCase);
        }

        private void btnOnlineSearch_Click(object? sender, EventArgs e)
        {
            AppSettings settings = new AppSettingsStore().Load();

            using OnlineSearchForm form = new(settings);

            if (form.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            List<PracticeEntry> importedPractices = new();

            foreach (SearchResultCandidate candidate in form.SelectedCandidates)
            {
                importedPractices.Add(ConvertSearchCandidateToPractice(candidate));
            }

            ImportBatchResult importResult = _practiceDataStore.AddOrMergePractices(importedPractices);
            LoadPracticesOnStartup();
            int createdTaskCount = EnsureInitialTasksForAllPractices();

            foreach (TabPage page in tabWorkspace.TabPages)
            {
                if (page.Controls.OfType<RawDataControl>().FirstOrDefault() is RawDataControl rawDataControl)
                {
                    rawDataControl.LoadData();
                }
            }

            RefreshTaskViews();

            MessageBox.Show(
                $"Online-Suche übernommen.\n\nNeu: {importResult.Added}\nZusammengeführt: {importResult.Merged}\nÜbersprungen: {importResult.Skipped}\nNeue Aufgaben: {createdTaskCount}",
                "Online-Suche",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );

            OpenRawDataTab();
        }

        private PracticeEntry ConvertSearchCandidateToPractice(SearchResultCandidate candidate)
        {
            string sources = candidate.SourcesText;

            return new PracticeEntry
            {
                Name = candidate.Name,
                Typ = candidate.Typ,
                Email = candidate.Email,
                Telefon = candidate.Telefon,
                Website = candidate.Website,
                Strasse = candidate.Strasse,
                PLZ = candidate.PLZ,
                Ort = candidate.Ort,
                OpeningHours = candidate.OpeningHours,
                SourceId = candidate.SourceId,
                RawSourceData = candidate.RawSourceData,
                Latitude = candidate.Latitude,
                Longitude = candidate.Longitude,
                DistanceKm = candidate.DistanceKm,
                QualityScore = candidate.QualityScore,
                Quelle = string.IsNullOrWhiteSpace(sources)
                    ? "Online-Suche"
                    : "Online-Suche: " + sources,
                Status = "Neu",
                HatAntwort = "Nein",
                Notizen = BuildSearchCandidateNote(candidate)
            };
        }

        private string BuildSearchCandidateNote(SearchResultCandidate candidate)
        {
            List<string> notes = new();

            if (!candidate.HasEmail)
            {
                notes.Add("Ohne E-Mail übernommen.");
            }

            if (candidate.DistanceKm.HasValue)
            {
                notes.Add($"Entfernung laut Online-Suche: {candidate.DistanceKm.Value:0.0} km.");
            }
            else
            {
                notes.Add("Keine sichere Distanzprüfung möglich.");
            }

            if (!string.IsNullOrWhiteSpace(candidate.Notes))
            {
                notes.Add(candidate.Notes);
            }

            return string.Join("\r\n", notes);
        }

        private int EnsureInitialTasksForAllPractices()
        {
            return _taskGenerationService.EnsureInitialTasks(_practiceDataStore.LoadPractices());
        }

        private void RefreshTaskViews()
        {
            if (dashboardOverview != null && !dashboardOverview.IsDisposed)
            {
                dashboardOverview.LoadData();
            }

            if (taskDashboard != null && !taskDashboard.IsDisposed)
            {
                taskDashboard.LoadTasks();
            }

            if (calendarDashboard != null && !calendarDashboard.IsDisposed)
            {
                calendarDashboard.SetTasks(_taskStore.LoadOpenTasks());
            }
        }

        private async void btnCheckMail_Click(object? sender, EventArgs e)
        {
            await CheckMailAsync(showNoNewMessage: true);
        }

        private void btnRefreshMailActions_Click(object? sender, EventArgs e)
        {
            RefreshMailActions();
        }

        public void RefreshMailActionsFromChild()
        {
            RefreshMailActions();
            _ = SendQueuedMailsAutomaticallyAsync();
        }

        private async void btnSendDueMails_Click(object? sender, EventArgs e)
        {
            if (_sendingOutbox)
            {
                return;
            }

            dgvMailActions.EndEdit();
            List<MailActionItem> selected = _mailActions.Where(action => action.ShouldSend).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show(this, "Bitte markiere mindestens eine Mail.", "Postausgang",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<MailActionItem> batch = selected.Take(MaxMailsPerSendRun).ToList();
            int remaining = selected.Count - batch.Count;
            string confirmation = $"{batch.Count} markierte Mail(s) senden?";
            if (remaining > 0)
            {
                confirmation += $"\n\n{remaining} weitere Mail(s) bleiben für den nächsten Durchlauf im Postausgang.";
            }

            if (MessageBox.Show(this, confirmation, "Mails senden", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                return;
            }

            await RunOutboxBatchAsync(batch, interactive: true);
        }

        private void RefreshMailActions()
        {
            _mailActions.Clear();
            foreach (MailActionItem action in CreateQueuedReplyMailActions())
            {
                _mailActions.Add(action);
            }

            if (!_sendingOutbox)
            {
                btnSendDueMails.Enabled = _mailActions.Count > 0;
                int held = _mailActions.Count(action => action.RequiresManualRetry);
                lblMailSendStatus.Text = held > 0 ? $"{_mailActions.Count} im Postausgang, davon {held} zur Prüfung." :
                    $"{_mailActions.Count} Mail(s) im Postausgang.";
            }
            RefreshSentMailView();
        }

        private List<MailActionItem> CreateQueuedReplyMailActions()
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

        private PracticeEntry? FindPracticeForHistoryEntry(MailHistoryEntry historyEntry)
        {
            return _practices.FirstOrDefault(practice =>
                string.Equals(MailHistoryStore.CreatePracticeKey(practice), historyEntry.PracticeKey, StringComparison.OrdinalIgnoreCase));
        }

        private MailActionItem? CreateMailActionItem(PracticeEntry practice, DateTime today)
        {
            string status = practice.Status?.Trim() ?? "";
            string hatAntwort = practice.HatAntwort?.Trim() ?? "";

            if (status == "Ungeeignet" || status == "Absage")
            {
                return null;
            }

            if (status == "Neu")
            {
                return new MailActionItem
                {
                    Practice = practice,
                    ShouldSend = true,
                    Aktion = "Erstkontakt senden",
                    PraxisName = practice.Name,
                    Ort = practice.Ort,
                    Email = practice.Email,
                    Status = practice.Status ?? "",
                    Mailart = "Erstkontaktmail",
                    Grund = "Praxis ist neu und wurde noch nicht angeschrieben.",
                    FaelligSeit = today.ToString("dd.MM.yyyy"),
                    Priority = 1000
                };
            }

            if (status == "AusgewÃ¤hlt")
            {
                return new MailActionItem
                {
                    Practice = practice,
                    ShouldSend = true,
                    Aktion = "Erstkontakt senden",
                    PraxisName = practice.Name,
                    Ort = practice.Ort,
                    Email = practice.Email,
                    Status = practice.Status ?? "",
                    Mailart = "Erstkontaktmail",
                    Grund = "Praxis wurde manuell fÃ¼r den Erstkontakt ausgewÃ¤hlt.",
                    FaelligSeit = today.ToString("dd.MM.yyyy"),
                    Priority = 950
                };
            }

            if (status == "Angefragt")
            {
                DateTime? lastRequestDate = TryParseDate(practice.LetzteAnfrageAm);

                if (lastRequestDate.HasValue)
                {
                    int daysSinceLastRequest = (today - lastRequestDate.Value.Date).Days;

                    if (daysSinceLastRequest >= _noResponseFollowUpDays &&
                       !string.Equals(hatAntwort, "Ja", StringComparison.OrdinalIgnoreCase))
                    {
                        return new MailActionItem
                        {
                            Practice = practice,
                            ShouldSend = true,
                            Aktion = "Nachfrage senden",
                            PraxisName = practice.Name,
                            Ort = practice.Ort,
                            Email = practice.Email,
                            Status = practice.Status ?? "",
                            Mailart = "Nachfrage bei keiner Antwort",
                            Grund = $"Seit {daysSinceLastRequest} Tagen keine Antwort auf die letzte Anfrage. Eingestellt sind {_noResponseFollowUpDays} Tage.",
                            FaelligSeit = lastRequestDate.Value.AddDays(_noResponseFollowUpDays).ToString("dd.MM.yyyy"),
                            Priority = 900
                        };
                    }
                }
                else
                {
                    return new MailActionItem
                    {
                        Practice = practice,
                        ShouldSend = false,
                        Aktion = "Datum prÃ¼fen",
                        PraxisName = practice.Name,
                        Ort = practice.Ort,
                        Email = practice.Email,
                        Status = practice.Status ?? "",
                        Mailart = "Nachfrage bei keiner Antwort",
                        Grund = "Status ist Angefragt, aber LetzteAnfrageAm ist leer oder ungÃ¼ltig.",
                        FaelligSeit = "",
                        Priority = 300
                    };
                }
            }

            if (status == "Warteliste")
            {
                DateTime? followUpDate = TryParseDate(practice.WiedervorlageAm);

                if (followUpDate.HasValue && followUpDate.Value.Date <= today)
                {
                    int daysOverdue = (today - followUpDate.Value.Date).Days;

                    string reason = daysOverdue == 0
                        ? "Wiedervorlage ist heute fÃ¤llig."
                        : $"Wiedervorlage ist seit {daysOverdue} Tagen fÃ¤llig.";

                    return new MailActionItem
                    {
                        Practice = practice,
                        ShouldSend = true,
                        Aktion = "Warteliste nachfragen",
                        PraxisName = practice.Name,
                        Ort = practice.Ort,
                        Email = practice.Email,
                        Status = practice.Status ?? "",
                        Mailart = "Nachfrage wegen Warteliste",
                        Grund = reason,
                        FaelligSeit = followUpDate.Value.ToString("dd.MM.yyyy"),
                        Priority = 800
                    };
                }
            }

            if (status == "Wiedervorlage")
            {
                DateTime? followUpDate = TryParseDate(practice.WiedervorlageAm);

                if (followUpDate.HasValue && followUpDate.Value.Date <= today)
                {
                    int daysOverdue = (today - followUpDate.Value.Date).Days;

                    string reason = daysOverdue == 0
                        ? "Wiedervorlage ist heute fÃ¤llig."
                        : $"Wiedervorlage ist seit {daysOverdue} Tagen fÃ¤llig.";

                    return new MailActionItem
                    {
                        Practice = practice,
                        ShouldSend = true,
                        Aktion = "Wiedervorlage prÃ¼fen",
                        PraxisName = practice.Name,
                        Ort = practice.Ort,
                        Email = practice.Email,
                        Status = practice.Status ?? "",
                        Mailart = "Nachfrage bei keiner Antwort",
                        Grund = reason,
                        FaelligSeit = followUpDate.Value.ToString("dd.MM.yyyy"),
                        Priority = 700
                    };
                }
            }

            return null;
        }

        private DateTime? TryParseDate(string dateText)
        {
            if (string.IsNullOrWhiteSpace(dateText))
            {
                return null;
            }

            string trimmedDate = dateText.Trim();

            string[] formats =
            {
                "dd.MM.yyyy",
                "d.M.yyyy",
                "yyyy-MM-dd",
                "dd.MM.yy",
                "d.M.yy"
            };

            if (DateTime.TryParseExact(
                    trimmedDate,
                    formats,
                    CultureInfo.GetCultureInfo("de-DE"),
                    DateTimeStyles.None,
                    out DateTime parsedDate))
            {
                return parsedDate;
            }

            if (DateTime.TryParse(
                    trimmedDate,
                    CultureInfo.GetCultureInfo("de-DE"),
                    DateTimeStyles.None,
                    out parsedDate))
            {
                return parsedDate;
            }

            return null;
        }

        private int CalculatePriority(PracticeEntry practice)
        {
            int priority = 0;

            string status = practice.Status?.Trim() ?? "";

            if (status == "Neu")
            {
                priority += 1000;
            }
            else if (status == "AusgewÃ¤hlt")
            {
                priority += 950;
            }
            else if (status == "Termin mÃ¶glich")
            {
                priority += 900;
            }
            else if (status == "RÃ¼ckruf nÃ¶tig")
            {
                priority += 850;
            }
            else if (status == "Unterlagen nÃ¶tig")
            {
                priority += 800;
            }
            else if (status == "Antwort erhalten")
            {
                priority += 700;
            }
            else if (status == "Warteliste")
            {
                priority += 600;
            }
            else if (status == "Wiedervorlage")
            {
                priority += 550;
            }
            else if (status == "Angefragt")
            {
                priority += 400;
            }
            else if (status == "Absage")
            {
                priority -= 500;
            }
            else if (status == "Ungeeignet")
            {
                priority -= 800;
            }

            if (string.Equals(practice.HatAntwort, "Ja", StringComparison.OrdinalIgnoreCase))
            {
                priority += 50;
            }

            DateTime today = DateTime.Today;

            DateTime? followUpDate = TryParseDate(practice.WiedervorlageAm);

            if (followUpDate.HasValue)
            {
                if (followUpDate.Value.Date <= today)
                {
                    priority += 250;
                }
                else
                {
                    int daysUntilFollowUp = (followUpDate.Value.Date - today).Days;

                    if (daysUntilFollowUp <= 7)
                    {
                        priority += 100;
                    }
                }
            }

            DateTime? lastRequestDate = TryParseDate(practice.LetzteAnfrageAm);

            if (status == "Angefragt" && lastRequestDate.HasValue)
            {
                int daysSinceLastRequest = (today - lastRequestDate.Value.Date).Days;

                if (daysSinceLastRequest >= 14 &&
                    !string.Equals(practice.HatAntwort, "Ja", StringComparison.OrdinalIgnoreCase))
                {
                    priority += 300;
                }
            }

            return priority;
        }

        private string ReplacePlaceholders(string template, PracticeEntry practice)
        {
            string result = template ?? "";

            result = result.Replace("{PraxisName}", practice.Name ?? "");
            result = result.Replace("{Typ}", practice.Typ ?? "");
            result = result.Replace("{Ort}", practice.Ort ?? "");
            result = result.Replace("{PLZ}", practice.PLZ ?? "");
            result = result.Replace("{Email}", practice.Email ?? "");
            result = result.Replace("{ErsteAnfrageAm}", practice.ErsteAnfrageAm ?? "");
            result = result.Replace("{LetzteAnfrageAm}", practice.LetzteAnfrageAm ?? "");
            result = result.Replace("{LetzteAntwortAm}", practice.LetzteAntwortAm ?? "");
            result = result.Replace("{WartezeitOderTermin}", practice.WartezeitOderTermin ?? "");
            result = result.Replace("{Wartezeit}", ExtractWaitingTimeText(practice.WartezeitOderTermin ?? ""));
            result = result.Replace("{Termin}", ExtractAppointmentText(practice.WartezeitOderTermin ?? ""));
            result = result.Replace("{NaechsteAktion}", practice.NaechsteAktion ?? "");
            result = result.Replace("{WiedervorlageAm}", practice.WiedervorlageAm ?? "");

            return result;
        }

        private static string ExtractWaitingTimeText(string value)
        {
            return value.Contains("Wartezeit", StringComparison.OrdinalIgnoreCase) ? value : "";
        }

        private static string ExtractAppointmentText(string value)
        {
            return DateTime.TryParse(value, out DateTime appointment)
                ? appointment.ToString("dd.MM.yyyy HH:mm")
                : DateTime.Today.ToString("dd.MM.yyyy");
        }

        private void btnCheckMail_Click_1(object sender, EventArgs e)
        {

        }

    }
}

