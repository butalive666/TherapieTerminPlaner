using System.Text.Json;

namespace TherapieTerminPlaner
{
    public class ReplyQuestionTaskForm : GuidedTaskFormBase
    {
        private const string QuestionAction = "Rückfrage";
        private const string AppointmentAction = "Terminvorschläge";
        private const string DocumentsAction = "Unterlagen gefordert";
        private const string DeclineAction = "Absage";
        private const string CallbackAction = "Telefonischer Rückruf";
        private const string ResetAction = "Zurücksetzen";
        private const string SendAction = "Senden";
        private const string DatePlaceholder = "Hier mit + einen Terminvorschlag hinzufügen.";
        private const string QuestionLead = "Zu Ihrer Nachricht habe ich noch eine Rückfrage:";
        private const string AppointmentLead = "Für ein Gespräch bei Ihnen könnte ich Ihnen folgende Termine anbieten:";
        private const string DocumentsNotice = "Die angeforderten Unterlagen sende ich Ihnen in einer separaten E-Mail nach.";
        private const string SignOff = "Mit freundlichen Grüßen";
        private const string QuoteHeader = "----- Ursprüngliche Nachricht -----";
        private const string Paragraph = "\r\n\r\n";

        [Flags]
        private enum ReplyOptions { None = 0, Question = 1, Appointments = 2, Documents = 4, Decline = 8 }

        private readonly AppSettingsStore _settings = new();
        private readonly PracticeTaskStore _tasks = new();
        private readonly MailHistoryStore _history = new();
        private readonly Dictionary<string, ReplyDraft> _drafts = new(StringComparer.OrdinalIgnoreCase);
        private readonly DateTimePicker _date = new()
        {
            Dock = DockStyle.Fill, Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yy",
            MinDate = DateTime.Today, AccessibleName = "Datum für den Terminvorschlag"
        };
        private readonly ComboBox _period = new()
        {
            Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Tageszeit"
        };
        private readonly Button _addDate = new()
        {
            Text = "+", Dock = DockStyle.Fill, AccessibleName = "Terminvorschlag hinzufügen"
        };
        private readonly Button _question;
        private readonly Button _appointment;
        private readonly Button _documents;
        private readonly Button _decline;
        private readonly Button _callback;
        private readonly Button _reset;
        private readonly Button _send;
        private ReplyDraft? _draft;
        private bool _busy;

        public ReplyQuestionTaskForm(string? initialTaskId = null)
            : base("Antworten und Rückfragen", Color.FromArgb(238, 204, 92),
                [PracticeTaskTypes.ReviewReply, PracticeTaskTypes.AnswerQuestion],
                [QuestionAction, AppointmentAction, DocumentsAction, "", DeclineAction, CallbackAction, "", ResetAction,
                    "", "", "", SendAction],
                showContactHistory: true, initialTaskId: initialTaskId, taskCardHeightPercent: 33f, actionRowHeight: 39)
        {
            (_question, _appointment, _documents, _decline, _callback, _reset, _send) =
                (ActionButtons[0], ActionButtons[1], ActionButtons[2], ActionButtons[3],
                    ActionButtons[4], ActionButtons[5], ActionButtons[6]);
            AddTaskTile(ActionTiles, CreatePlaceholder(), 3, 0);
            AddTaskTile(ActionTiles, CreatePlaceholder(), 2, 1);

            _period.Items.AddRange(["Vormittags", "Nachmittags"]);
            AddTaskTile(ActionTiles, _date, 0, 2);
            AddTaskTile(ActionTiles, _period, 1, 2);
            AddTaskTile(ActionTiles, _addDate, 2, 2);
            ActionEditor.AccessibleName = "Antwortmail";

            _question.Click += (_, _) => ToggleReply(ReplyOptions.Question);
            _appointment.Click += (_, _) => ToggleReply(ReplyOptions.Appointments);
            _documents.Click += (_, _) => ToggleReply(ReplyOptions.Documents);
            _decline.Click += (_, _) => ToggleReply(ReplyOptions.Decline);
            _callback.Click += (_, _) =>
            {
                if (_draft is not { PendingPlan: null } draft) return;
                draft.CallbackRequested = !draft.CallbackRequested;
                RefreshActions();
            };
            _reset.Click += (_, _) => ResetDraft();
            _addDate.Click += (_, _) => AddAppointment();
            _send.Click += async (_, _) => await SendAsync();
            CurrentTaskChanging += (_, _) => SaveEditor();
            CurrentTaskChanged += (_, _) => LoadDraft();
            FormClosing += (_, e) => e.Cancel |= _busy;
            LoadDraft();
        }

        private static Button CreatePlaceholder() => new()
        {
            Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat, Enabled = false, TabStop = false
        };

        private void LoadDraft()
        {
            _draft = null;
            try
            {
                if (CurrentTask is { } task && CurrentPractice is { } practice)
                {
                    if (!_drafts.TryGetValue(task.Id, out _draft))
                    {
                        _draft = new ReplyDraft(_history.FindIncomingForTask(task, practice));
                        ReloadDispatch(task, _draft);
                        _drafts.Add(task.Id, _draft);
                    }
                }
                _date.Value = DateTime.Today;
                _period.SelectedIndex = 0;
                ShowEditor();
            }
            catch (Exception error)
            {
                _draft = null;
                ActionEditor.Text = $"Der Entwurf konnte nicht geöffnet werden.\r\n{error.Message}";
            }
            RefreshActions();
        }

        private void SaveEditor()
        {
            if (_draft is { PendingPlan: null, Options: not ReplyOptions.None } draft)
            {
                draft.Body = ActionEditor.Text;
                if (draft.Options.HasFlag(ReplyOptions.Question) && FindQuestion(draft.Body) is { } question)
                {
                    draft.Question = draft.Body[question.Start..question.End];
                }
            }
        }

        private void ShowEditor()
        {
            string notes = CurrentTask?.Notes ?? "";
            if (_draft is { Source: null })
            {
                notes = (notes + "\r\n\r\nDie ursprüngliche E-Mail wurde im Kontaktverlauf nicht gefunden.").TrimStart();
            }
            ActionEditor.Text = _draft?.PendingPlan?.Parts[0].Body ??
                (_draft is { Options: not ReplyOptions.None } draft ? draft.Body : notes);
            ActionEditor.Select(0, 0);
            ActionEditor.ScrollToCaret();
        }

        private void ToggleReply(ReplyOptions option)
        {
            if (_draft is not { PendingPlan: null, Source: not null } draft) return;
            try
            {
                string displayName = _settings.Load().Mail.DisplayName;
                SaveEditor();
                ReplyOptions previous = draft.Options;
                if (option == ReplyOptions.Decline)
                {
                    draft.Options = previous == ReplyOptions.Decline ? ReplyOptions.None : ReplyOptions.Decline;
                }
                else
                {
                    draft.Options = (previous & ~ReplyOptions.Decline) ^ option;
                }

                draft.Body = CreateBody(draft, displayName);
                ShowEditor();
                if (option == ReplyOptions.Question && draft.Options.HasFlag(ReplyOptions.Question) &&
                    FindQuestion(draft.Body) is { } question)
                {
                    ActionEditor.Select(question.Start, 0);
                    ActionEditor.Focus();
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            RefreshActions();
        }

        private static string CreateBody(ReplyDraft draft, string displayName)
        {
            if (draft.Options == ReplyOptions.None || draft.Source is not { } source) return "";
            string signature = MailTemplateService.ReplaceOwnName(MailTemplateService.OwnNamePlaceholder, displayName);
            List<string> paragraphs = ["Guten Tag,", "vielen Dank für Ihre Nachricht."];
            if (draft.Options.HasFlag(ReplyOptions.Decline))
                paragraphs.Add("Ich möchte von einem Termin bei Ihnen absehen. Vielen Dank für Ihre Zeit und Ihr Verständnis.");
            if (draft.Options.HasFlag(ReplyOptions.Question))
                paragraphs.Add(QuestionLead + Paragraph + draft.Question);
            if (draft.Options.HasFlag(ReplyOptions.Appointments))
                paragraphs.Add(AppointmentLead + Paragraph + FormatAppointments(draft) + Paragraph +
                    "Bitte teilen Sie mir mit, ob einer dieser Termine für Sie passt.");
            if (draft.Options.HasFlag(ReplyOptions.Documents))
                paragraphs.Add(DocumentsNotice);
            paragraphs.Add($"{SignOff}\r\n{signature}".TrimEnd());
            return string.Join(Paragraph, paragraphs) +
                $"\r\n\r\n{QuoteHeader}\r\nVon: {source.From}\r\nDatum: {source.SentOrReceivedAt}\r\n" +
                $"Betreff: {source.Subject}\r\n\r\n{source.BodyText.ReplaceLineEndings("\r\n").TrimEnd()}";
        }

        private static (int Start, int End)? FindQuestion(string body)
        {
            string startMarker = QuestionLead + Paragraph;
            int start = body.IndexOf(startMarker, StringComparison.Ordinal);
            if (start < 0) return null;
            start += startMarker.Length;
            int end = new[] { AppointmentLead, DocumentsNotice, SignOff, QuoteHeader }
                .Select(next => body.IndexOf(Paragraph + next, start, StringComparison.Ordinal))
                .Where(position => position >= 0)
                .DefaultIfEmpty(-1)
                .Min();
            return end < 0 ? null : (start, end);
        }

        private static string FormatAppointments(ReplyDraft draft) =>
            draft.Appointments.Count == 0 ? DatePlaceholder : string.Join("\r\n", draft.Appointments);

        private void AddAppointment()
        {
            if (_draft is not { PendingPlan: null } draft || !draft.Options.HasFlag(ReplyOptions.Appointments)) return;
            string line = $"- {_date.Value:dddd, dd.MM.yyyy} {_period.Text.ToLowerInvariant()}";
            if (draft.Appointments.Contains(line, StringComparer.Ordinal)) return;

            string existing = FormatAppointments(draft);
            draft.Appointments.Add(line);
            string updated = FormatAppointments(draft);
            string text = ActionEditor.Text;
            int position = text.IndexOf(existing, StringComparison.Ordinal);
            if (position >= 0)
            {
                ActionEditor.Text = text.Remove(position, existing.Length).Insert(position, updated);
            }
            else
            {
                position = text.IndexOf("\r\n\r\n" + SignOff, StringComparison.Ordinal);
                if (position < 0) position = text.IndexOf(QuoteHeader, StringComparison.Ordinal);
                if (position < 0) position = text.Length;
                ActionEditor.Text = text.Insert(position, "\r\n\r\n" + line + "\r\n");
            }
            ActionEditor.Select(position, 0);
            ActionEditor.ScrollToCaret();
        }

        private void RefreshActions()
        {
            bool canWork = CurrentTask is { } task && CanWorkOnTask(task) && _draft != null;
            bool editable = canWork && _draft?.PendingPlan == null;
            ReplyOptions options = _draft?.Options ?? ReplyOptions.None;
            bool callback = _draft?.CallbackRequested == true;
            bool hasSelection = options != ReplyOptions.None || callback;
            bool hasDraft = hasSelection || _draft is { Question.Length: > 0 } || _draft is { Appointments.Count: > 0 };
            _decline.Enabled = editable && _draft?.Source != null;
            _question.Enabled = _appointment.Enabled = _documents.Enabled = _decline.Enabled && options != ReplyOptions.Decline;
            _callback.Enabled = editable;
            _date.Visible = _period.Visible = _addDate.Visible = editable && options.HasFlag(ReplyOptions.Appointments);
            _send.Enabled = canWork && (_draft?.PendingPlan != null || hasSelection);
            _reset.Enabled = canWork && (_draft?.PendingPlan?.CanReset ?? hasDraft);
            ActionEditor.ReadOnly = !editable || options == ReplyOptions.None;
            SelectActions([.. MailActions(options), .. (callback ? new[] { CallbackAction } : [])]);
        }

        private static IEnumerable<string> MailActions(ReplyOptions options)
        {
            if (options.HasFlag(ReplyOptions.Question)) yield return QuestionAction;
            if (options.HasFlag(ReplyOptions.Appointments)) yield return AppointmentAction;
            if (options.HasFlag(ReplyOptions.Documents)) yield return DocumentsAction;
            if (options.HasFlag(ReplyOptions.Decline)) yield return DeclineAction;
        }

        private void ResetDraft()
        {
            if (CurrentTask is not { } task || !CanWorkOnTask(task) ||
                _draft is not { } draft || draft.PendingPlan?.CanReset == false) return;
            try
            {
                if (draft.Snapshot.Length > 0)
                {
                    using FileStream dispatchLock = _tasks.LockDocumentDispatch();
                    _tasks.SaveDocumentDispatch(task.Id, draft.Snapshot, "");
                }
                _drafts.Remove(task.Id);
                LoadDraft();
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                LoadDraftAfterSend(task, draft);
            }
        }

        private async Task SendAsync()
        {
            if (_busy || CurrentTask is not { } task || !CanWorkOnTask(task) ||
                CurrentPractice is not { } practice || _draft is not { } draft) return;
            SaveEditor();
            try
            {
                if (draft.PendingPlan == null && draft.Options == ReplyOptions.None)
                {
                    if (!draft.CallbackRequested) return;
                    using (FileStream dispatchLock = _tasks.LockDocumentDispatch())
                    {
                        _tasks.CompleteDispatch(task, "", [CreateCallbackTask(task, draft.Source)]);
                    }
                }
                else
                {
                    MailSettings settings = _settings.Load().Mail;
                    DocumentDispatchPlan plan = draft.PendingPlan ?? PrepareMail(settings, practice, task, draft);
                    _busy = true;
                    ContentPanel.Enabled = BottomActionPanel.Enabled = false;
                    _send.Text = "Sende …";
                    var sender = new DocumentDispatchSender(_tasks, _history);
                    bool sent = await sender.SendAsync(task, practice, settings, plan, draft.Snapshot, ConfirmDelivery, (_, _) => { });
                    if (!sent) return;
                }
                _drafts.Remove(task.Id);
                _draft = null;
                LoadData();
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _busy = false;
                ContentPanel.Enabled = BottomActionPanel.Enabled = true;
                _send.Text = SendAction;
                if (CurrentTask?.Id == task.Id)
                {
                    LoadDraftAfterSend(task, draft);
                }
            }
        }

        private static DocumentDispatchPlan PrepareMail(MailSettings settings, PracticeEntry practice, PracticeTask task, ReplyDraft draft)
        {
            MailHistoryEntry source = draft.Source ?? throw new InvalidOperationException("Die ursprüngliche E-Mail fehlt.");
            string body = draft.Body.Trim();
            if (body.Length == 0)
                throw new InvalidOperationException("Bitte ergänze den Nachrichtentext.");
            if (draft.Options.HasFlag(ReplyOptions.Question) && string.IsNullOrWhiteSpace(draft.Question))
            {
                throw new InvalidOperationException("Bitte ergänze den Text deiner Rückfrage.");
            }
            if (draft.Options.HasFlag(ReplyOptions.Appointments) &&
                (draft.Appointments.Count == 0 || body.Contains(DatePlaceholder, StringComparison.Ordinal)))
            {
                throw new InvalidOperationException("Füge mit + mindestens einen Terminvorschlag hinzu.");
            }
            List<PracticeTask> followUps = [];
            if (draft.Options.HasFlag(ReplyOptions.Documents))
                followUps.Add(CreateDocumentsTask(task, source));
            if (draft.CallbackRequested)
                followUps.Add(CreateCallbackTask(task, source));
            return DocumentDispatchMail.PrepareTaskReply(settings, practice, source,
                string.Join(" + ", MailActions(draft.Options)), body, followUps.ToArray());
        }

        private void LoadDraftAfterSend(PracticeTask task, ReplyDraft draft)
        {
            try
            {
                ReloadDispatch(task, draft);
                if (draft.PendingPlan != null) ShowEditor();
                RefreshActions();
            }
            catch (Exception error)
            {
                _draft = null;
                RefreshActions();
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ReloadDispatch(PracticeTask task, ReplyDraft draft)
        {
            draft.Snapshot = _tasks.LoadDocumentDispatch(task.Id);
            draft.PendingPlan = draft.Snapshot.Length == 0 ? null :
                JsonSerializer.Deserialize<DocumentDispatchPlan>(draft.Snapshot)
                ?? throw new InvalidOperationException("Der gespeicherte Versand konnte nicht gelesen werden.");
            if (draft.PendingPlan is { } plan)
            {
                string[] actions = plan.ReplyMailType.Split(" + ", StringSplitOptions.RemoveEmptyEntries);
                draft.Options = ReplyOptions.None;
                if (actions.Contains(QuestionAction)) draft.Options |= ReplyOptions.Question;
                if (actions.Contains(AppointmentAction)) draft.Options |= ReplyOptions.Appointments;
                if (actions.Contains(DeclineAction)) draft.Options |= ReplyOptions.Decline;
                if (plan.ReplyFollowUps.Any(task => task.Type == PracticeTaskTypes.SendDocuments))
                    draft.Options |= ReplyOptions.Documents;
                draft.CallbackRequested = plan.ReplyFollowUps.Any(task => task.Type == PracticeTaskTypes.PhoneCallback);
            }
        }

        private static PracticeTask CreateDocumentsTask(PracticeTask original, MailHistoryEntry? source) => new()
        {
            Id = $"{source?.Id ?? original.Id}-{PracticeTaskTypes.SendDocuments}",
            PracticeId = original.PracticeId,
            Type = PracticeTaskTypes.SendDocuments,
            Title = "Unterlagen senden",
            Description = "Die Praxis hat Unterlagen angefordert.",
            Channel = "Mail",
            DueAt = DateTime.Today,
            PriorityBase = 68,
            DisplayLane = 2,
            ColorKey = "Documents",
            Source = "Antworten und Rückfragen",
            Notes = source == null || string.IsNullOrWhiteSpace(source.Subject) ? original.Notes : $"Mail: {source.Subject}"
        };

        private static PracticeTask CreateCallbackTask(PracticeTask original, MailHistoryEntry? source) => new()
        {
            Id = $"{source?.Id ?? original.Id}-{PracticeTaskTypes.PhoneCallback}",
            PracticeId = original.PracticeId,
            Type = PracticeTaskTypes.PhoneCallback,
            Title = CallbackAction,
            Description = "Die Praxis telefonisch zurückrufen.",
            Channel = "Telefon",
            DueAt = DateTime.Today,
            PriorityBase = 75,
            DisplayLane = 4,
            ColorKey = "PhoneCallback",
            Source = "Antworten und Rückfragen",
            Notes = source == null || string.IsNullOrWhiteSpace(source.Subject) ? original.Notes : $"Mail: {source.Subject}"
        };

        private sealed class ReplyDraft(MailHistoryEntry? source)
        {
            internal MailHistoryEntry? Source { get; } = source;
            internal ReplyOptions Options { get; set; }
            internal bool CallbackRequested { get; set; }
            internal string Body { get; set; } = "";
            internal string Question { get; set; } = "";
            internal List<string> Appointments { get; } = [];
            internal string Snapshot { get; set; } = "";
            internal DocumentDispatchPlan? PendingPlan { get; set; }
        }
    }
}
