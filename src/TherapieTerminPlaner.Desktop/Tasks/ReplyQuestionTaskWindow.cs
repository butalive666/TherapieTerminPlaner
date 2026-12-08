using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace TherapieTerminPlaner
{
    internal sealed class ReplyQuestionTaskWindow : GuidedTaskWindowBase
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
        private const string Paragraph = "\n\n";

        [Flags]
        private enum ReplyOptions { None = 0, Question = 1, Appointments = 2, Documents = 4, Decline = 8 }

        private readonly AppSettingsStore _settings = new();
        private readonly PracticeTaskStore _tasks = new();
        private readonly MailHistoryStore _history = new();
        private readonly Dictionary<string, ReplyDraft> _drafts = new(StringComparer.OrdinalIgnoreCase);
        private readonly CalendarDatePicker _date = new()
        {
            SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd.MM.yy",
            DisplayDateStart = DateTime.Today, HorizontalAlignment = HorizontalAlignment.Stretch
        };
        private readonly ComboBox _period = new()
        {
            ItemsSource = new[] { "Vormittags", "Nachmittags" }, SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        private readonly Button _addDate = Ui.Tile("+");
        private readonly Button _question;
        private readonly Button _appointment;
        private readonly Button _documents;
        private readonly Button _decline;
        private readonly Button _callback;
        private readonly Button _reset;
        private readonly Button _send;
        private ReplyDraft? _draft;
        private bool _busy;

        public ReplyQuestionTaskWindow(string? initialTaskId = null)
            : base("Antworten und Rückfragen", Ui.Rgb(238, 204, 92),
                [PracticeTaskTypes.ReviewReply, PracticeTaskTypes.AnswerQuestion],
                [QuestionAction, AppointmentAction, DocumentsAction, "", DeclineAction, CallbackAction, "", ResetAction,
                    "", "", "", SendAction],
                showContactHistory: true, initialTaskId: initialTaskId, taskCardHeightPercent: 33, actionRowHeight: 39)
        {
            (_question, _appointment, _documents, _decline, _callback, _reset, _send) =
                (ActionButtons[0], ActionButtons[1], ActionButtons[2], ActionButtons[3],
                    ActionButtons[4], ActionButtons[5], ActionButtons[6]);

            AutomationProperties.SetName(_date, "Datum für den Terminvorschlag");
            AutomationProperties.SetName(_period, "Tageszeit");
            AutomationProperties.SetName(_addDate, "Terminvorschlag hinzufügen");
            AddAppointmentProposalInputs(_date, _period, _addDate);
            AutomationProperties.SetName(ActionEditor, "Antwortmail");

            _question.Click += async (_, _) => await ToggleReplyAsync(ReplyOptions.Question);
            _appointment.Click += async (_, _) => await ToggleReplyAsync(ReplyOptions.Appointments);
            _documents.Click += async (_, _) => await ToggleReplyAsync(ReplyOptions.Documents);
            _decline.Click += async (_, _) => await ToggleReplyAsync(ReplyOptions.Decline);
            _callback.Click += (_, _) =>
            {
                if (_draft is not { PendingPlan: null } draft) return;
                draft.CallbackRequested = !draft.CallbackRequested;
                RefreshActions();
            };
            _reset.Click += async (_, _) => await ResetDraftAsync();
            _addDate.Click += (_, _) => AddAppointment();
            _send.Click += async (_, _) => await SendAsync();
            CurrentTaskChanging += (_, _) => SaveEditor();
            CurrentTaskChanged += (_, _) => LoadDraft();
            Closing += (_, e) => e.Cancel |= _busy;
            LoadDraft();
        }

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
                _date.SelectedDate = DateTime.Today;
                _period.SelectedIndex = 0;
                ShowEditor();
            }
            catch (Exception error)
            {
                _draft = null;
                ActionEditor.Text = $"Der Entwurf konnte nicht geöffnet werden.\n{error.Message}";
            }
            RefreshActions();
        }

        private void SaveEditor()
        {
            if (_draft is { PendingPlan: null, Options: not ReplyOptions.None } draft)
            {
                draft.Body = ActionEditor.Text ?? "";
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
                notes = (notes + "\n\nDie ursprüngliche E-Mail wurde im Kontaktverlauf nicht gefunden.").TrimStart();
            }
            ActionEditor.Text = _draft?.PendingPlan?.Parts[0].Body ??
                (_draft is { Options: not ReplyOptions.None } draft ? draft.Body : notes);
            ActionEditor.CaretIndex = 0;

        }

        private async Task ToggleReplyAsync(ReplyOptions option)
        {
            if (_busy) return;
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
                    ActionEditor.CaretIndex = question.Start;
                    ActionEditor.Focus();
                }
            }
            catch (Exception error)
            {
                await Dialogs.ShowAsync(this, error.Message, Title ?? "Antworten und Rückfragen", DialogIcon.Warning);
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
            paragraphs.Add($"{SignOff}\n{signature}".TrimEnd());
            return string.Join(Paragraph, paragraphs) +
                $"\n\n{QuoteHeader}\nVon: {source.From}\nDatum: {source.SentOrReceivedAt}\n" +
                $"Betreff: {source.Subject}\n\n{source.BodyText.ReplaceLineEndings("\n").TrimEnd()}";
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
            draft.Appointments.Count == 0 ? DatePlaceholder : string.Join("\n", draft.Appointments);

        private void AddAppointment()
        {
            if (_draft is not { PendingPlan: null } draft || !draft.Options.HasFlag(ReplyOptions.Appointments) ||
                _date.SelectedDate is not { } date || date.Date < DateTime.Today) return;
            string line = $"- {date:dddd, dd.MM.yyyy} {(_period.SelectedItem as string)?.ToLowerInvariant()}";
            if (draft.Appointments.Contains(line, StringComparer.Ordinal)) return;

            string existing = FormatAppointments(draft);
            draft.Appointments.Add(line);
            string updated = FormatAppointments(draft);
            string text = ActionEditor.Text ?? "";
            int position = text.IndexOf(existing, StringComparison.Ordinal);
            if (position >= 0)
            {
                ActionEditor.Text = text.Remove(position, existing.Length).Insert(position, updated);
            }
            else
            {
                position = text.IndexOf("\n\n" + SignOff, StringComparison.Ordinal);
                if (position < 0) position = text.IndexOf(QuoteHeader, StringComparison.Ordinal);
                if (position < 0) position = text.Length;
                ActionEditor.Text = text.Insert(position, "\n\n" + line + "\n");
            }
            ActionEditor.CaretIndex = position;

        }

        private void RefreshActions()
        {
            bool canWork = !_busy && CurrentTask is { } task && CanWorkOnTask(task) && _draft != null;
            bool editable = canWork && _draft?.PendingPlan == null;
            ReplyOptions options = _draft?.Options ?? ReplyOptions.None;
            bool callback = _draft?.CallbackRequested == true;
            bool hasSelection = options != ReplyOptions.None || callback;
            bool hasDraft = hasSelection || _draft is { Question.Length: > 0 } || _draft is { Appointments.Count: > 0 };
            _decline.IsEnabled = editable && _draft?.Source != null;
            _question.IsEnabled = _appointment.IsEnabled = _documents.IsEnabled = _decline.IsEnabled && options != ReplyOptions.Decline;
            _callback.IsEnabled = editable;
            _date.IsVisible = _period.IsVisible = _addDate.IsVisible = editable && options.HasFlag(ReplyOptions.Appointments);
            _send.IsEnabled = canWork && (_draft?.PendingPlan != null || hasSelection);
            SetSendCaption(callback && options == ReplyOptions.None && _draft?.PendingPlan == null ? "Rückruf anlegen" : SendAction);
            _reset.IsEnabled = canWork && (_draft?.PendingPlan?.CanReset ?? hasDraft);
            ActionEditor.IsReadOnly = !editable || options == ReplyOptions.None;
            SelectActions([.. MailActions(options), .. (callback ? new[] { CallbackAction } : [])]);
        }

        private static IEnumerable<string> MailActions(ReplyOptions options)
        {
            if (options.HasFlag(ReplyOptions.Question)) yield return QuestionAction;
            if (options.HasFlag(ReplyOptions.Appointments)) yield return AppointmentAction;
            if (options.HasFlag(ReplyOptions.Documents)) yield return DocumentsAction;
            if (options.HasFlag(ReplyOptions.Decline)) yield return DeclineAction;
        }

        private async Task ResetDraftAsync()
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
                await Dialogs.ShowAsync(this, error.Message, Title ?? "Antworten und Rückfragen", DialogIcon.Warning);
                await LoadDraftAfterSendAsync(task, draft);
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
                    ContentPanel.IsEnabled = BottomActionPanel.IsEnabled = false;
                    SetSendCaption("Sende …");
                    var sender = new DocumentDispatchSender(_tasks, _history);
                    bool sent = await sender.SendAsync(task, practice, settings, plan, draft.Snapshot, ConfirmDeliveryAsync,
                        (_, progress) => Dispatcher.UIThread.Post(() =>
                        {
                            if (_busy && progress.Phase == MailSendPhase.Waiting)
                                SetSendCaption($"Weiter in {progress.SecondsUntilNext} s");
                        }));
                    if (!sent) return;
                }
                _drafts.Remove(task.Id);
                _draft = null;
                LoadData();
            }
            catch (Exception error)
            {
                await Dialogs.ShowAsync(this, error.Message, Title ?? "Antworten und Rückfragen", DialogIcon.Warning);
            }
            finally
            {
                _busy = false;
                ContentPanel.IsEnabled = BottomActionPanel.IsEnabled = true;
                if (CurrentTask?.Id == task.Id)
                {
                    await LoadDraftAfterSendAsync(task, draft);
                }
            }
        }

        private void SetSendCaption(string text)
        {
            if (_send.Content is TextBlock label) label.Text = text;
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

        private async Task LoadDraftAfterSendAsync(PracticeTask task, ReplyDraft draft)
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
                await Dialogs.ShowAsync(this, error.Message, Title ?? "Antworten und Rückfragen", DialogIcon.Warning);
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
