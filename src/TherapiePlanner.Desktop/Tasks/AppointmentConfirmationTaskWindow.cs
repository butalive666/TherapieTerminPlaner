using System.Net.Mail;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MimeKit;

namespace TherapiePlanner
{
    internal sealed class AppointmentConfirmationTaskWindow : TaskWorkWindowBase
    {
        private static readonly Color AppointmentColor = Color.FromRgb(83, 176, 112);
        private static IBrush FlashBrush => Ui.TintBrush(Color.FromRgb(255, 231, 141), 60);
        private static IBrush QuestionFlashBrush => Ui.TintBrush(Color.FromRgb(255, 247, 197), 40);
        private const string DateCheckedAction = "Datum geprüft";
        private const string CalendarExportAction = "Kalenderexport";
        private const string AddDocumentsAction = "Unterlagen zusammenstellen";
        private const string NoDocumentsAction = "Keine Unterlagen vorhanden";
        private const string SendAction = "Senden";
        private const string RescheduleAction = "Termin verschieben";
        private const string QuestionAction = "Manuelle Rückfrage ohne Bestätigung";
        private const string DeclineAction = "Absagen";
        private const string ResetAction = "Zurücksetzen";
        private const string PhoneConfirmAction = "Bestätigen";
        private const string PhoneDeclineAction = "Absage";
        private const string PhoneQuestionAction = "Rückfrage";
        private const string PhoneContinueAction = "Zum Leitfaden";
        private const string RescheduleText = "Den vorgeschlagenen Termin kann ich leider nicht wahrnehmen. Wäre ein Ausweichtermin möglich?";
        private const string AlternativeDatesHeading = "Folgende Ausweichtermine kann ich Ihnen anbieten:";
        private const string QuestionPlaceholder = "[Bitte Rückfrage eingeben]";
        private const string ConfirmationMailType = "Terminbestätigung";
        private const string RescheduleMailType = "Terminverschiebung";
        private const string QuestionMailType = "Rückfrage zum Termin";
        private const string DeclineMailType = "Terminabsage";
        private const int DefaultAppointmentDurationMinutes = 60;
        private const double MinimumNextStepsHeight = 292;

        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly MailHistoryStore _mailHistoryStore = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly MailService _mailService = new();
        private readonly PracticeContactHistoryView _contactHistory = new();
        private readonly Random _random = new();
        private readonly List<TaskPracticeRow> _rows = new();
        private readonly List<Button> _actionButtons = new();
        private readonly List<string> _attachments = new();
        private readonly List<string> _phoneAlternatives = new();
        private readonly Dictionary<string, MailHistoryEntry> _unsavedConfirmations = new(StringComparer.OrdinalIgnoreCase);
        private readonly DispatcherTimer _tileFlashTimer = new() { Interval = TimeSpan.FromMilliseconds(650) };
        private readonly DispatcherTimer _questionFlashTimer = new() { Interval = TimeSpan.FromMilliseconds(650) };

        private readonly TextBlock lblPosition = Ui.Text("", size: 20, bold: true, wrap: false);
        private readonly Button btnPrevious = Ui.Tile("Zurück");
        private readonly Button btnRandom = Ui.Tile("Zufall");
        private readonly Button btnNext = Ui.Tile("Weiter");
        private readonly TextBlock lblPracticeName = Ui.Text("", size: 20, bold: true, wrap: false, ellipsis: true);
        private readonly SelectableTextBlock lblPracticeDetails = new() { TextWrapping = TextWrapping.Wrap };
        private readonly RadioButton rbConfirmByMail = new() { Content = "per Mail bestätigen", IsChecked = true, GroupName = "confirmVia" };
        private readonly RadioButton rbConfirmByPhone = new() { Content = "telefonisch bestätigen", GroupName = "confirmVia" };
        private readonly TextBlock lblTopTitle = Ui.Text("", bold: true, wrap: false);
        private readonly TextBox txtTopEditor = Ui.MultiLineBox();
        private const string OriginalMailHeading = "--- Ursprüngliche Nachricht ---";
        private readonly Grid replyLayout = Ui.Grid("28,Auto,*,Auto");
        private readonly TextBox txtReplySubject = new();
        private readonly Grid subjectRow = Ui.Grid("Auto", "Auto,*");
        private readonly ScrollViewer attachmentPanel = new() { MaxHeight = 90 };
        private readonly StackPanel attachmentList = new() { Spacing = 2 };
        private readonly Grid appointmentDatePanel = Ui.Grid("*", "Auto,*");
        private DateTimeInput dtpAppointment = new(DateTime.Now);
        private readonly TextBlock lblOfferedAppointment = Ui.Text("", size: 15, bold: true, wrap: false);
        private readonly Grid nextStepsLayout = Ui.Grid("44,*");
        private readonly Grid actionTilePanel = Ui.Grid("32*,38*,30*", "*,*,*,*");
        private Control contactHistoryCard = null!;
        private readonly Grid alternativeDatePanel = Ui.Grid("Auto", "47*,53*,36");
        private readonly DateTimeInput dtpAlternativeDate = new(DateTime.Today, includeTime: false);
        private readonly ComboBox cmbAlternativePeriod = new() { ItemsSource = new[] { "Vormittags", "Nachmittags" }, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 6, 0) };
        private readonly TextBox _phoneAlternativePreview = Ui.MultiLineBox(readOnly: true);

        private int _currentIndex;
        private string _prefilledPhoneNotes = "";
        private bool _dateCheckAcknowledged;
        private bool _documentsRequired;
        private bool _noDocuments;
        private bool _changingTask;
        private bool _calendarExportRequested;
        private bool _sending;
        private bool _phoneRescheduleSelected;
        private string _documentParagraph = "";
        private string _draftAppointmentDate = "";
        private string _emptyQuestionDraft = "";
        private ReplyMode _replyMode;
        private IReadOnlyList<MailHistoryEntry> _inboundHistory = Array.Empty<MailHistoryEntry>();
        private MailHistoryEntry? _incomingMail;
        private MailHistoryEntry? _sentConfirmation;

        public AppointmentConfirmationTaskWindow(string? initialTaskId = null) : base("Termin bestätigen", initialTaskId)
        {
            ConfigureWideTaskWindow(860, 760);
            InitializeUi();
            LoadData();

            _tileFlashTimer.Tick += (_, _) =>
            {
                _tileFlashTimer.Stop();
                RefreshActionTiles();
            };
            _questionFlashTimer.Tick += (_, _) => ClearQuestionFlash();
            KeyDown += OnKeyDown;
            Opened += (_, _) => _contactHistory.FocusLatest();
            Closing += (_, e) => { if (_sending) e.Cancel = true; };
            Closed += (_, _) =>
            {
                _tileFlashTimer.Stop();
                _questionFlashTimer.Stop();
            };
        }

        // ------------------------------------------------------------ Aufbau

        private void InitializeUi()
        {
            Grid root = Ui.Grid("64,*");
            btnPrevious.Click += (_, _) => MoveTo(_currentIndex - 1);
            btnRandom.Click += (_, _) => MoveToRandomTask();
            btnNext.Click += (_, _) => MoveTo(_currentIndex + 1);
            root.Add(Ui.TaskNavigationCard(btnPrevious, lblPosition, btnRandom, btnNext, wide: true,
                AppointmentColor, Color.FromRgb(240, 250, 244)));

            Grid body = Ui.Grid("45*,55*", "24*,41*,35*");
            body.RowDefinitions[1].MinHeight = MinimumNextStepsHeight;

            Grid left = Ui.Grid("*,150");
            left.Margin = new Thickness(0, 0, TaskSectionGap, 0);
            left.Add(BuildContactCard());
            left.Add(BuildConfirmMethodCard(), 1);
            body.Add(left, 0, 0, rowSpan: 2);
            body.Add(BuildTopRightCard(), 0, 1);
            body.Add(BuildBottomRightCard(), 1, 1);
            contactHistoryCard = CreateTaskCard("Kontaktverlauf", AppointmentColor, _contactHistory, emphasized: true);
            contactHistoryCard.Margin = new Thickness(TaskSectionGap, 0, 0, 0);
            body.Add(contactHistoryCard, 0, 2, rowSpan: 2);

            root.Add(body, 1);
            ContentPanel.Children.Add(root);
        }

        private Control BuildContactCard()
        {
            Grid content = Ui.Grid("64,116,*");
            content.Add(lblPracticeName);
            content.Add(new ScrollViewer { Content = lblPracticeDetails }, 1);
            content.Add(CreatePracticeTaskLinks(AppointmentColor), 2);
            return CreateTaskCard("Kontakt", AppointmentColor, content, emphasized: true);
        }

        private Control BuildConfirmMethodCard()
        {
            StackPanel content = new() { Spacing = 10 };
            rbConfirmByMail.IsCheckedChanged += (_, _) => { if (rbConfirmByMail.IsChecked == true) UpdateMode(); };
            rbConfirmByPhone.IsCheckedChanged += (_, _) => { if (rbConfirmByPhone.IsChecked == true) UpdateMode(); };
            content.Children.Add(rbConfirmByMail);
            content.Children.Add(rbConfirmByPhone);
            Control card = CreateTaskCard("Bestätigung über", AppointmentColor, content, emphasized: true);
            card.Margin = new Thickness(0, TaskSectionGap, 0, 0);
            return card;
        }

        private Control BuildTopRightCard()
        {
            txtTopEditor.AcceptsTab = true;
            txtTopEditor.Margin = new Thickness(0, 0, 0, 6);
            subjectRow.Margin = new Thickness(0, 0, 0, 6);
            subjectRow.Add(Ui.Text("Betreff", wrap: false)).Margin = new Thickness(0, 0, 8, 0);
            subjectRow.Add(txtReplySubject, 0, 1);
            attachmentPanel.Content = attachmentList;
            attachmentPanel.Margin = new Thickness(0, 0, 0, 6);

            replyLayout.Add(lblTopTitle);
            replyLayout.Add(subjectRow, 1);
            replyLayout.Add(txtTopEditor, 2);
            replyLayout.Add(attachmentPanel, 3);

            Control card = CreateTaskCard("Bestätigung vorbereiten", AppointmentColor, replyLayout, emphasized: true);
            card.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            return card;
        }

        private Control BuildBottomRightCard()
        {
            appointmentDatePanel.Background = Ui.TintBrush(Color.FromRgb(232, 248, 238), 24);
            appointmentDatePanel.Margin = new Thickness(0, 0, 0, 8);
            TextBlock title = Ui.Text("Vorgeschlagener Termin", bold: true, wrap: false);
            title.Margin = new Thickness(8, 0, 10, 0);
            appointmentDatePanel.Add(title);
            Panel dateValue = new();
            dateValue.Children.Add(lblOfferedAppointment);
            dateValue.Children.Add(dtpAppointment);
            dtpAppointment.ValueChanged += (_, _) => AppointmentDateChanged();
            appointmentDatePanel.Add(dateValue, 0, 1);

            BuildAlternativeDatePanel();
            nextStepsLayout.Add(appointmentDatePanel);
            nextStepsLayout.Add(actionTilePanel, 1);
            return CreateTaskCard("Nächste Schritte", Color.FromRgb(210, 214, 220), nextStepsLayout);
        }

        private void BuildAlternativeDatePanel()
        {
            alternativeDatePanel.IsVisible = false;
            alternativeDatePanel.VerticalAlignment = VerticalAlignment.Center;
            cmbAlternativePeriod.SelectedIndex = 0;
            Button add = new() { Content = "+", HorizontalAlignment = HorizontalAlignment.Stretch };
            ToolTip.SetTip(add, "Ausweichtermin hinzufügen");
            add.Click += (_, _) => AddAlternativeDate();
            dtpAlternativeDate.Margin = new Thickness(0, 0, 6, 0);
            alternativeDatePanel.Add(dtpAlternativeDate);
            alternativeDatePanel.Add(cmbAlternativePeriod, 0, 1);
            alternativeDatePanel.Add(add, 0, 2);
        }

        // ------------------------------------------------------------ Daten

        private void LoadData()
        {
            Dictionary<string, PracticeEntry> practicesById = _practiceDataStore.LoadPractices()
                .ToDictionary(practice => practice.Id, StringComparer.OrdinalIgnoreCase);

            _rows.Clear();
            _rows.AddRange(LoadTasksForWorkList(_taskStore, task => task.IsActionableOn(DateTime.Today))
                .Where(IsAppointmentTask)
                .Select(task =>
                {
                    practicesById.TryGetValue(task.PracticeId, out PracticeEntry? practice);
                    return new TaskPracticeRow(task, practice);
                })
                .OrderByDescending(row => row.Task.PriorityComputed)
                .ThenBy(row => row.Task.DueAt ?? DateTime.MaxValue)
                .ThenBy(row => row.Practice?.Name ?? row.Task.PracticeName));

            _currentIndex = 0;
            ShowCurrentTask();
        }

        private void ShowCurrentTask()
        {
            _dateCheckAcknowledged = false;
            _noDocuments = false;
            _documentsRequired = false;
            _calendarExportRequested = false;
            _replyMode = ReplyMode.Confirm;
            _phoneRescheduleSelected = false;
            _phoneAlternatives.Clear();
            _inboundHistory = Array.Empty<MailHistoryEntry>();
            _emptyQuestionDraft = "";
            ClearQuestionFlash();
            _documentParagraph = "";
            _attachments.Clear();
            _incomingMail = null;
            _sentConfirmation = null;

            bool hasRows = _rows.Count > 0;
            btnPrevious.IsEnabled = hasRows && _currentIndex > 0;
            btnNext.IsEnabled = hasRows && _currentIndex < _rows.Count - 1;
            btnRandom.IsEnabled = hasRows && _rows.Count > 1;

            if (!hasRows)
            {
                lblPosition.Text = "0 von 0";
                lblPracticeName.Text = "Keine fällige Terminaufgabe";
                lblPracticeDetails.Text = "Aktuell ist keine Terminbestätigung fällig.";
                txtTopEditor.Text = "";
                txtReplySubject.Text = "";
                ShowReplyFields(false);
                appointmentDatePanel.IsVisible = false;
                nextStepsLayout.RowDefinitions[0].Height = new GridLength(0);
                ClearActionTiles();
                ShowPracticeTasks(null);
                _contactHistory.SetPractice(null);
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];
            PracticeEntry? practice = row.Practice;
            lblPosition.Text = $"{_currentIndex + 1} von {_rows.Count}";
            lblPracticeName.Text = GetPracticeName(row);
            lblPracticeDetails.Text =
                $"{practice?.Typ ?? ""}\r\n{practice?.Strasse ?? ""}\r\n{FormatLocation(practice)}\r\n" +
                $"Telefon: {Ui.FormatEmpty(practice?.Telefon)}\r\nE-Mail: {Ui.FormatEmpty(practice?.Email)}\r\n" +
                $"Quelle: {Ui.FormatEmpty(practice?.Quelle ?? row.Task.Source)}";

            LoadReplyMail(row);
            _changingTask = true;
            DateTime offeredAppointment = GetInitialAppointmentDate(row);
            lblOfferedAppointment.Text = offeredAppointment.ToString("dd.MM.yyyy HH:mm");
            dtpAppointment.Value = _sentConfirmation?.ConfirmedAppointmentAt ?? offeredAppointment;
            ResetAlternativeDatePicker();
            if (_sentConfirmation == null && string.Equals(row.Task.Channel, "Telefon", StringComparison.OrdinalIgnoreCase))
                rbConfirmByPhone.IsChecked = true;
            else
                rbConfirmByMail.IsChecked = true;
            _changingTask = false;
            UpdateMode();
            ShowPracticeTasks(row.Task, practice);
            _contactHistory.SetPractice(practice);
        }

        private bool PhoneMode => rbConfirmByPhone.IsChecked == true;

        private void UpdateWorkControls(PracticeTask task)
        {
            bool canWork = CanWorkOnTask(task);
            bool canEditConfirmation = canWork && _sentConfirmation == null;
            appointmentDatePanel.IsVisible = true;
            nextStepsLayout.RowDefinitions[0].Height = new GridLength(44);
            bool showOfferedOnly = !PhoneMode && _replyMode != ReplyMode.Confirm;
            lblOfferedAppointment.IsVisible = showOfferedOnly;
            dtpAppointment.IsVisible = !showOfferedOnly;
            dtpAppointment.IsEnabled = canEditConfirmation;
            actionTilePanel.IsEnabled = canWork;
            alternativeDatePanel.IsEnabled = canEditConfirmation;
            rbConfirmByMail.IsEnabled = canEditConfirmation;
            rbConfirmByPhone.IsEnabled = canEditConfirmation;
            txtTopEditor.IsReadOnly = !canEditConfirmation;
            txtReplySubject.IsReadOnly = !canEditConfirmation;
            attachmentPanel.IsEnabled = canEditConfirmation;
            RefreshActionTiles();
        }

        private void UpdateMode()
        {
            if (_changingTask || _rows.Count == 0) return;

            TaskPracticeRow row = _rows[_currentIndex];
            if (PhoneMode)
            {
                ShowReplyFields(false);
                lblTopTitle.Text = "Gesprächsnotiz";
                _prefilledPhoneNotes = BuildPhoneConfirmationNotes(row).ReplaceLineEndings("\r\n");
                txtTopEditor.Text = _prefilledPhoneNotes;
                BuildActionTiles(new[] { PhoneConfirmAction, PhoneDeclineAction, RescheduleAction, PhoneQuestionAction });
                UpdateWorkControls(row.Task);
                return;
            }

            lblTopTitle.Text = "Mailantwort";
            LoadMailReplyDraft(row);
            ShowReplyFields(true);
            BuildActionTiles(new[]
            {
                DateCheckedAction, CalendarExportAction, AddDocumentsAction, NoDocumentsAction,
                RescheduleAction, QuestionAction, DeclineAction, ResetAction
            }, mailMode: true);
            UpdateWorkControls(row.Task);
        }

        private void LoadReplyMail(TaskPracticeRow row)
        {
            if (row.Practice == null) return;

            string taskSuffix = "-" + PracticeTaskTypes.ConfirmAppointment;
            string? historyId = row.Task.Id.EndsWith(taskSuffix, StringComparison.OrdinalIgnoreCase)
                ? row.Task.Id[..^taskSuffix.Length] : null;
            List<MailHistoryEntry> history = _mailHistoryStore.LoadForPractice(row.Practice, includeLegacy: true);
            _inboundHistory = history.Where(entry => string.Equals(entry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase)).ToList();
            string receiptId = GetConfirmationReceiptId(row.Task);
            _unsavedConfirmations.TryGetValue(receiptId, out _sentConfirmation);
            _sentConfirmation ??= history.FirstOrDefault(entry => entry.Id == receiptId &&
                entry.Direction == "Ausgehend" && !entry.IsQueuedForSend);
            _replyMode = _sentConfirmation?.MailType switch
            {
                RescheduleMailType => ReplyMode.Reschedule,
                QuestionMailType => ReplyMode.Question,
                DeclineMailType => ReplyMode.Decline,
                _ => ReplyMode.Confirm
            };
            _calendarExportRequested = _sentConfirmation?.AppointmentCalendarExportPending == true;
            _incomingMail = _inboundHistory.FirstOrDefault(entry =>
                historyId == null || string.Equals(entry.Id, historyId, StringComparison.OrdinalIgnoreCase));

            if (historyId == null) return;

            List<PracticeTask> documentTasks = GetOpenPracticeTasks(row.Task.PracticeId)
                .Where(task => task.Type == PracticeTaskTypes.SendDocuments).ToList();
            PracticeTask? matchingTask = documentTasks.FirstOrDefault(task => string.Equals(task.Id,
                $"{historyId}-{PracticeTaskTypes.SendDocuments}", StringComparison.OrdinalIgnoreCase));
            if (matchingTask != null)
            {
                _documentsRequired = !matchingTask.Title.Contains("(optional)", StringComparison.OrdinalIgnoreCase);
            }
            else if (_incomingMail != null && documentTasks.Count > 0)
            {
                MailInboxMessage original = new()
                {
                    Subject = _incomingMail.Subject,
                    BodyText = _incomingMail.BodyText,
                    DateText = _incomingMail.SentOrReceivedAt,
                    SortTimestamp = _incomingMail.SortTimestamp
                };
                _documentsRequired = new RuleBasedMailAnalyzer().Analyze(original, row.Practice).Actions
                    .Any(action => action.Kind == MailActionKind.SendDocuments);
            }
        }

        private void LoadMailReplyDraft(TaskPracticeRow row)
        {
            MailTemplateSettings defaults = new();
            AppSettings settings = _settingsStore.Load();
            MailTemplateSettings templates = settings.Templates ?? defaults;
            string subjectTemplate = string.IsNullOrWhiteSpace(templates.AppointmentConfirmationSubject)
                ? defaults.AppointmentConfirmationSubject : templates.AppointmentConfirmationSubject;
            string bodyTemplate = string.IsNullOrWhiteSpace(templates.AppointmentConfirmationBody)
                ? defaults.AppointmentConfirmationBody : templates.AppointmentConfirmationBody;
            _draftAppointmentDate = dtpAppointment.Value.ToString("dd.MM.yyyy HH:mm");
            _documentParagraph = "";
            txtReplySubject.Text = ReplacePlaceholders(subjectTemplate, row, settings.Mail.DisplayName);
            txtTopEditor.Text = ReplacePlaceholders(bodyTemplate, row, settings.Mail.DisplayName).ReplaceLineEndings("\r\n");
            if (_sentConfirmation != null)
            {
                txtReplySubject.Text = _sentConfirmation.Subject;
                txtTopEditor.Text = _sentConfirmation.BodyText.ReplaceLineEndings("\r\n");
                _attachments.AddRange(_sentConfirmation.AttachmentPaths);
                RefreshAttachmentList();
                return;
            }

            if (_replyMode != ReplyMode.Confirm)
            {
                (string subject, string paragraph) = _replyMode switch
                {
                    ReplyMode.Reschedule => ("Bitte um einen Ausweichtermin", RescheduleText),
                    ReplyMode.Question => ("Rückfrage zu Ihrem Terminangebot",
                        "Zu Ihrem Terminangebot hätte ich noch eine Rückfrage.\r\n\r\n" + QuestionPlaceholder),
                    ReplyMode.Decline => ("Absage des vorgeschlagenen Termins",
                        "Leider muss ich den vorgeschlagenen Termin absagen. Vielen Dank für Ihr Verständnis."),
                    _ => throw new InvalidOperationException("Unbekannte Antwortvariante.")
                };
                txtReplySubject.Text = subject;
                txtTopEditor.Text = MailTemplateService.ReplaceOwnName(
                    "Sehr geehrte Damen und Herren,\r\n\r\n" +
                    "vielen Dank für Ihre Nachricht und das Terminangebot.\r\n\r\n" + paragraph +
                    "\r\n\r\nMit freundlichen Grüßen\r\n" + MailTemplateService.OwnNamePlaceholder, settings.Mail.DisplayName);
                _emptyQuestionDraft = _replyMode == ReplyMode.Question
                    ? (txtTopEditor.Text ?? "").Replace(QuestionPlaceholder, "", StringComparison.Ordinal) : "";
            }

            if (_incomingMail is { } original)
            {
                txtTopEditor.Text = (txtTopEditor.Text ?? "").TrimEnd() + $"\r\n\r\n{OriginalMailHeading}\r\n" +
                    $"Von: {original.From}\r\nDatum: {original.SentOrReceivedAt}\r\nBetreff: {original.Subject}\r\n\r\n" +
                    original.BodyText.ReplaceLineEndings("\r\n");
            }
            txtTopEditor.CaretIndex = 0;
            UpdateDocumentsInDraft();
        }

        private (string Answer, string Quote) GetReplyParts()
        {
            string body = (txtTopEditor.Text ?? "").ReplaceLineEndings("\r\n");
            if (body.StartsWith(OriginalMailHeading, StringComparison.Ordinal)) return ("", body);
            int quoteStart = body.IndexOf("\r\n" + OriginalMailHeading, StringComparison.Ordinal);
            return quoteStart < 0 ? (body, "") : (body[..quoteStart], body[quoteStart..]);
        }

        private void UpdateReplyText(string answer, string quote) =>
            txtTopEditor.Text = quote.Length == 0 ? answer : answer.TrimEnd() + "\r\n\r\n" + quote.TrimStart('\r', '\n');

        // ------------------------------------------------------------ Mailantwort

        private void ChooseReplyMode(ReplyMode mode)
        {
            if (_replyMode != mode)
            {
                ClearQuestionFlash();
                _replyMode = mode;
                _dateCheckAcknowledged = false;
                _calendarExportRequested = false;
                ResetAlternativeDatePicker();
                TaskPracticeRow row = _rows[_currentIndex];
                LoadMailReplyDraft(row);
                UpdateWorkControls(row.Task);
            }

            if (mode == ReplyMode.Question) FocusQuestion();
        }

        private void ResetMailReply()
        {
            TaskPracticeRow row = _rows[_currentIndex];
            _replyMode = ReplyMode.Confirm;
            _dateCheckAcknowledged = false;
            _calendarExportRequested = false;
            _noDocuments = false;
            _attachments.Clear();
            _emptyQuestionDraft = "";
            ClearQuestionFlash();
            _changingTask = true;
            dtpAppointment.Value = GetInitialAppointmentDate(row);
            _changingTask = false;
            ResetAlternativeDatePicker();
            LoadMailReplyDraft(row);
            UpdateWorkControls(row.Task);
        }

        private void ResetAlternativeDatePicker()
        {
            dtpAlternativeDate.Value = dtpAppointment.Value.Date;
            cmbAlternativePeriod.SelectedIndex = 0;
        }

        private void AddAlternativeDate()
        {
            string period = cmbAlternativePeriod.SelectedIndex == 1 ? "nachmittags" : "vormittags";
            string date = $"{dtpAlternativeDate.Value:dd.MM.yyyy} {period}";
            if (PhoneMode)
            {
                if (!_phoneAlternatives.Contains(date)) _phoneAlternatives.Add(date);
                RefreshActionTiles();
                return;
            }

            string suggestion = "- " + date;
            (string answer, string quote) = GetReplyParts();
            List<string> lines = answer.TrimEnd().Split("\r\n").ToList();
            if (lines.Contains(suggestion)) return;

            int heading = lines.IndexOf(AlternativeDatesHeading);
            if (heading >= 0)
            {
                int insertAt = heading + 1;
                while (insertAt < lines.Count && lines[insertAt].StartsWith("- ", StringComparison.Ordinal)) insertAt++;
                lines.Insert(insertAt, suggestion);
            }
            else
            {
                int introduction = lines.IndexOf(RescheduleText);
                if (introduction >= 0)
                {
                    lines.InsertRange(introduction + 1, new[] { "", AlternativeDatesHeading, suggestion });
                }
                else
                {
                    int signature = lines.FindIndex(line => line.Equals("Mit freundlichen Grüßen", StringComparison.OrdinalIgnoreCase));
                    lines.InsertRange(signature >= 0 ? signature : lines.Count, new[] { "", AlternativeDatesHeading, suggestion, "" });
                }
            }

            UpdateReplyText(string.Join("\r\n", lines), quote);
        }

        private void FocusQuestion()
        {
            txtTopEditor.Focus();
            string text = txtTopEditor.Text ?? "";
            int start = GetReplyParts().Answer.Contains(QuestionPlaceholder, StringComparison.Ordinal)
                ? text.IndexOf(QuestionPlaceholder, StringComparison.Ordinal) : -1;
            if (start >= 0)
            {
                txtTopEditor.SelectionStart = start;
                txtTopEditor.SelectionEnd = start + QuestionPlaceholder.Length;
                txtTopEditor.CaretIndex = start + QuestionPlaceholder.Length;
            }

            txtTopEditor.Background = QuestionFlashBrush;
            _questionFlashTimer.Stop();
            _questionFlashTimer.Start();
        }

        private void ClearQuestionFlash()
        {
            _questionFlashTimer.Stop();
            txtTopEditor.ClearValue(TextBox.BackgroundProperty);
        }

        private bool QuestionIsMissing()
        {
            string body = GetReplyParts().Answer;
            if (body.Contains(QuestionPlaceholder, StringComparison.Ordinal)) return true;
            if (_documentParagraph.Length > 0) body = body.Replace(_documentParagraph, "", StringComparison.Ordinal);
            return body.Where(character => !char.IsWhiteSpace(character))
                .SequenceEqual(_emptyQuestionDraft.Where(character => !char.IsWhiteSpace(character)));
        }

        private void ShowReplyFields(bool mailMode)
        {
            subjectRow.IsVisible = mailMode;
            SetAttachmentListVisibility(mailMode);
        }

        private void AppointmentDateChanged()
        {
            if (_changingTask || _rows.Count == 0) return;
            _dateCheckAcknowledged = false;
            if (PhoneMode || _replyMode != ReplyMode.Confirm)
            {
                RefreshActionTiles();
                return;
            }

            string newDate = dtpAppointment.Value.ToString("dd.MM.yyyy HH:mm");
            if (_draftAppointmentDate.Length > 0)
            {
                (string answer, string quote) = GetReplyParts();
                UpdateReplyText(answer.Replace(_draftAppointmentDate, newDate, StringComparison.Ordinal), quote);
                txtReplySubject.Text = (txtReplySubject.Text ?? "").Replace(_draftAppointmentDate, newDate, StringComparison.Ordinal);
            }
            _draftAppointmentDate = newDate;
            RefreshActionTiles();
        }

        private async Task ChooseDocumentsAsync()
        {
            DocumentSelectionWindow dialog = DocumentSelectionWindow.ForComposition(AppointmentColor, _attachments, _settingsStore.Load());
            if (await ShowTaskSideDialogAsync(dialog, contactHistoryCard) != DialogResult.Ok) return;

            List<string> selected = dialog.Files.Select(file => file.Path).ToList();
            if (_attachments.SequenceEqual(selected, StringComparer.OrdinalIgnoreCase)) return;
            _attachments.Clear();
            _attachments.AddRange(selected);
            _noDocuments = false;
            UpdateDocumentsInDraft();
        }

        private void ChooseNoDocuments()
        {
            _attachments.Clear();
            _noDocuments = true;
            UpdateDocumentsInDraft();
        }

        private void UpdateDocumentsInDraft()
        {
            (string body, string quote) = GetReplyParts();
            body = body.TrimEnd();
            if (_documentParagraph.Length > 0)
            {
                int previous = body.LastIndexOf(_documentParagraph, StringComparison.Ordinal);
                if (previous >= 0) body = body.Remove(previous, _documentParagraph.Length);
            }

            string paragraph = "";
            if (_attachments.Count > 0)
            {
                paragraph = "Im Anhang sende ich Ihnen folgende Unterlagen mit:\r\n" +
                    string.Join("\r\n", _attachments.Select(path => "- " + Path.GetFileName(path)));
            }
            else if (_noDocuments)
            {
                paragraph = "Bitte entschuldigen Sie, dass mir die angeforderten Unterlagen derzeit noch nicht vorliegen.";
            }

            _documentParagraph = "";
            if (paragraph.Length > 0)
            {
                const string signature = "\r\n\r\nMit freundlichen Grüßen";
                int signatureStart = body.LastIndexOf(signature, StringComparison.OrdinalIgnoreCase);
                _documentParagraph = "\r\n\r\n" + paragraph;
                body = body.Insert(signatureStart >= 0 ? signatureStart : body.Length, _documentParagraph);
            }

            UpdateReplyText(body, quote);
            RefreshAttachmentList();
            RefreshActionTiles();
        }

        private void RefreshAttachmentList()
        {
            attachmentList.Children.Clear();
            foreach (string path in _attachments.ToList())
            {
                string fileName = Path.GetFileName(path);
                Grid row = Ui.Grid("Auto", "*,Auto");
                row.Add(Ui.Text(fileName, wrap: false, ellipsis: true));
                Button remove = new() { Content = "Entfernen", Margin = new Thickness(6, 0, 0, 0) };
                ToolTip.SetTip(remove, $"{fileName} entfernen");
                remove.Click += (_, _) =>
                {
                    _attachments.Remove(path);
                    UpdateDocumentsInDraft();
                };
                row.Add(remove, 0, 1);
                attachmentList.Children.Add(row);
            }
            SetAttachmentListVisibility(!PhoneMode);
        }

        private void SetAttachmentListVisibility(bool mailMode) => attachmentPanel.IsVisible = mailMode && _attachments.Count > 0;

        private static string BuildPhoneConfirmationNotes(TaskPracticeRow row)
        {
            List<string> parts = new();
            if (!string.IsNullOrWhiteSpace(row.Practice?.Notizen)) parts.Add("Gespeicherte Praxisnotizen:\r\n" + row.Practice.Notizen);
            if (!string.IsNullOrWhiteSpace(row.Task.Notes)) parts.Add("Aufgabennotizen:\r\n" + row.Task.Notes);
            return parts.Count == 0 ? "" : string.Join("\r\n\r\n", parts);
        }

        // ------------------------------------------------------------ Kacheln

        private void BuildActionTiles(string[] labels, bool mailMode = false)
        {
            ClearActionTiles();
            actionTilePanel.RowDefinitions = mailMode
                ? new RowDefinitions("32*,38*,30*")
                : new RowDefinitions("30*,35*,35*");

            for (int index = 0; index < labels.Length; index++)
            {
                Button button = CreateActionTile(labels[index]);
                _actionButtons.Add(button);
                Ui.AddTaskTile(actionTilePanel, button, index % 4, index / 4);
            }

            Ui.AddTaskTile(actionTilePanel, alternativeDatePanel, 0, 2, columnSpan: 3);
            if (!mailMode) Ui.AddTaskTile(actionTilePanel, _phoneAlternativePreview, 0, 1, columnSpan: 4);
            Button primary = CreateActionTile(mailMode ? SendAction : PhoneContinueAction);
            _actionButtons.Add(primary);
            Ui.AddTaskTile(actionTilePanel, primary, 3, 2);
            RefreshActionTiles();
        }

        private void ClearActionTiles()
        {
            actionTilePanel.Children.Clear();
            _actionButtons.Clear();
            alternativeDatePanel.IsVisible = false;
            _phoneAlternativePreview.IsVisible = false;
            _tileFlashTimer.Stop();
        }

        private Button CreateActionTile(string text)
        {
            Button button = Ui.Tile(text);
            switch (text)
            {
                case SendAction: button.Click += async (_, _) => await SendMailReplyAsync(button); break;
                case PhoneConfirmAction: button.Click += async (_, _) => await OpenPhoneGuideAsync(ReplyMode.Confirm); break;
                case PhoneDeclineAction: button.Click += async (_, _) => await OpenPhoneGuideAsync(ReplyMode.Decline); break;
                case PhoneQuestionAction: button.Click += async (_, _) => await ChoosePhoneQuestionsAsync(); break;
                case PhoneContinueAction: button.Click += async (_, _) => await OpenPhoneGuideAsync(ReplyMode.Reschedule); break;
                case DateCheckedAction:
                    button.Click += (_, _) => { _dateCheckAcknowledged = true; RefreshActionTiles(); };
                    break;
                case CalendarExportAction:
                    button.Click += (_, _) => { _calendarExportRequested = !_calendarExportRequested; RefreshActionTiles(); };
                    break;
                case AddDocumentsAction: button.Click += async (_, _) => await ChooseDocumentsAsync(); break;
                case NoDocumentsAction: button.Click += (_, _) => ChooseNoDocuments(); break;
                case RescheduleAction:
                    button.Click += (_, _) =>
                    {
                        if (PhoneMode)
                        {
                            _phoneRescheduleSelected = true;
                            RefreshActionTiles();
                            dtpAlternativeDate.Focus();
                        }
                        else ChooseReplyMode(ReplyMode.Reschedule);
                    };
                    break;
                case QuestionAction: button.Click += (_, _) => ChooseReplyMode(ReplyMode.Question); break;
                case DeclineAction: button.Click += (_, _) => ChooseReplyMode(ReplyMode.Decline); break;
                case ResetAction: button.Click += (_, _) => ResetMailReply(); break;
            }
            return button;
        }

        private bool MissingDocumentChoice => _replyMode == ReplyMode.Confirm && _sentConfirmation == null &&
            _documentsRequired && _attachments.Count == 0 && !_noDocuments;

        private void RefreshActionTiles()
        {
            bool phone = PhoneMode;
            bool showPhoneDates = phone && _phoneRescheduleSelected;
            alternativeDatePanel.IsVisible = phone ? showPhoneDates : _replyMode == ReplyMode.Reschedule;
            _phoneAlternativePreview.IsVisible = showPhoneDates;
            if (showPhoneDates)
            {
                _phoneAlternativePreview.Text = _phoneAlternatives.Count > 0
                    ? string.Join("\r\n", _phoneAlternatives) : "Mindestens einen Ausweichtermin mit + hinzufügen.";
            }

            foreach (Button button in _actionButtons)
            {
                string text = Ui.GetTileText(button);
                bool selected = text switch
                {
                    DateCheckedAction => _dateCheckAcknowledged,
                    CalendarExportAction => _calendarExportRequested,
                    AddDocumentsAction => _attachments.Count > 0,
                    NoDocumentsAction => _noDocuments,
                    RescheduleAction => phone ? showPhoneDates : _replyMode == ReplyMode.Reschedule,
                    QuestionAction => _replyMode == ReplyMode.Question,
                    DeclineAction => _replyMode == ReplyMode.Decline,
                    _ => false
                };
                bool blocked = text == SendAction && MissingDocumentChoice;
                Ui.SetTileSelected(button, selected);
                button.ClearValue(Button.BackgroundProperty);
                if (blocked) button.Background = Ui.Control;
                button.Foreground = blocked ? Ui.GrayText : Ui.TextBrush;
                ToolTip.SetTip(button, text == SendAction && blocked
                    ? "Versand gesperrt. Bitte Unterlagen auswählen oder keine Unterlagen angeben." : null);

                button.IsEnabled = _sentConfirmation == null
                    ? phone || _replyMode == ReplyMode.Confirm || text is not (DateCheckedAction or CalendarExportAction)
                    : text == SendAction || (text == CalendarExportAction && _sentConfirmation.AppointmentCalendarExportPending);
                if (text == PhoneContinueAction)
                {
                    button.IsVisible = showPhoneDates;
                    button.IsEnabled = _phoneAlternatives.Count > 0;
                }
            }
        }

        private void FlashMissingSteps()
        {
            RefreshActionTiles();
            foreach (Button button in _actionButtons)
            {
                string text = Ui.GetTileText(button);
                if ((text == DateCheckedAction && !_dateCheckAcknowledged) ||
                    (text is AddDocumentsAction or NoDocumentsAction && MissingDocumentChoice))
                {
                    button.Background = FlashBrush;
                }
            }
            _tileFlashTimer.Stop();
            _tileFlashTimer.Start();
        }

        // ------------------------------------------------------------ Versand per Mail

        private async Task SendMailReplyAsync(Button button)
        {
            if (_sending || _rows.Count == 0 || !CanWorkOnTask(_rows[_currentIndex].Task)) return;

            if (_sentConfirmation == null)
            {
                if (_replyMode == ReplyMode.Confirm && (!_dateCheckAcknowledged || MissingDocumentChoice))
                {
                    FlashMissingSteps();
                    return;
                }
                if (_replyMode == ReplyMode.Question && QuestionIsMissing())
                {
                    FocusQuestion();
                    return;
                }
            }

            TaskPracticeRow row = _rows[_currentIndex];
            _sending = true;
            ContentPanel.IsEnabled = false;
            BottomActionPanel.IsEnabled = false;
            button.Content = "Sende …";
            try
            {
                await SendAppointmentEmailsAsync(row);
                CompleteCurrentConfirmationTask(row);
                LoadData();
            }
            catch (Exception error)
            {
                string detail = _sentConfirmation == null ? error.Message :
                    "Die Antwortmail wurde bereits gesendet. Beim nächsten Klick wird nur der offene Schritt wiederholt.\n\n" + error.Message;
                await Dialogs.ShowAsync(this, detail, "Bearbeitung konnte nicht abgeschlossen werden", DialogIcon.Warning);
            }
            finally
            {
                _sending = false;
                ContentPanel.IsEnabled = true;
                BottomActionPanel.IsEnabled = true;
                button.Content = SendAction;
                if (_rows.Count > 0) UpdateWorkControls(_rows[_currentIndex].Task);
            }
        }

        private async Task SendAppointmentEmailsAsync(TaskPracticeRow row)
        {
            PracticeEntry practice = row.Practice ?? throw new InvalidOperationException("Für diese Aufgabe wurde keine Praxis gefunden.");
            MailSettings settings = _settingsStore.Load().Mail;
            DateTime appointment = dtpAppointment.Value;
            bool confirmsAppointment = _replyMode == ReplyMode.Confirm;
            string receiptId = GetConfirmationReceiptId(row.Task);
            MailHistoryEntry? receipt = _sentConfirmation;
            if (receipt != null && _unsavedConfirmations.ContainsKey(receiptId)) SaveSentConfirmation(receipt);

            using MimeMessage? reply = receipt == null ? CreateReplyMessage(settings, practice) : null;
            using MimeMessage? calendar = confirmsAppointment && _calendarExportRequested && (receipt == null || receipt.AppointmentCalendarExportPending)
                ? CreateCalendarMessage(settings, row, appointment) : null;
            string? password = reply != null || calendar != null ? MailService.GetConfiguredSmtpPassword(settings) : null;

            if (reply != null)
            {
                await _mailService.SendMessageAsync(settings, password!, reply);
                receipt = new MailHistoryEntry
                {
                    Id = receiptId,
                    ReplyToHistoryEntryId = _incomingMail?.Id ?? "",
                    InReplyToMessageId = _incomingMail?.SourceMessageId ?? "",
                    ConfirmedAppointmentAt = confirmsAppointment ? appointment : null,
                    AppointmentCalendarExportPending = calendar != null
                };
                _sentConfirmation = receipt;
                _unsavedConfirmations[receiptId] = receipt;
                string mailType = _replyMode switch
                {
                    ReplyMode.Reschedule => RescheduleMailType,
                    ReplyMode.Question => QuestionMailType,
                    ReplyMode.Decline => DeclineMailType,
                    _ => ConfirmationMailType
                };
                _mailHistoryStore.RecordSentMail(practice, reply, mailType, DateTime.Now, queuedEntry: receipt, attachmentPaths: _attachments);
                _unsavedConfirmations.Remove(receiptId);
            }

            if (confirmsAppointment)
            {
                CreateOrUpdateAppointmentTask(row);
                SavePracticeAppointmentState(row);
            }
            else
            {
                DateTime sentAt = DateTextFormatter.ParseSortTimestamp(receipt?.SortTimestamp ?? "") ?? DateTime.Now;
                SavePracticeAlternativeReply(row, practice, sentAt);
            }

            if (calendar != null)
            {
                try
                {
                    await _mailService.SendMessageAsync(settings, password!, calendar);
                }
                catch (Exception error)
                {
                    throw new InvalidOperationException("Der Kalenderexport konnte nicht gesendet werden. " + error.Message, error);
                }
            }

            if (receipt?.AppointmentCalendarExportPending == true)
            {
                receipt.AppointmentCalendarExportPending = false;
                SaveSentConfirmation(receipt);
            }
            if (calendar != null) _mailHistoryStore.RecordSentMail(null, calendar, "Kalenderexport", DateTime.Now);
        }

        private void SaveSentConfirmation(MailHistoryEntry receipt)
        {
            _unsavedConfirmations[receipt.Id] = receipt;
            _mailHistoryStore.Update(receipt);
            _unsavedConfirmations.Remove(receipt.Id);
        }

        private static string GetConfirmationReceiptId(PracticeTask task) => $"terminbestaetigung-{task.Id}";

        private MimeMessage CreateReplyMessage(MailSettings settings, PracticeEntry practice)
        {
            if (!MailAddress.TryCreate(practice.Email, out MailAddress? recipient))
                throw new InvalidOperationException("Für diese Praxis ist keine gültige E-Mail-Adresse gespeichert.");

            string subject = (txtReplySubject.Text ?? "").Trim();
            if (subject.Length == 0 || string.IsNullOrWhiteSpace(GetReplyParts().Answer))
                throw new InvalidOperationException("Bitte ergänze Betreff und Antworttext.");
            string body = (txtTopEditor.Text ?? "").Trim();

            MimeMessage message = _mailService.CreateMessage(settings, practice.Name, recipient.Address, subject, body, _attachments);
            if (message.Attachments.Count() != _attachments.Count)
            {
                message.Dispose();
                throw new InvalidOperationException("Mindestens ein ausgewählter Anhang ist nicht mehr verfügbar.");
            }
            if (!string.IsNullOrWhiteSpace(_incomingMail?.SourceMessageId))
            {
                message.InReplyTo = _incomingMail.SourceMessageId;
                message.References.Add(_incomingMail.SourceMessageId);
            }
            return message;
        }

        private static MimeMessage CreateCalendarMessage(MailSettings settings, TaskPracticeRow row, DateTime appointment)
        {
            if (!MailAddress.TryCreate(settings.CalendarExportRecipient, out MailAddress? recipient))
                throw new InvalidOperationException("Trage zuerst unter Einstellungen → Mail bei „Kalenderexport an“ eine E-Mail-Adresse ein.");

            string uid = string.IsNullOrWhiteSpace(row.Task.CalendarUid) ? $"{row.Task.Id}@therapieterminplaner" /* bisherige Kennung beibehalten */ : row.Task.CalendarUid;
            string location = string.Join(", ", new[] { row.Practice?.Strasse, FormatLocation(row.Practice) }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            return AppointmentCalendarMail.Create(settings, recipient, uid, appointment, DefaultAppointmentDurationMinutes,
                GetPracticeName(row), location);
        }

        private void CreateOrUpdateAppointmentTask(TaskPracticeRow row)
        {
            DateTime appointmentAt = dtpAppointment.Value;
            _taskStore.AddIfNoOpenTask(new PracticeTask
            {
                PracticeId = row.Task.PracticeId,
                PracticeName = GetPracticeName(row),
                Type = PracticeTaskTypes.AttendAppointment,
                Title = "Termin wahrnehmen",
                Description = "Termin wurde bestätigt.",
                Status = PracticeTaskStatus.Open,
                Channel = "Termin",
                DueAt = appointmentAt,
                CreatedAt = DateTime.Now,
                PriorityBase = 95,
                DisplayLane = 1,
                ColorKey = "Appointment",
                IsAutomated = false,
                IsFollowUp = false,
                Source = "Terminbestätigung",
                CalendarExportEnabled = true,
                CalendarExportedAt = row.Task.CalendarExportedAt,
                DurationMinutes = DefaultAppointmentDurationMinutes,
                CalendarUid = row.Task.CalendarUid,
                CalendarTitle = "Termin wahrnehmen",
                CalendarDescription = GetPracticeName(row),
                Notes = AppendNote("", "Termin wurde bestätigt.")
            });
        }

        private void CompleteCurrentConfirmationTask(TaskPracticeRow row) => _taskStore.DeleteTask(row.Task.Id);

        private void SavePracticeAlternativeReply(TaskPracticeRow row, PracticeEntry practice, DateTime sentAt)
        {
            (string nextAction, string note) = _replyMode switch
            {
                ReplyMode.Reschedule => ("Rückmeldung zum Ausweichtermin abwarten", "Um einen Ausweichtermin gebeten."),
                ReplyMode.Question => ("Antwort auf Rückfrage abwarten", "Rückfrage zum Terminangebot gesendet."),
                ReplyMode.Decline => ("Terminangebot abgesagt", "Den angebotenen Termin per Mail abgesagt."),
                _ => throw new InvalidOperationException("Unbekannte Antwortvariante.")
            };

            if (_replyMode == ReplyMode.Question)
            {
                AddWaitingTask(row, PracticeTaskTypes.AwaitPracticeMail,
                    "Die Rückfrage zum Terminangebot wurde per Mail gesendet.", QuestionMailType, sentAt);
            }

            if (!GetOpenPracticeTasks(row.Task.PracticeId).Any(task => task.Type == PracticeTaskTypes.AttendAppointment))
            {
                practice.NaechsteAktion = nextAction;
                if (_replyMode != ReplyMode.Question && practice.Status == "Termin möglich") practice.Status = "Antwort erhalten";
            }
            SavePracticeNote(practice, note);
        }

        private void AddWaitingTask(TaskPracticeRow row, string type, string reason, string source, DateTime createdAt, string details = "")
        {
            bool viaMail = type == PracticeTaskTypes.AwaitPracticeMail;
            _taskStore.AddIfNoOpenTask(new PracticeTask
            {
                Id = $"{row.Task.Id}-{type}",
                PracticeId = row.Task.PracticeId,
                PracticeName = GetPracticeName(row),
                Type = type,
                Title = viaMail ? "Auf Mailantwort warten" : "Auf Rückruf warten",
                Description = string.IsNullOrWhiteSpace(details) ? reason : reason + "\r\n\r\n" + details,
                Channel = viaMail ? "Mail" : "Telefon",
                Status = PracticeTaskStatus.Waiting,
                CreatedAt = createdAt,
                IsFollowUp = true,
                Source = source
            });
        }

        private void SavePracticeAppointmentState(TaskPracticeRow row, string guideNote = "")
        {
            if (row.Practice == null) return;
            row.Practice.Status = "Termin möglich";
            row.Practice.WartezeitOderTermin = dtpAppointment.Value.ToString("dd.MM.yyyy HH:mm");
            row.Practice.NaechsteAktion = "Termin wahrnehmen";
            row.Practice.WiedervorlageAm = dtpAppointment.Value.ToString("dd.MM.yyyy");
            string note = PhoneMode ? "Termin telefonisch bestätigt." : "Terminbestätigung per Mail gesendet.";
            if (PhoneMode)
            {
                string written = CombinePhoneNotes(guideNote);
                if (written.Length > 0) note += "\r\n" + written;
            }
            SavePracticeNote(row.Practice, note);
        }

        private void SavePracticeNote(PracticeEntry practice, string note)
        {
            DateTime? sentAt = DateTextFormatter.ParseSortTimestamp(_sentConfirmation?.SortTimestamp ?? "");
            string stampedNote = $"{sentAt ?? DateTime.Now:dd.MM.yyyy HH:mm}: {note}";
            if (!sentAt.HasValue || !practice.Notizen.ReplaceLineEndings("\n").Split('\n').Contains(stampedNote))
            {
                practice.Notizen = AppendNote(practice.Notizen, note, sentAt);
            }
            _practiceDataStore.SavePractices(new[] { practice });
        }

        // ------------------------------------------------------------ Telefon

        private async Task ChoosePhoneQuestionsAsync()
        {
            AppointmentPhoneQuestionsWindow form = new();
            if (await ShowTaskSideDialogAsync(form, contactHistoryCard) == DialogResult.Ok)
            {
                await OpenPhoneGuideAsync(ReplyMode.Question, form.Selection);
            }
        }

        private async Task OpenPhoneGuideAsync(ReplyMode mode, AppointmentPhoneQuestions? questions = null)
        {
            if (_rows.Count == 0 || !PhoneMode || !CanWorkOnTask(_rows[_currentIndex].Task) ||
                (mode == ReplyMode.Reschedule && _phoneAlternatives.Count == 0))
            {
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];
            AppointmentPhoneContact contact = AppointmentPhoneContact.Find(_incomingMail, _inboundHistory, row.Practice?.Telefon);
            string title = mode switch
            {
                ReplyMode.Confirm => "Termin telefonisch bestätigen",
                ReplyMode.Reschedule => "Termin telefonisch verschieben",
                ReplyMode.Question => "Telefonische Rückfrage",
                _ => "Termin telefonisch absagen"
            };
            string guide = BuildPhoneGuide(mode, questions);
            string note = _taskStore.LoadPhoneGuideNote(row.Task.Id);
            PhoneGuideWindow form = new(title, GetPracticeName(row), contact, guide,
                note, text => _taskStore.SavePhoneGuideNote(row.Task.Id, text),
                mode == ReplyMode.Confirm, row.Task.CalendarExportedAt.HasValue,
                (calendar, text) => CompletePhoneGuideAsync(row, mode, questions, calendar, text));
            if (await ShowTaskSideDialogAsync(form, contactHistoryCard) == DialogResult.Ok) LoadData();
        }

        private string BuildPhoneGuide(ReplyMode mode, AppointmentPhoneQuestions? questions)
        {
            MailSettings settings = _settingsStore.Load().Mail;
            string ownName = string.IsNullOrWhiteSpace(settings.DisplayName) ? "[dein Name]" : settings.DisplayName;
            string offered = dtpAppointment.Value.ToString("dd.MM.yyyy 'um' HH:mm 'Uhr'");
            string opening = $"Guten Tag, mein Name ist {ownName}. Ich rufe wegen Ihres Terminangebots am {offered} an.";
            string purpose = mode switch
            {
                ReplyMode.Confirm => "Den vorgeschlagenen Termin möchte ich gerne bestätigen.\r\n\r\n" +
                    "Datum, Uhrzeit und Praxisstandort noch einmal gemeinsam abgleichen. Nachfragen, ob Unterlagen mitzubringen sind.",
                ReplyMode.Decline => "Leider kann ich den vorgeschlagenen Termin nicht wahrnehmen und möchte ihn absagen.\r\n\r\n" +
                    "Kurz rückfragen, ob die Absage eingetragen ist.",
                ReplyMode.Reschedule => "Den vorgeschlagenen Termin kann ich leider nicht wahrnehmen. Ist ein Ausweichtermin möglich?\r\n\r\n" +
                    "Diese Termine kann ich anbieten:\r\n" + string.Join("\r\n", _phoneAlternatives.Select(date => "• " + date)) +
                    "\r\n\r\nVereinbarte Rückmeldung oder einen neuen Terminvorschlag in der Gesprächsnotiz festhalten.",
                _ => BuildPhoneQuestionGuide(questions, settings.EmailAddress)
            };
            return opening + "\r\n\r\n" + purpose + "\r\n\r\nVielen Dank für Ihre Hilfe. Auf Wiederhören.";
        }

        private static string BuildPhoneQuestionGuide(AppointmentPhoneQuestions? questions, string ownEmail)
        {
            List<string> steps = new()
            {
                "Bevor ich mich zum Termin festlege, würde ich gern noch etwas klären. Haben Sie gerade einen Moment dafür?"
            };
            if (questions is { Questions.Count: > 0 })
            {
                steps.Add("Meine erste Frage wäre: " + questions.Questions[0]);
                foreach (string question in questions.Questions.Skip(1)) steps.Add("Darf ich noch etwas fragen? " + question);
            }
            if (questions?.RequestCall == true)
            {
                steps.Add("Wenn wir das gerade nicht klären können: Könnten Sie mich bitte zurückrufen? " +
                    "Meine Telefonnummer ist [deine Telefonnummer].");
            }
            if (questions?.RequestMail == true)
            {
                string transition = questions.RequestCall ? "Wenn eine schriftliche Rückmeldung einfacher ist" :
                    "Wenn es für Sie einfacher ist, mir die Informationen schriftlich zu geben";
                string address = string.IsNullOrWhiteSpace(ownEmail) ? "[deine E-Mail-Adresse]" : ownEmail;
                steps.Add($"{transition}: Könnten Sie mir bitte per Mail an {address} antworten?");
            }
            steps.Add("Zum Abschluss die Vereinbarung kurz wiederholen. Wenn ein Rückruf oder eine Mail vereinbart wurde, " +
                "nachfragen, wann ich mit einer Rückmeldung rechnen kann.");
            return string.Join("\r\n\r\n", steps);
        }

        private async Task CompletePhoneGuideAsync(TaskPracticeRow row, ReplyMode mode, AppointmentPhoneQuestions? questions,
            bool calendar, string guideNote)
        {
            if (row.Practice == null && !string.IsNullOrWhiteSpace(guideNote))
                throw new InvalidOperationException("Die Gesprächsnotiz bleibt in dieser Aufgabe gespeichert. Die zugehörige Praxis fehlt.");

            if (mode == ReplyMode.Confirm)
            {
                if (calendar && !row.Task.CalendarExportedAt.HasValue)
                {
                    MailSettings settings = _settingsStore.Load().Mail;
                    using var message = CreateCalendarMessage(settings, row, dtpAppointment.Value);
                    string password = MailService.GetConfiguredSmtpPassword(settings);
                    await _mailService.SendMessageAsync(settings, password, message);
                    row.Task.CalendarExportedAt = DateTime.Now;
                    _taskStore.Save(row.Task);
                    _mailHistoryStore.RecordSentMail(null, message, "Kalenderexport", DateTime.Now);
                }
                CreateOrUpdateAppointmentTask(row);
                SavePracticeAppointmentState(row, guideNote);
            }
            else
            {
                SavePhoneAlternative(row, mode, questions, guideNote);
            }
            CompleteCurrentConfirmationTask(row);
        }

        private void SavePhoneAlternative(TaskPracticeRow row, ReplyMode mode, AppointmentPhoneQuestions? questions, string guideNote)
        {
            string questionsText = questions == null ? "" : string.Join("\r\n", questions.Questions);
            const string source = "Telefonat zum Terminangebot";
            DateTime now = DateTime.Now;
            if (questions?.RequestCall == true)
                AddWaitingTask(row, PracticeTaskTypes.AwaitPracticeCall, "Die Praxis wurde um einen Rückruf gebeten.", source, now, questionsText);
            if (questions?.RequestMail == true)
                AddWaitingTask(row, PracticeTaskTypes.AwaitPracticeMail, "Die Praxis wurde um eine Antwort per Mail gebeten.", source, now, questionsText);

            if (row.Practice == null) return;
            (string next, string note) = mode switch
            {
                ReplyMode.Reschedule => ("Rückmeldung zum Ausweichtermin abwarten",
                    "Telefonisch um einen Ausweichtermin gebeten.\r\n" + string.Join("\r\n", _phoneAlternatives)),
                ReplyMode.Question => (questions switch
                {
                    { RequestCall: true, RequestMail: true } => "Auf Rückruf oder Mailantwort warten",
                    { RequestCall: true } => "Auf Rückruf warten",
                    { RequestMail: true } => "Auf Mailantwort warten",
                    _ => "Telefonische Rückfrage gestellt"
                }, "Rückfrage zum Terminangebot gestellt." +
                    (questions?.RequestCall == true ? "\r\nUm Rückruf gebeten." : "") +
                    (questions?.RequestMail == true ? "\r\nUm Antwort per Mail gebeten." : "") +
                    (questionsText.Length > 0 ? "\r\n" + questionsText : "")),
                _ => ("Terminangebot abgesagt", "Den angebotenen Termin telefonisch abgesagt.")
            };
            if (!GetOpenPracticeTasks(row.Task.PracticeId).Any(task => task.Type == PracticeTaskTypes.AttendAppointment))
            {
                row.Practice.NaechsteAktion = next;
                if (mode != ReplyMode.Question && row.Practice.Status == "Termin möglich") row.Practice.Status = "Antwort erhalten";
            }
            string written = CombinePhoneNotes(guideNote);
            SavePracticeNote(row.Practice, "Telefonnotiz: " + note.TrimEnd() + (written.Length > 0 ? "\r\n" + written : ""));
        }

        private string GetWrittenPhoneNotes()
        {
            string editor = (txtTopEditor.Text ?? "").ReplaceLineEndings("\r\n");
            return editor.StartsWith(_prefilledPhoneNotes, StringComparison.Ordinal)
                ? editor[_prefilledPhoneNotes.Length..].Trim() : editor.Trim();
        }

        private string CombinePhoneNotes(string guideNote) =>
            string.Join("\r\n\r\n", new[] { GetWrittenPhoneNotes(), guideNote.Trim() }
                .Where(note => note.Length > 0).Distinct(StringComparer.Ordinal));

        // ------------------------------------------------------------ Navigation und Hilfsfunktionen

        private void MoveTo(int index)
        {
            if (_rows.Count == 0) return;
            int nextIndex = Math.Clamp(index, 0, _rows.Count - 1);
            if (nextIndex != _currentIndex)
            {
                _currentIndex = nextIndex;
                ShowCurrentTask();
            }
        }

        private void MoveToRandomTask()
        {
            if (_rows.Count <= 1) return;
            int nextIndex;
            do nextIndex = _random.Next(_rows.Count);
            while (nextIndex == _currentIndex);
            MoveTo(nextIndex);
        }

        private void OnKeyDown(object? sender, KeyEventArgs e)
        {
            if (FocusManager?.GetFocusedElement() is TextBox || _contactHistory.IsKeyboardFocusWithin) return;
            if (e.Key == Key.Left) { MoveTo(_currentIndex - 1); e.Handled = true; }
            else if (e.Key == Key.Right) { MoveTo(_currentIndex + 1); e.Handled = true; }
        }

        private DateTime GetInitialAppointmentDate(TaskPracticeRow row)
        {
            var culture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
            if (row.Task.Type == PracticeTaskTypes.ConfirmAppointment &&
                DateTime.TryParse(row.Practice?.WartezeitOderTermin, culture, System.Globalization.DateTimeStyles.None, out DateTime offered))
            {
                return offered;
            }
            if (row.Task.DueAt.HasValue) return row.Task.DueAt.Value;
            if (DateTime.TryParse(row.Practice?.WartezeitOderTermin, culture, System.Globalization.DateTimeStyles.None, out DateTime parsedDate))
            {
                return parsedDate;
            }
            return DateTime.Today;
        }

        private static bool IsAppointmentTask(PracticeTask task) =>
            string.Equals(task.Type, PracticeTaskTypes.ConfirmAppointment, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(task.Type, PracticeTaskTypes.CalendarExport, StringComparison.OrdinalIgnoreCase);

        private string ReplacePlaceholders(string template, TaskPracticeRow row, string ownName)
        {
            PracticeEntry? practice = row.Practice;
            string appointmentText = dtpAppointment.Value.ToString("dd.MM.yyyy HH:mm");
            string waitingTimeText = (practice?.WartezeitOderTermin ?? "").Contains("Wartezeit", StringComparison.OrdinalIgnoreCase)
                ? practice!.WartezeitOderTermin : "";
            string text = (template ?? "")
                .Replace("{PraxisName}", GetPracticeName(row))
                .Replace("{Typ}", practice?.Typ ?? "")
                .Replace("{Ort}", practice?.Ort ?? "")
                .Replace("{PLZ}", practice?.PLZ ?? "")
                .Replace("{Email}", practice?.Email ?? "")
                .Replace("{ErsteAnfrageAm}", practice?.ErsteAnfrageAm ?? "")
                .Replace("{LetzteAnfrageAm}", practice?.LetzteAnfrageAm ?? "")
                .Replace("{LetzteAntwortAm}", practice?.LetzteAntwortAm ?? "")
                .Replace("{WartezeitOderTermin}", practice?.WartezeitOderTermin ?? row.Task.DueDateText)
                .Replace("{Wartezeit}", waitingTimeText)
                .Replace("{Termin}", appointmentText)
                .Replace("{NaechsteAktion}", practice?.NaechsteAktion ?? "")
                .Replace("{WiedervorlageAm}", practice?.WiedervorlageAm ?? "");
            return MailTemplateService.ReplaceOwnName(text, ownName);
        }

        private static string AppendNote(string existingNotes, string note, DateTime? at = null)
        {
            string stamp = (at ?? DateTime.Now).ToString("dd.MM.yyyy HH:mm");
            return string.IsNullOrWhiteSpace(existingNotes) ? $"{stamp}: {note}" : existingNotes.Trim() + "\r\n" + $"{stamp}: {note}";
        }

        private static string GetPracticeName(TaskPracticeRow row) =>
            !string.IsNullOrWhiteSpace(row.Practice?.Name) ? row.Practice.Name : row.Task.PracticeName;

        private static string FormatLocation(PracticeEntry? practice) => practice == null ? "" :
            string.Join(" ", new[] { practice.PLZ, practice.Ort }.Where(part => !string.IsNullOrWhiteSpace(part)));

        private enum ReplyMode { Confirm, Reschedule, Question, Decline }

        private sealed record TaskPracticeRow(PracticeTask Task, PracticeEntry? Practice);
    }
}
