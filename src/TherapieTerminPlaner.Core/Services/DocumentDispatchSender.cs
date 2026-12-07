using System.Text.Json;

namespace TherapieTerminPlaner
{
    internal enum DocumentDeliveryDecision { Cancel, Delivered, Resend }

    internal sealed class DocumentDispatchSender(PracticeTaskStore taskStore, MailHistoryStore mailHistory)
    {
        private readonly MailService _mail = new();

        internal async Task<bool> SendAsync(PracticeTask task, PracticeEntry practice, MailSettings settings,
            DocumentDispatchPlan plan, string previous, Func<DocumentDispatchPart, Task<DocumentDeliveryDecision>> resolveDelivery,
            Action<DocumentDispatchPart, MailSendProgress> progress)
        {
            using FileStream dispatchLock = taskStore.LockDocumentDispatch();
            if (taskStore.LoadDocumentDispatch(task.Id) != previous)
            {
                throw new InvalidOperationException("Der Versand wurde inzwischen geändert. Prüfe den aktuellen Stand.");
            }
            if (!string.Equals(settings.EmailAddress.Trim(), plan.SenderAddress, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Dieser Entwurf wurde für das Absenderkonto {plan.SenderAddress} erstellt.");
            }

            string snapshot = previous;
            void Save()
            {
                string json = JsonSerializer.Serialize(plan);
                taskStore.SaveDocumentDispatch(task.Id, snapshot, json);
                snapshot = json;
            }

            void SetState(DocumentDispatchPart part, DocumentMailState state)
            {
                DocumentMailState before = part.State;
                part.State = state;
                try
                {
                    Save();
                }
                catch
                {
                    part.State = before;
                    throw;
                }
            }

            PracticeEntry? historyPractice = plan.Reminder == null ? practice : null;
            string ReceiptId(DocumentDispatchPart part) => $"unterlagenversand-{task.Id}-{part.Number}";

            MailHistoryEntry CreateReceipt(DocumentDispatchPart part) => new()
            {
                Id = ReceiptId(part),
                PracticeKey = historyPractice?.Id ?? "",
                PracticeName = historyPractice?.Name ?? "",
                PracticeEmail = historyPractice?.Email ?? "",
                ReplyToHistoryEntryId = plan.SourceHistoryId,
                InReplyToMessageId = plan.ReplyMessageId(part)
            };

            void RecordManuallyConfirmedMail(DocumentDispatchPart part)
            {
                MailHistoryEntry receipt = CreateReceipt(part);
                receipt.Direction = "Ausgehend";
                receipt.MailType = plan.MailType;
                receipt.From = plan.SenderAddress;
                receipt.To = plan.RecipientAddress;
                receipt.Subject = part.Subject;
                receipt.BodyText = part.Body;
                receipt.SourceMessageId = part.MessageId;
                DateTime now = DateTime.Now;
                receipt.SentOrReceivedAt = DateTextFormatter.FormatDate(now);
                receipt.SortTimestamp = DateTextFormatter.FormatSortTimestamp(now);
                receipt.AttachmentPaths = part.Files.Select(file => file.Path).ToList();
                receipt.AttachmentFileNames = plan.Reminder == null ? part.Files.Select(file => file.Name).ToList() :
                    [PostalDocumentReminder.CalendarFileName, PostalDocumentReminder.ChecklistFileName];
                mailHistory.Update(receipt);
            }

            List<DocumentDispatchPart> uncertain = plan.Parts.Where(part => part.State == DocumentMailState.Sending).ToList();
            if (uncertain.Count > 0)
            {
                HashSet<string> sent = (historyPractice == null ? mailHistory.LoadSentMails() :
                    mailHistory.LoadForPractice(historyPractice))
                    .Where(entry => entry.Direction == "Ausgehend" && !entry.IsQueuedForSend)
                    .Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal);
                foreach (DocumentDispatchPart part in uncertain)
                {
                    if (sent.Contains(ReceiptId(part)))
                    {
                        SetState(part, DocumentMailState.Sent);
                        continue;
                    }
                    switch (await resolveDelivery(part))
                    {
                        case DocumentDeliveryDecision.Delivered:
                            RecordManuallyConfirmedMail(part);
                            SetState(part, DocumentMailState.Sent);
                            break;
                        case DocumentDeliveryDecision.Resend:
                            SetState(part, DocumentMailState.Pending);
                            break;
                        default:
                            return false;
                    }
                }
            }

            List<DocumentDispatchPart> pending = plan.Parts.Where(part => part.State == DocumentMailState.Pending).ToList();
            if (pending.Count > 0)
            {
                string password = MailService.GetConfiguredSmtpPassword(settings);
                if (snapshot.Length == 0) Save();

                List<MailSendItem> items = pending.Select(part => new MailSendItem(plan.RecipientName, plan.RecipientAddress,
                    () => DocumentDispatchMail.CreateForSend(settings, plan, part),
                    message =>
                    {
                        mailHistory.RecordSentMail(historyPractice, message, plan.MailType, DateTime.Now,
                            queuedEntry: CreateReceipt(part), attachmentPaths: part.Files.Select(file => file.Path));
                        SetState(part, DocumentMailState.Sent);
                    },
                    () => SetState(part, DocumentMailState.Sending))).ToList();
                MailSendBatchResult result = await _mail.SendBatchAsync(settings, password, items,
                    status => progress(pending[status.Index], status), stopOnFailure: true);

                foreach (MailSendFailure failure in result.Failures.Where(failure => !failure.DeliveryUncertain))
                {
                    DocumentDispatchPart part = pending[failure.ItemIndex];
                    if (part.State == DocumentMailState.Sending) SetState(part, DocumentMailState.Pending);
                }
                if (result.FailureCount > 0 || result.RecordingFailures.Count > 0 || result.StoppedEarly)
                {
                    throw new InvalidOperationException(result.FormatSummary());
                }
            }

            if (!plan.Parts.All(part => part.State == DocumentMailState.Sent))
            {
                throw new InvalidOperationException("Es sind noch offene Nachrichten vorhanden.");
            }
            PracticeTask? followUp = plan.Reminder is { } reminder ? new PracticeTask
            {
                Id = $"{task.Id}-{PracticeTaskTypes.ReviewPostalDocuments}",
                PracticeId = task.PracticeId,
                Type = PracticeTaskTypes.ReviewPostalDocuments,
                Title = PostalDocumentReminder.Title,
                Description = "Prüfen, ob die Unterlagen an die Praxis verschickt wurden.",
                Channel = "Post",
                DueAt = reminder.Date,
                PriorityBase = task.PriorityBase,
                DisplayLane = task.DisplayLane,
                ColorKey = "Documents",
                IsFollowUp = true,
                Source = "Unterlagen per Post",
                CalendarExportEnabled = true,
                CalendarExportedAt = DateTime.Now,
                CalendarUid = plan.Parts[0].MessageId,
                Notes = reminder.ToText()
            } : null;
            taskStore.CompleteDocumentDispatch(task, snapshot, followUp);
            return true;
        }
    }
}
