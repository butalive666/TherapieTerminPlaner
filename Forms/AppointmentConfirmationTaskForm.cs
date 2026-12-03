using System.Net.Mail;
using MimeKit;

namespace TherapieTerminPlaner
{
    public partial class AppointmentConfirmationTaskForm : TaskWorkFormBase
    {
        private static readonly Color AppointmentColor = Color.FromArgb(83, 176, 112);
        private static readonly Color SelectedActionColor = Color.FromArgb(219, 236, 255);
        private const string DateCheckedAction = "Datum geprüft";
        private const string CalendarExportAction = "Kalenderexport";
        private const string AddDocumentsAction = "Unterlagen zusammenstellen";
        private const string NoDocumentsAction = "Keine Unterlagen vorhanden";
        private const string SendAction = "Senden";
        private const string RescheduleAction = "Termin verschieben";
        private const string QuestionAction = "Manuelle Rückfrage ohne Bestätigung";
        private const string DeclineAction = "Absagen";
        private const string ResetAction = "Zurücksetzen";
        private const string RescheduleText = "Den vorgeschlagenen Termin kann ich leider nicht wahrnehmen. Wäre ein Ausweichtermin möglich?";
        private const string AlternativeDatesHeading = "Folgende Ausweichtermine kann ich Ihnen anbieten:";
        private const string QuestionPlaceholder = "[Bitte Rückfrage eingeben]";
        private const string ConfirmationMailType = "Terminbestätigung";
        private const string RescheduleMailType = "Terminverschiebung";
        private const string QuestionMailType = "Rückfrage zum Termin";
        private const string DeclineMailType = "Terminabsage";
        private const int DefaultAppointmentDurationMinutes = 60;
        private const int AppointmentDateRowHeight = 44;
        private const int MinimumNextStepsHeight = 292;

        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly MailHistoryStore _mailHistoryStore = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly MailService _mailService = new();
        private readonly PracticeContactHistoryControl _contactHistory = new();
        private readonly Random _random = new();
        private readonly List<TaskPracticeRow> _rows = new();
        private readonly List<Button> _actionButtons = new();
        private readonly List<string> _attachments = new();
        private readonly Dictionary<string, MailHistoryEntry> _unsavedConfirmations = new(StringComparer.OrdinalIgnoreCase);
        private readonly Font _selectedActionFont = new(SystemFonts.DefaultFont, FontStyle.Bold);
        private readonly System.Windows.Forms.Timer _tileFlashTimer = new() { Interval = 650 };
        private readonly System.Windows.Forms.Timer _questionFlashTimer = new() { Interval = 650 };

        private Label lblPosition = null!;
        private Button btnPrevious = null!;
        private Button btnRandom = null!;
        private Button btnNext = null!;
        private Label lblPracticeName = null!;
        private Label lblPracticeDetails = null!;
        private RadioButton rbConfirmByMail = null!;
        private RadioButton rbConfirmByPhone = null!;
        private Label lblTopTitle = null!;
        private TextBox txtTopEditor = null!;
        private TableLayoutPanel replyLayout = null!;
        private TextBox txtReplySubject = null!;
        private TextBox txtOriginalMail = null!;
        private TableLayoutPanel subjectRow = null!;
        private Panel attachmentPanel = null!;
        private TableLayoutPanel attachmentList = null!;
        private TableLayoutPanel appointmentDatePanel = null!;
        private DateTimePicker dtpAppointment = null!;
        private Label lblOfferedAppointment = null!;
        private TableLayoutPanel nextStepsLayout = null!;
        private TableLayoutPanel actionTilePanel = null!;
        private Control contactHistoryCard = null!;
        private TableLayoutPanel alternativeDatePanel = null!;
        private DateTimePicker dtpAlternativeDate = null!;
        private ComboBox cmbAlternativePeriod = null!;

        private int _currentIndex;
        private string _prefilledPhoneNotes = "";
        private bool _dateCheckAcknowledged;
        private bool _documentsRequired;
        private bool _noDocuments;
        private bool _changingTask;
        private bool _calendarExportRequested;
        private bool _sending;
        private string _documentParagraph = "";
        private string _draftAppointmentDate = "";
        private string _emptyQuestionDraft = "";
        private ReplyMode _replyMode;
        private MailHistoryEntry? _incomingMail;
        private MailHistoryEntry? _sentConfirmation;

        public AppointmentConfirmationTaskForm(string? initialTaskId = null)
            : base("Termin bestätigen", initialTaskId)
        {
            ConfigureWideTaskWindow(860, 760);
            KeyPreview = true;

            InitializeUi();
            LoadData();

            _tileFlashTimer.Tick += (_, _) =>
            {
                _tileFlashTimer.Stop();
                RefreshActionTiles();
            };
            _questionFlashTimer.Tick += (_, _) => ClearQuestionFlash();
            KeyDown += AppointmentConfirmationTaskForm_KeyDown;
            Shown += (_, _) => _contactHistory.FocusLatest();
            Disposed += (_, _) =>
            {
                alternativeDatePanel.Dispose();
                _phoneAlternativePreview.Dispose();
                _selectedActionFont.Dispose();
                _tileFlashTimer.Dispose();
                _questionFlashTimer.Dispose();
            };
        }

        private void InitializeUi()
        {
            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(BuildNavigationBar(), 0, 0);

            TableLayoutPanel body = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 2,
                Margin = Padding.Empty
            };

            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 41));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            RowStyle nextStepsRow = new(SizeType.Absolute, MinimumNextStepsHeight);
            body.RowStyles.Add(nextStepsRow);
            body.ClientSizeChanged += (_, _) => nextStepsRow.Height = Math.Min(body.ClientSize.Height,
                Math.Max(MinimumNextStepsHeight, body.ClientSize.Height * 0.55f));

            TableLayoutPanel left = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0, 0, TaskSectionGap, 0)
            };

            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
            left.Controls.Add(BuildContactCard(), 0, 0);
            left.Controls.Add(BuildConfirmMethodCard(), 0, 1);

            body.Controls.Add(left, 0, 0);
            body.SetRowSpan(left, 2);
            body.Controls.Add(BuildTopRightCard(), 1, 0);
            body.Controls.Add(BuildBottomRightCard(), 1, 1);
            contactHistoryCard = CreateTaskCard("Kontaktverlauf", AppointmentColor, _contactHistory, emphasized: true);
            contactHistoryCard.Margin = new Padding(TaskSectionGap, 0, 0, 0);
            body.Controls.Add(contactHistoryCard, 2, 0);
            body.SetRowSpan(contactHistoryCard, 2);

            root.Controls.Add(body, 0, 1);
            ContentPanel.Controls.Add(root);
        }

        private Control BuildNavigationBar()
        {
            lblPosition = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 16f, FontStyle.Bold)
            };

            btnPrevious = CreateNavButton("Zurück");
            btnRandom = CreateNavButton("Zufall");
            btnNext = CreateNavButton("Weiter");

            btnPrevious.Click += (_, _) => MoveTo(_currentIndex - 1);
            btnRandom.Click += (_, _) => MoveToRandomTask();
            btnNext.Click += (_, _) => MoveTo(_currentIndex + 1);

            return CreateTaskNavigationCard(btnPrevious, lblPosition, btnRandom, btnNext, wide: true,
                AppointmentColor, Color.FromArgb(240, 250, 244));
        }

        private Control BuildContactCard()
        {
            TableLayoutPanel content = new()
            {
                ColumnCount = 1,
                RowCount = 3
            };

            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 116));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            lblPracticeName = new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 16f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            lblPracticeDetails = new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.TopLeft
            };

            content.Controls.Add(lblPracticeName, 0, 0);
            content.Controls.Add(lblPracticeDetails, 0, 1);
            content.Controls.Add(CreatePracticeTaskLinks(AppointmentColor), 0, 2);
            return CreateTaskCard("Kontakt", AppointmentColor, content, emphasized: true);
        }

        private Control BuildConfirmMethodCard()
        {
            TableLayoutPanel content = new()
            {
                ColumnCount = 1,
                RowCount = 2
            };

            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

            rbConfirmByMail = new RadioButton
            {
                Text = "per Mail bestätigen",
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Checked = true
            };

            rbConfirmByPhone = new RadioButton
            {
                Text = "telefonisch bestätigen",
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };

            rbConfirmByMail.CheckedChanged += (_, _) =>
            {
                if (rbConfirmByMail.Checked)
                {
                    UpdateMode();
                }
            };
            rbConfirmByPhone.CheckedChanged += (_, _) =>
            {
                if (rbConfirmByPhone.Checked)
                {
                    UpdateMode();
                }
            };
            content.Controls.Add(rbConfirmByMail, 0, 0);
            content.Controls.Add(rbConfirmByPhone, 0, 1);

            Control card = CreateTaskCard("Bestätigung über", AppointmentColor, content, emphasized: true);
            card.Margin = new Padding(0, TaskSectionGap, 0, 0);
            return card;
        }

        private Control BuildTopRightCard()
        {
            replyLayout = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = 5
            };

            replyLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            replyLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
            replyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
            replyLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
            replyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 0));

            lblTopTitle = new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            txtTopEditor = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 6),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                AcceptsTab = true
            };

            subjectRow = new() { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
            subjectRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            subjectRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            subjectRow.Controls.Add(new Label
            {
                Text = "Betreff", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0)
            }, 0, 0);
            txtReplySubject = new TextBox { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = "Betreff" };
            subjectRow.Controls.Add(txtReplySubject, 1, 0);

            attachmentPanel = new() { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
            attachmentList = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2
            };
            attachmentList.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            attachmentList.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            attachmentPanel.Controls.Add(attachmentList);

            txtOriginalMail = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                AccessibleName = "Ursprüngliche Nachricht"
            };

            replyLayout.Controls.Add(lblTopTitle, 0, 0);
            replyLayout.Controls.Add(subjectRow, 0, 1);
            replyLayout.Controls.Add(txtTopEditor, 0, 2);
            replyLayout.Controls.Add(attachmentPanel, 0, 3);
            replyLayout.Controls.Add(txtOriginalMail, 0, 4);

            Control card = CreateTaskCard("Bestätigung vorbereiten", AppointmentColor, replyLayout, emphasized: true);
            card.Margin = new Padding(0, 0, 0, TaskSectionGap);
            return card;
        }

        private Control BuildBottomRightCard()
        {
            nextStepsLayout = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = 2
            };

            nextStepsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, AppointmentDateRowHeight));
            nextStepsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            appointmentDatePanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.FromArgb(232, 248, 238),
                Padding = new Padding(8, 3, 8, 3),
                Margin = new Padding(0, 0, 0, 8)
            };

            appointmentDatePanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            appointmentDatePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            appointmentDatePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Label title = new()
            {
                Text = "Vorgeschlagener Termin",
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 10, 0),
                Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            Panel dateValue = new() { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(0, 2, 0, 0) };
            Font dateFont = new(SystemFonts.DefaultFont.FontFamily, 11f, FontStyle.Bold);
            lblOfferedAppointment = new Label
            {
                AccessibleName = "Vorgeschlagener Termin",
                Dock = DockStyle.Fill,
                Font = dateFont,
                TextAlign = ContentAlignment.MiddleLeft
            };

            dtpAppointment = new DateTimePicker
            {
                Dock = DockStyle.Top,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd.MM.yyyy HH:mm",
                Font = dateFont,
                CalendarMonthBackground = Color.FromArgb(232, 248, 238),
                AccessibleName = "Vorgeschlagenen Termin prüfen"
            };
            dtpAppointment.ValueChanged += (_, _) => AppointmentDateChanged();

            dateValue.Controls.Add(lblOfferedAppointment);
            dateValue.Controls.Add(dtpAppointment);
            appointmentDatePanel.Controls.Add(title, 0, 0);
            appointmentDatePanel.Controls.Add(dateValue, 1, 0);

            actionTilePanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                ColumnCount = 4,
                RowCount = 2
            };

            for (int column = 0; column < 4; column++)
            {
                actionTilePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            }

            alternativeDatePanel = BuildAlternativeDatePanel();

            nextStepsLayout.Controls.Add(appointmentDatePanel, 0, 0);
            nextStepsLayout.Controls.Add(actionTilePanel, 0, 1);

            return CreateTaskCard("Nächste Schritte", Color.FromArgb(210, 214, 220), nextStepsLayout);
        }

        private TableLayoutPanel BuildAlternativeDatePanel()
        {
            TableLayoutPanel panel = new()
            {
                ColumnCount = 3,
                RowCount = 1,
                Dock = DockStyle.Fill,
                Visible = false
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36));
            dtpAlternativeDate = new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd.MM.yyyy",
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 0, 6, 0),
                AccessibleName = "Datum des Ausweichtermins"
            };
            cmbAlternativePeriod = new ComboBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Margin = new Padding(0, 0, 6, 0),
                DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = "Tageszeit des Ausweichtermins"
            };
            cmbAlternativePeriod.Items.AddRange(new[] { "Vormittags", "Nachmittags" });
            cmbAlternativePeriod.SelectedIndex = 0;
            Button add = new()
            {
                Text = "+", AccessibleName = "Ausweichtermin hinzufügen", Anchor = AnchorStyles.Left | AnchorStyles.Right,
                Height = 26, Margin = Padding.Empty
            };
            add.Click += (_, _) => AddAlternativeDate();
            panel.Controls.Add(dtpAlternativeDate, 0, 0);
            panel.Controls.Add(cmbAlternativePeriod, 1, 0);
            panel.Controls.Add(add, 2, 0);
            return panel;
        }

        private void LoadData()
        {
            Dictionary<string, PracticeEntry> practicesById = _practiceDataStore
                .LoadPractices()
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
            _inboundHistory = [];
            _emptyQuestionDraft = "";
            ClearQuestionFlash();
            _documentParagraph = "";
            _attachments.Clear();
            _incomingMail = null;
            _sentConfirmation = null;

            bool hasRows = _rows.Count > 0;
            btnPrevious.Enabled = hasRows && _currentIndex > 0;
            btnNext.Enabled = hasRows && _currentIndex < _rows.Count - 1;
            btnRandom.Enabled = hasRows && _rows.Count > 1;

            if (!hasRows)
            {
                lblPosition.Text = "0 von 0";
                lblPracticeName.Text = "Keine fällige Terminaufgabe";
                lblPracticeDetails.Text = "Aktuell ist keine Terminbestätigung fällig.";
                txtTopEditor.Clear();
                txtReplySubject.Clear();
                txtOriginalMail.Clear();
                ShowReplyFields(false);
                appointmentDatePanel.Enabled = false;
                appointmentDatePanel.Visible = false;
                nextStepsLayout.RowStyles[0].Height = 0;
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
                $"{practice?.Typ ?? ""}\r\n" +
                $"{practice?.Strasse ?? ""}\r\n" +
                $"{FormatLocation(practice)}\r\n" +
                $"Telefon: {FormatEmpty(practice?.Telefon)}\r\n" +
                $"E-Mail: {FormatEmpty(practice?.Email)}\r\n" +
                $"Quelle: {FormatEmpty(practice?.Quelle ?? row.Task.Source)}";

            LoadReplyMail(row);
            _changingTask = true;
            DateTime offeredAppointment = GetInitialAppointmentDate(row);
            lblOfferedAppointment.Text = offeredAppointment.ToString("dd.MM.yyyy HH:mm");
            dtpAppointment.Value = _sentConfirmation?.ConfirmedAppointmentAt ?? offeredAppointment;
            ResetAlternativeDatePicker();
            if (_sentConfirmation == null && string.Equals(row.Task.Channel, "Telefon", StringComparison.OrdinalIgnoreCase))
                rbConfirmByPhone.Checked = true;
            else
                rbConfirmByMail.Checked = true;
            _changingTask = false;
            UpdateMode();
            ShowPracticeTasks(row.Task, practice);
            _contactHistory.SetPractice(practice);
        }

        private void UpdateWorkControls(PracticeTask task)
        {
            bool canWork = CanWorkOnTask(task);
            bool canEditConfirmation = canWork && _sentConfirmation == null;
            appointmentDatePanel.Enabled = true;
            appointmentDatePanel.Visible = true;
            nextStepsLayout.RowStyles[0].Height = AppointmentDateRowHeight;
            bool showOfferedOnly = rbConfirmByMail.Checked && _replyMode != ReplyMode.Confirm;
            lblOfferedAppointment.Visible = showOfferedOnly;
            dtpAppointment.Visible = !showOfferedOnly;
            dtpAppointment.Enabled = canEditConfirmation;
            actionTilePanel.Enabled = canWork;
            alternativeDatePanel.Enabled = canEditConfirmation;
            rbConfirmByMail.Enabled = canEditConfirmation;
            rbConfirmByPhone.Enabled = canEditConfirmation;
            txtTopEditor.ReadOnly = !canEditConfirmation;
            txtReplySubject.ReadOnly = !canEditConfirmation;
            attachmentPanel.Enabled = canEditConfirmation;
            RefreshActionTiles();
        }

        private void UpdateMode()
        {
            if (_changingTask || _rows.Count == 0 || actionTilePanel == null)
            {
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];
            if (rbConfirmByPhone.Checked)
            {
                ShowReplyFields(false);
                lblTopTitle.Text = "Gesprächsnotiz";
                _prefilledPhoneNotes = BuildPhoneConfirmationNotes(row).ReplaceLineEndings("\r\n");
                txtTopEditor.Text = _prefilledPhoneNotes;
                BuildActionTiles(new[]
                {
                    PhoneConfirmAction,
                    PhoneDeclineAction,
                    RescheduleAction,
                    PhoneQuestionAction
                });
                UpdateWorkControls(row.Task);
                return;
            }

            lblTopTitle.Text = "Mailantwort";
            LoadMailReplyDraft(row);
            ShowReplyFields(true);
            BuildActionTiles(new[]
            {
                DateCheckedAction,
                CalendarExportAction,
                AddDocumentsAction,
                NoDocumentsAction,
                RescheduleAction,
                QuestionAction,
                DeclineAction,
                ResetAction
            }, mailMode: true);
            UpdateWorkControls(row.Task);
        }

        private void LoadReplyMail(TaskPracticeRow row)
        {
            if (row.Practice == null)
            {
                return;
            }

            string taskSuffix = "-" + PracticeTaskTypes.ConfirmAppointment;
            string? historyId = row.Task.Id.EndsWith(taskSuffix, StringComparison.OrdinalIgnoreCase)
                ? row.Task.Id[..^taskSuffix.Length]
                : null;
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

            if (historyId == null)
            {
                return;
            }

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
                // Eine bereits offene Unterlagenaufgabe kann das Anlegen einer weiteren verhindern.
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
                ? defaults.AppointmentConfirmationSubject
                : templates.AppointmentConfirmationSubject;
            string bodyTemplate = string.IsNullOrWhiteSpace(templates.AppointmentConfirmationBody)
                ? defaults.AppointmentConfirmationBody
                : templates.AppointmentConfirmationBody;
            _draftAppointmentDate = dtpAppointment.Value.ToString("dd.MM.yyyy HH:mm");
            _documentParagraph = "";
            txtReplySubject.Text = ReplacePlaceholders(subjectTemplate, row, settings.Mail.DisplayName);
            txtTopEditor.Text = ReplacePlaceholders(bodyTemplate, row, settings.Mail.DisplayName).ReplaceLineEndings("\r\n");
            txtOriginalMail.Text = _incomingMail == null ? "" :
                "--- Ursprüngliche Nachricht ---\r\n" +
                "Von: " + _incomingMail.From + "\r\n" +
                "Datum: " + _incomingMail.SentOrReceivedAt + "\r\n" +
                "Betreff: " + _incomingMail.Subject + "\r\n\r\n" +
                _incomingMail.BodyText.ReplaceLineEndings("\r\n");
            if (_sentConfirmation != null)
            {
                txtReplySubject.Text = _sentConfirmation.Subject;
                string sentBody = _sentConfirmation.BodyText.ReplaceLineEndings("\r\n");
                int quoteStart = sentBody.LastIndexOf("\r\n\r\n--- Ursprüngliche Nachricht ---", StringComparison.Ordinal);
                txtTopEditor.Text = quoteStart < 0 ? sentBody : sentBody[..quoteStart];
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
                    ? txtTopEditor.Text.Replace(QuestionPlaceholder, "", StringComparison.Ordinal) : "";
            }

            UpdateDocumentsInDraft();
        }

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

            if (mode == ReplyMode.Question)
            {
                FocusQuestion();
            }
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
            if (rbConfirmByPhone.Checked)
            {
                if (!_phoneAlternatives.Contains(date)) _phoneAlternatives.Add(date);
                RefreshActionTiles();
                return;
            }

            string suggestion = "- " + date;
            List<string> lines = txtTopEditor.Text.ReplaceLineEndings("\r\n").Split("\r\n").ToList();
            if (lines.Contains(suggestion))
            {
                return;
            }

            int heading = lines.IndexOf(AlternativeDatesHeading);
            if (heading >= 0)
            {
                int insertAt = heading + 1;
                while (insertAt < lines.Count && lines[insertAt].StartsWith("- ", StringComparison.Ordinal))
                {
                    insertAt++;
                }
                lines.Insert(insertAt, suggestion);
            }
            else
            {
                int introduction = lines.IndexOf(RescheduleText);
                if (introduction >= 0)
                {
                    lines.InsertRange(introduction + 1, ["", AlternativeDatesHeading, suggestion]);
                }
                else
                {
                    int signature = lines.FindIndex(line => line.Equals("Mit freundlichen Grüßen", StringComparison.OrdinalIgnoreCase));
                    lines.InsertRange(signature >= 0 ? signature : lines.Count, ["", AlternativeDatesHeading, suggestion, ""]);
                }
            }

            txtTopEditor.Text = string.Join("\r\n", lines);
        }

        private void FocusQuestion()
        {
            txtTopEditor.Focus();
            int start = txtTopEditor.Text.IndexOf(QuestionPlaceholder, StringComparison.Ordinal);
            if (start >= 0)
            {
                txtTopEditor.Select(start, QuestionPlaceholder.Length);
                txtTopEditor.ScrollToCaret();
            }

            txtTopEditor.BackColor = Color.FromArgb(255, 247, 197);
            _questionFlashTimer.Stop();
            _questionFlashTimer.Start();
        }

        private void ClearQuestionFlash()
        {
            _questionFlashTimer.Stop();
            txtTopEditor.ResetBackColor();
        }

        private bool QuestionIsMissing()
        {
            string body = txtTopEditor.Text;
            if (body.Contains(QuestionPlaceholder, StringComparison.Ordinal))
            {
                return true;
            }

            if (_documentParagraph.Length > 0)
            {
                body = body.Replace(_documentParagraph, "", StringComparison.Ordinal);
            }

            return body.Where(character => !char.IsWhiteSpace(character))
                .SequenceEqual(_emptyQuestionDraft.Where(character => !char.IsWhiteSpace(character)));
        }

        private void ShowReplyFields(bool mailMode)
        {
            bool showOriginal = mailMode && _incomingMail != null;
            subjectRow.Visible = mailMode;
            txtOriginalMail.Visible = showOriginal;
            replyLayout.RowStyles[1].Height = mailMode ? 30 : 0;
            replyLayout.RowStyles[4].Height = showOriginal ? 35 : 0;
            SetAttachmentListVisibility(mailMode);
        }

        private void AppointmentDateChanged()
        {
            if (_changingTask || _rows.Count == 0)
            {
                return;
            }

            _dateCheckAcknowledged = false;
            if (!rbConfirmByMail.Checked || _replyMode != ReplyMode.Confirm)
            {
                return;
            }

            string newDate = dtpAppointment.Value.ToString("dd.MM.yyyy HH:mm");
            txtTopEditor.Text = txtTopEditor.Text.Replace(_draftAppointmentDate, newDate, StringComparison.Ordinal);
            txtReplySubject.Text = txtReplySubject.Text.Replace(_draftAppointmentDate, newDate, StringComparison.Ordinal);
            _draftAppointmentDate = newDate;
            RefreshActionTiles();
        }

        private void ChooseDocuments()
        {
            using DocumentSelectionForm dialog = new(AppointmentColor, _attachments, _settingsStore.Load());
            if (ShowTaskSideDialog(dialog, contactHistoryCard) != DialogResult.OK)
            {
                return;
            }

            List<string> selected = dialog.Files.Select(file => file.Path).ToList();
            if (_attachments.SequenceEqual(selected, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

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
            string body = txtTopEditor.Text.ReplaceLineEndings("\r\n");
            if (_documentParagraph.Length > 0)
            {
                int previous = body.LastIndexOf(_documentParagraph, StringComparison.Ordinal);
                if (previous >= 0)
                {
                    body = body.Remove(previous, _documentParagraph.Length);
                }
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

            txtTopEditor.Text = body;
            RefreshAttachmentList();
            RefreshActionTiles();
        }

        private void RefreshAttachmentList()
        {
            attachmentList.SuspendLayout();
            foreach (Control control in attachmentList.Controls.Cast<Control>().ToArray())
            {
                control.Dispose();
            }

            attachmentList.RowCount = _attachments.Count;
            for (int index = 0; index < _attachments.Count; index++)
            {
                string path = _attachments[index];
                string fileName = Path.GetFileName(path);
                Label name = new()
                {
                    Text = fileName, Dock = DockStyle.Fill, Margin = Padding.Empty,
                    AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft
                };
                Button remove = new()
                {
                    Text = "Entfernen", AutoSize = true, Margin = new Padding(6, 0, 0, 0), AccessibleName = $"{fileName} entfernen"
                };
                remove.Click += (_, _) =>
                {
                    _attachments.Remove(path);
                    UpdateDocumentsInDraft();
                };
                attachmentList.Controls.Add(name, 0, index);
                attachmentList.Controls.Add(remove, 1, index);
            }

            attachmentList.ResumeLayout();
            SetAttachmentListVisibility(rbConfirmByMail.Checked);
        }

        private void SetAttachmentListVisibility(bool mailMode)
        {
            int visibleRows = mailMode ? Math.Min(_attachments.Count, 3) : 0;
            attachmentPanel.Visible = visibleRows > 0;
            replyLayout.RowStyles[3].Height = visibleRows * 30;
        }

        private static string BuildPhoneConfirmationNotes(TaskPracticeRow row)
        {
            List<string> parts = new();

            if (!string.IsNullOrWhiteSpace(row.Practice?.Notizen))
            {
                parts.Add("Gespeicherte Praxisnotizen:\r\n" + row.Practice.Notizen);
            }

            if (!string.IsNullOrWhiteSpace(row.Task.Notes))
            {
                parts.Add("Aufgabennotizen:\r\n" + row.Task.Notes);
            }

            return parts.Count == 0
                ? ""
                : string.Join("\r\n\r\n", parts);
        }

        private void BuildActionTiles(string[] labels, bool mailMode = false)
        {
            ClearActionTiles();
            actionTilePanel.RowCount = 3;
            actionTilePanel.RowStyles.Clear();
            if (mailMode)
            {
                actionTilePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 32));
                actionTilePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
                actionTilePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
            }
            else
            {
                actionTilePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
                actionTilePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
                actionTilePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
            }

            for (int index = 0; index < labels.Length; index++)
            {
                Button button = CreateActionTile(labels[index]);
                _actionButtons.Add(button);
                AddTaskTile(actionTilePanel, button, index % 4, index / 4);
            }

            AddTaskTile(actionTilePanel, alternativeDatePanel, 0, 2, columnSpan: 3);
            if (!mailMode)
            {
                AddTaskTile(actionTilePanel, _phoneAlternativePreview, 0, 1, columnSpan: 4);
            }
            Button primary = CreateActionTile(mailMode ? SendAction : PhoneContinueAction);
            _actionButtons.Add(primary);
            AddTaskTile(actionTilePanel, primary, 3, 2);

            RefreshActionTiles();
        }

        private void ClearActionTiles()
        {
            if (actionTilePanel == null)
            {
                return;
            }

            foreach (Button button in _actionButtons)
            {
                button.Dispose();
            }

            _actionButtons.Clear();
            alternativeDatePanel.Visible = false;
            actionTilePanel.Controls.Remove(alternativeDatePanel);
            _phoneAlternativePreview.Visible = false;
            actionTilePanel.Controls.Remove(_phoneAlternativePreview);
            _tileFlashTimer.Stop();
        }

        private Button CreateActionTile(string text)
        {
            Button button = new()
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                Cursor = Cursors.Hand
            };

            button.FlatAppearance.BorderColor = Color.FromArgb(205, 205, 205);
            button.FlatAppearance.BorderSize = 1;

            switch (text)
            {
                case SendAction:
                    button.Click += async (_, _) => await SendMailReplyAsync(button);
                    break;
                case PhoneConfirmAction:
                    button.Click += (_, _) => OpenPhoneGuide(ReplyMode.Confirm);
                    break;
                case PhoneDeclineAction:
                    button.Click += (_, _) => OpenPhoneGuide(ReplyMode.Decline);
                    break;
                case PhoneQuestionAction:
                    button.Click += (_, _) => ChoosePhoneQuestions();
                    break;
                case PhoneContinueAction:
                    button.Click += (_, _) => OpenPhoneGuide(ReplyMode.Reschedule);
                    break;
                case DateCheckedAction:
                    button.Click += (_, _) =>
                    {
                        _dateCheckAcknowledged = true;
                        RefreshActionTiles();
                    };
                    break;
                case CalendarExportAction:
                    button.Click += (_, _) =>
                    {
                        _calendarExportRequested = !_calendarExportRequested;
                        RefreshActionTiles();
                    };
                    break;
                case AddDocumentsAction:
                    button.Click += (_, _) => ChooseDocuments();
                    break;
                case NoDocumentsAction:
                    button.Click += (_, _) => ChooseNoDocuments();
                    break;
                case RescheduleAction:
                    button.Click += (_, _) =>
                    {
                        if (rbConfirmByPhone.Checked)
                        {
                            _phoneRescheduleSelected = true;
                            RefreshActionTiles();
                            dtpAlternativeDate.Focus();
                        }
                        else
                        {
                            ChooseReplyMode(ReplyMode.Reschedule);
                        }
                    };
                    break;
                case QuestionAction:
                    button.Click += (_, _) => ChooseReplyMode(ReplyMode.Question);
                    break;
                case DeclineAction:
                    button.Click += (_, _) => ChooseReplyMode(ReplyMode.Decline);
                    break;
                case ResetAction:
                    button.Click += (_, _) => ResetMailReply();
                    break;
            }

            return button;
        }

        private bool MissingDocumentChoice => _replyMode == ReplyMode.Confirm && _sentConfirmation == null &&
            _documentsRequired && _attachments.Count == 0 && !_noDocuments;

        private void RefreshActionTiles()
        {
            bool phone = rbConfirmByPhone.Checked;
            bool showPhoneDates = phone && _phoneRescheduleSelected;
            alternativeDatePanel.Visible = phone ? showPhoneDates : _replyMode == ReplyMode.Reschedule;
            _phoneAlternativePreview.Visible = showPhoneDates;
            if (showPhoneDates)
            {
                _phoneAlternativePreview.Text = _phoneAlternatives.Count > 0
                    ? string.Join("\r\n", _phoneAlternatives)
                    : "Mindestens einen Ausweichtermin mit + hinzufügen.";
            }
            foreach (Button button in _actionButtons)
            {
                bool selected = button.Text switch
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
                bool blocked = button.Text == SendAction && MissingDocumentChoice;
                button.BackColor = selected ? SelectedActionColor : blocked ? SystemColors.Control : Color.White;
                button.ForeColor = blocked ? SystemColors.GrayText : SystemColors.ControlText;
                button.FlatAppearance.BorderColor = selected ? Color.FromArgb(48, 112, 190) : Color.FromArgb(205, 205, 205);
                button.Font = selected ? _selectedActionFont : SystemFonts.DefaultFont;
                if (button.Text == SendAction)
                {
                    button.AccessibleDescription = blocked ? "Versand gesperrt. Bitte Unterlagen auswählen oder keine Unterlagen angeben." : "";
                }

                button.Enabled = _sentConfirmation == null
                    ? phone || _replyMode == ReplyMode.Confirm || button.Text is not (DateCheckedAction or CalendarExportAction)
                    : button.Text == SendAction || (button.Text == CalendarExportAction && _sentConfirmation.AppointmentCalendarExportPending);
                if (button.Text == PhoneContinueAction)
                {
                    button.Visible = showPhoneDates;
                    button.Enabled = _phoneAlternatives.Count > 0;
                }
            }
        }

        private void FlashMissingSteps()
        {
            RefreshActionTiles();
            foreach (Button button in _actionButtons)
            {
                if ((button.Text == DateCheckedAction && !_dateCheckAcknowledged) ||
                    ((button.Text is AddDocumentsAction or NoDocumentsAction) && MissingDocumentChoice))
                {
                    button.BackColor = Color.FromArgb(255, 231, 141);
                }
            }

            _tileFlashTimer.Stop();
            _tileFlashTimer.Start();
        }

        private async Task SendMailReplyAsync(Button button)
        {
            if (_sending || _rows.Count == 0 || !CanWorkOnTask(_rows[_currentIndex].Task))
            {
                return;
            }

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
            void PreventClose(object? sender, FormClosingEventArgs args) => args.Cancel = true;
            FormClosing += PreventClose;
            ContentPanel.Enabled = false;
            BottomActionPanel.Enabled = false;
            button.Text = "Sende …";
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
                MessageBox.Show(this, detail, "Bearbeitung konnte nicht abgeschlossen werden",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                FormClosing -= PreventClose;
                _sending = false;
                ContentPanel.Enabled = true;
                BottomActionPanel.Enabled = true;
                if (!button.IsDisposed) button.Text = SendAction;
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
            if (receipt != null && _unsavedConfirmations.ContainsKey(receiptId))
            {
                SaveSentConfirmation(receipt);
            }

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
                _mailHistoryStore.RecordSentMail(practice, reply, mailType, DateTime.Now,
                    queuedEntry: receipt, attachmentPaths: _attachments);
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
            if (calendar != null)
                _mailHistoryStore.RecordSentMail(null, calendar, "Kalenderexport", DateTime.Now);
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
            {
                throw new InvalidOperationException("Für diese Praxis ist keine gültige E-Mail-Adresse gespeichert.");
            }

            string subject = txtReplySubject.Text.Trim();
            string body = txtTopEditor.Text.Trim();
            if (subject.Length == 0 || body.Length == 0)
            {
                throw new InvalidOperationException("Bitte ergänze Betreff und Antworttext.");
            }

            if (_incomingMail != null)
            {
                body += "\r\n\r\n" + txtOriginalMail.Text.TrimEnd();
            }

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
            {
                throw new InvalidOperationException("Trage zuerst unter Einstellungen → Mail bei „Kalenderexport an“ eine E-Mail-Adresse ein.");
            }

            string uid = string.IsNullOrWhiteSpace(row.Task.CalendarUid)
                ? $"{row.Task.Id}@therapieterminplaner" : row.Task.CalendarUid;
            string location = string.Join(", ", new[] { row.Practice?.Strasse, FormatLocation(row.Practice) }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            return AppointmentCalendarMail.Create(settings, recipient, uid, appointment, DefaultAppointmentDurationMinutes,
                GetPracticeName(row), location);
        }

        private void CreateOrUpdateAppointmentTask(TaskPracticeRow row)
        {
            DateTime appointmentAt = dtpAppointment.Value;

            PracticeTask appointmentTask = new()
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
            };

            _taskStore.AddIfNoOpenTask(appointmentTask);
        }

        private void CompleteCurrentConfirmationTask(TaskPracticeRow row)
        {
            _taskStore.DeleteTask(row.Task.Id);
        }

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
                if (_replyMode != ReplyMode.Question && practice.Status == "Termin möglich")
                {
                    practice.Status = "Antwort erhalten";
                }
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
            if (row.Practice == null)
            {
                return;
            }

            row.Practice.Status = "Termin möglich";
            row.Practice.WartezeitOderTermin = dtpAppointment.Value.ToString("dd.MM.yyyy HH:mm");
            row.Practice.NaechsteAktion = "Termin wahrnehmen";
            row.Practice.WiedervorlageAm = dtpAppointment.Value.ToString("dd.MM.yyyy");

            string note = rbConfirmByMail.Checked
                ? "Terminbestätigung per Mail gesendet."
                : "Termin telefonisch bestätigt.";

            if (rbConfirmByPhone.Checked)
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

        private void MoveTo(int index)
        {
            if (_rows.Count == 0)
            {
                return;
            }

            int nextIndex = Math.Clamp(index, 0, _rows.Count - 1);
            if (nextIndex != _currentIndex)
            {
                _currentIndex = nextIndex;
                ShowCurrentTask();
            }
        }

        private void MoveToRandomTask()
        {
            if (_rows.Count <= 1)
            {
                return;
            }

            int nextIndex;
            do
            {
                nextIndex = _random.Next(_rows.Count);
            }
            while (nextIndex == _currentIndex);

            MoveTo(nextIndex);
        }

        private void AppointmentConfirmationTaskForm_KeyDown(object? sender, KeyEventArgs e)
        {
            if (ActiveControl is TextBoxBase || _contactHistory.ContainsFocus)
            {
                return;
            }

            if (e.KeyCode == Keys.Left)
            {
                MoveTo(_currentIndex - 1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right)
            {
                MoveTo(_currentIndex + 1);
                e.Handled = true;
            }
        }

        private static Button CreateNavButton(string text)
        {
            Button button = new()
            {
                Text = text,
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                Cursor = Cursors.Hand
            };

            button.FlatAppearance.BorderColor = Color.FromArgb(205, 205, 205);
            return button;
        }

        private DateTime GetInitialAppointmentDate(TaskPracticeRow row)
        {
            if (row.Task.Type == PracticeTaskTypes.ConfirmAppointment &&
                DateTime.TryParse(row.Practice?.WartezeitOderTermin, System.Globalization.CultureInfo.GetCultureInfo("de-DE"),
                    System.Globalization.DateTimeStyles.None, out DateTime offered))
            {
                return offered;
            }

            if (row.Task.DueAt.HasValue)
            {
                return row.Task.DueAt.Value;
            }

            if (DateTime.TryParse(row.Practice?.WartezeitOderTermin, out DateTime parsedDate))
            {
                return parsedDate;
            }

            return DateTime.Today;
        }

        private static bool IsAppointmentTask(PracticeTask task)
        {
            return string.Equals(task.Type, PracticeTaskTypes.ConfirmAppointment, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(task.Type, PracticeTaskTypes.CalendarExport, StringComparison.OrdinalIgnoreCase);
        }

        private string ReplacePlaceholders(string template, TaskPracticeRow row, string ownName)
        {
            PracticeEntry? practice = row.Practice;
            string appointmentText = dtpAppointment?.Value.ToString("dd.MM.yyyy HH:mm") ??
                row.Task.DueAt?.ToString("dd.MM.yyyy HH:mm") ??
                DateTime.Today.ToString("dd.MM.yyyy");
            string waitingTimeText = ExtractWaitingTimeText(practice?.WartezeitOderTermin ?? "");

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

        private static string ExtractWaitingTimeText(string value)
        {
            return value.Contains("Wartezeit", StringComparison.OrdinalIgnoreCase) ? value : "";
        }

        private static string AppendNote(string existingNotes, string note, DateTime? at = null)
        {
            string stamp = (at ?? DateTime.Now).ToString("dd.MM.yyyy HH:mm");

            if (string.IsNullOrWhiteSpace(existingNotes))
            {
                return $"{stamp}: {note}";
            }

            return existingNotes.Trim() + "\r\n" + $"{stamp}: {note}";
        }

        private static string GetPracticeName(TaskPracticeRow row)
        {
            if (!string.IsNullOrWhiteSpace(row.Practice?.Name))
            {
                return row.Practice.Name;
            }

            return row.Task.PracticeName;
        }

        private static string FormatLocation(PracticeEntry? practice)
        {
            if (practice == null)
            {
                return "";
            }

            return string.Join(" ", new[] { practice.PLZ, practice.Ort }.Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        private static string FormatEmpty(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? "-" : value;
        }

        private enum ReplyMode
        {
            Confirm,
            Reschedule,
            Question,
            Decline
        }

        private sealed record TaskPracticeRow(PracticeTask Task, PracticeEntry? Practice);
    }
}
