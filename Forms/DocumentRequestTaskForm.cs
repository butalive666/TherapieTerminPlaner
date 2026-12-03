using System.Text.Json;

namespace TherapieTerminPlaner
{
    public class DocumentRequestTaskForm : GuidedTaskFormBase
    {
        internal static readonly Color DocumentsColor = Color.FromArgb(156, 119, 210);
        private const string FilesAction = "Unterlagen zusammenstellen";
        private const string MailAction = "Per Mail senden";
        private const string PostAction = "Per Post senden";
        private const string ResetAction = "Zurücksetzen";
        private const string SendAction = "Senden";
        private const int DefaultReminderDays = 2;
        private readonly AppSettingsStore _settings = new();
        private readonly PracticeTaskStore _tasks = new();
        private readonly MailHistoryStore _history = new();
        private readonly Dictionary<string, DocumentDraft> _drafts = new(StringComparer.OrdinalIgnoreCase);
        private bool _busy;

        public DocumentRequestTaskForm(string? initialTaskId = null)
            : base(
                "Unterlagen senden",
                DocumentsColor,
                [PracticeTaskTypes.SendDocuments],
                [FilesAction, MailAction, PostAction, ResetAction, "", "", "", SendAction],
                showContactHistory: true,
                initialTaskId: initialTaskId,
                taskCardHeightPercent: 27f,
                showTaskMetadata: false)
        {
            foreach (Button button in ActionButtons)
            {
                button.Click += async (_, _) => await HandleActionAsync(button);
            }
            CurrentTaskChanged += (_, _) => ShowDraft();
            FormClosing += (_, e) => e.Cancel |= _busy;
            ActionEditor.AccessibleName = "Versandvorschau";
            ShowDraft();
        }

        private async Task HandleActionAsync(Button button)
        {
            if (_busy || CurrentTask is not { } task || !CanWorkOnTask(task)) return;
            try
            {
                DocumentDraft draft = GetDraft(task);
                switch (button.Text)
                {
                    case FilesAction:
                        ChooseFiles(draft);
                        break;
                    case MailAction:
                        await PrepareMailAsync(task, draft);
                        break;
                    case PostAction:
                        PreparePost(draft);
                        break;
                    case ResetAction:
                        ResetDraft(task, draft);
                        break;
                    case SendAction:
                        await SendAsync(task, draft, button);
                        break;
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Unterlagenversand", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                ShowDraft();
            }
        }

        private void ChooseFiles(DocumentDraft draft)
        {
            using DocumentSelectionForm form = new(DocumentsColor, draft.Files, _settings.Load());
            if (ShowOverContactHistory(form) == DialogResult.OK && !draft.Files.SequenceEqual(form.Files))
            {
                draft.Files = form.Files.ToList();
                draft.Plan = null;
            }
        }

        private async Task PrepareMailAsync(PracticeTask task, DocumentDraft draft)
        {
            PracticeEntry practice = RequirePractice();
            MailSettings settings = _settings.Load().Mail;
            MailHistoryEntry? source = FindSourceMail(task, practice);
            try
            {
                SetBusy(true);
                draft.Plan = await Task.Run(() => DocumentDispatchMail.PrepareReply(settings, task, practice, source, draft.Files));
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void PreparePost(DocumentDraft draft)
        {
            PracticeEntry practice = RequirePractice();
            string address = $"{practice.Name}\r\n{practice.Strasse}\r\n{(practice.PLZ + " " + practice.Ort).Trim()}".Trim();
            if (string.IsNullOrWhiteSpace(practice.Strasse) || string.IsNullOrWhiteSpace(practice.PLZ) ||
                string.IsNullOrWhiteSpace(practice.Ort))
            {
                address += "\r\n\r\nPostadresse unvollständig. Bitte vor dem Versand ergänzen.";
            }
            using DocumentSelectionForm form = new(DocumentsColor, draft.Files, address, draft.Days);
            if (ShowOverContactHistory(form) != DialogResult.OK) return;

            PostalDocumentReminder reminder = new(DateTime.Today.AddDays(form.Days), practice.Name, address,
                form.Files.Select(file => file.Name).ToArray());
            draft.Plan = DocumentDispatchMail.PreparePostal(_settings.Load().Mail, reminder);
            draft.Files = form.Files.ToList();
            draft.Days = form.Days;
        }

        private void ResetDraft(PracticeTask task, DocumentDraft draft)
        {
            if (draft.Plan?.CanReset == false) return;
            if (draft.Saved.Length > 0)
            {
                using FileStream dispatchLock = _tasks.LockDocumentDispatch();
                _tasks.SaveDocumentDispatch(task.Id, draft.Saved, "");
            }
            _drafts.Remove(task.Id);
        }

        private async Task SendAsync(PracticeTask task, DocumentDraft draft, Button button)
        {
            if (draft.Plan is not { } plan) return;
            PracticeEntry practice = RequirePractice();
            MailSettings settings = _settings.Load().Mail;
            try
            {
                SetBusy(true);
                button.Text = "Sende …";
                DocumentDispatchSender sender = new(_tasks, _history);
                if (!await sender.SendAsync(task, practice, settings, plan, draft.Saved, ConfirmDelivery,
                    (part, progress) => button.Text = progress.Phase == MailSendPhase.Waiting
                        ? $"Weiter in {progress.SecondsUntilNext} s" : $"Mail {part.Number}/{plan.Parts.Count}"))
                {
                    return;
                }
                _drafts.Remove(task.Id);
                LoadData();
                string text = plan.Reminder is { } reminder
                    ? $"Kalender und Checkliste wurden an {plan.RecipientAddress} gesendet. Die Aufgabe „Postversand prüfen“ ist für den {reminder.Date:dd.MM.yyyy} angelegt."
                    : $"{plan.Parts.Count} {(plan.Parts.Count == 1 ? "Mail wurde" : "Mails wurden")} an {plan.RecipientAddress} gesendet.";
                MessageBox.Show(this, text, "Unterlagenversand", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            finally
            {
                button.Text = SendAction;
                SetBusy(false);
                if (CurrentTask?.Id == task.Id)
                {
                    ReloadSavedDraft(task, draft);
                }
            }
        }

        private DocumentDeliveryDecision ConfirmDelivery(DocumentDispatchPart part)
        {
            DialogResult decision = MessageBox.Show(this,
                $"Der letzte Versand von „{part.Subject}“ hat einen unklaren Status. Prüfe die Zustellung mit der folgenden Nachrichten-ID.\n\n" +
                $"{part.MessageId}\n\nIst die Nachricht angekommen?\n\n" +
                "Ja übernimmt sie als gesendet. Wähle Nein nur, wenn der Versand sicher fehlgeschlagen ist. " +
                "Dieser Teil wird dann erneut gesendet. Abbrechen lässt den Status offen.",
                "Zustellung prüfen", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button3);
            return decision switch
            {
                DialogResult.Yes => DocumentDeliveryDecision.Delivered,
                DialogResult.No => DocumentDeliveryDecision.Resend,
                _ => DocumentDeliveryDecision.Cancel
            };
        }

        private PracticeEntry RequirePractice() =>
            CurrentPractice ?? throw new InvalidOperationException("Für diese Aufgabe wurde keine Praxis gefunden.");

        private MailHistoryEntry? FindSourceMail(PracticeTask task, PracticeEntry practice)
        {
            List<MailHistoryEntry> received = _history.LoadForPractice(practice, includeLegacy: true)
                .Where(entry => entry.Direction.Equals("Eingehend", StringComparison.OrdinalIgnoreCase)).ToList();
            string suffix = "-" + PracticeTaskTypes.SendDocuments;
            if (task.Id.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                string id = task.Id[..^suffix.Length];
                return received.FirstOrDefault(entry => string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase));
            }
            const string subjectPrefix = "Mail: ";
            return task.Notes.StartsWith(subjectPrefix, StringComparison.Ordinal)
                ? received.FirstOrDefault(entry => string.Equals(entry.Subject, task.Notes[subjectPrefix.Length..], StringComparison.OrdinalIgnoreCase))
                : null;
        }

        private DocumentDraft GetDraft(PracticeTask task)
        {
            if (!_drafts.TryGetValue(task.Id, out DocumentDraft? draft))
            {
                draft = new DocumentDraft();
                ReloadSavedDraft(task, draft);
                _drafts.Add(task.Id, draft);
            }
            return draft;
        }

        private void ReloadSavedDraft(PracticeTask task, DocumentDraft draft)
        {
            string saved = _tasks.LoadDocumentDispatch(task.Id);
            if (saved.Length == 0)
            {
                if (draft.Saved.Length > 0) _drafts.Remove(task.Id);
                return;
            }
            DocumentDispatchPlan plan = JsonSerializer.Deserialize<DocumentDispatchPlan>(saved)
                ?? throw new InvalidOperationException("Der gespeicherte Versand konnte nicht gelesen werden.");
            draft.Plan = plan;
            draft.Saved = saved;
        }

        private void ShowDraft()
        {
            ActionEditor.ReadOnly = true;
            DocumentDraft? draft = null;
            string preview = "";
            if (CurrentTask is { } task)
            {
                try
                {
                    draft = GetDraft(task);
                    preview = BuildPreview(draft);
                }
                catch (Exception error)
                {
                    preview = "Der Versandentwurf konnte nicht geöffnet werden.\r\n" + error.Message;
                }
            }

            bool editable = draft != null && draft.Saved.Length == 0;
            foreach (Button button in ActionButtons)
            {
                button.Enabled = button.Text switch
                {
                    SendAction => draft?.Plan != null,
                    ResetAction => draft != null && draft.Plan?.CanReset != false,
                    _ => editable
                };
            }
            SelectAction(draft?.Plan is { } plan ? plan.Reminder == null ? MailAction : PostAction : "");
            ActionEditor.Text = preview;
            ActionEditor.Select(0, 0);
            ActionEditor.ScrollToCaret();
        }

        private static string BuildPreview(DocumentDraft draft)
        {
            if (draft.Plan is not { } plan)
            {
                return draft.Files.Count == 0 ? "" : "Ausgewählte Dateien\r\n" +
                    string.Join("\r\n", draft.Files.Select(file => "- " + file.Name));
            }

            if (plan.Reminder is { } reminder)
            {
                return $"Kalendereintrag und Checkliste vorbereitet\r\n" +
                    $"An: {plan.RecipientAddress}\r\nErinnerung am {reminder.Date:dd.MM.yyyy}\r\n\r\n" + reminder.ToText();
            }
            return string.Join("\r\n\r\n", plan.Parts.Select(part =>
                (plan.Parts.Count > 1 ? $"Mail {part.Number}/{plan.Parts.Count}\r\n" : "") +
                (part.State == DocumentMailState.Sent ? "Bereits gesendet\r\n" :
                    part.State == DocumentMailState.Sending ? "Zustellung noch unklar\r\n" : "") +
                $"An: {plan.RecipientAddress}\r\nBetreff: {part.Subject}\r\n\r\n{part.Body}"));
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            ContentPanel.Enabled = !busy;
            BottomActionPanel.Enabled = !busy;
        }

        private sealed class DocumentDraft
        {
            internal List<DocumentFile> Files { get; set; } = [];
            internal int Days { get; set; } = DefaultReminderDays;
            internal DocumentDispatchPlan? Plan { get; set; }
            internal string Saved { get; set; } = "";
        }
    }
}
