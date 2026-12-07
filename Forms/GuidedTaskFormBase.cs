namespace TherapieTerminPlaner
{
    public abstract class GuidedTaskFormBase : TaskWorkFormBase
    {
        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly string[] _taskTypes;
        private readonly string[] _actionTiles;
        private readonly Color _accentColor;
        private readonly PracticeContactHistoryControl? _contactHistory;
        private Control? _contactHistoryCard;
        private readonly bool _showTaskMetadata;
        private readonly Random _random = new();
        private readonly List<TaskPracticeRow> _rows = new();
        private readonly List<Button> _tileButtons = new();

        private Label lblPosition = null!;
        private Button btnPrevious = null!;
        private Button btnRandom = null!;
        private Button btnNext = null!;
        private Label lblPracticeName = null!;
        private Label lblPracticeDetails = null!;
        private Label lblTaskTitle = null!;
        private Label lblTaskDetails = null!;
        private TextBox txtNotes = null!;
        private TableLayoutPanel tilePanel = null!;

        private int _currentIndex;

        protected PracticeTask? CurrentTask => _rows.Count > 0 ? _rows[_currentIndex].Task : null;
        protected PracticeEntry? CurrentPractice => _rows.Count > 0 ? _rows[_currentIndex].Practice : null;
        protected IReadOnlyList<Button> ActionButtons => _tileButtons;
        protected TableLayoutPanel ActionTiles => tilePanel;
        protected TextBox ActionEditor => txtNotes;
        protected event EventHandler? CurrentTaskChanging;
        protected event EventHandler? CurrentTaskChanged;

        protected GuidedTaskFormBase(
            string title,
            Color accentColor,
            string[] taskTypes,
            string[] actionTiles,
            bool showContactHistory = false,
            string? initialTaskId = null,
            float taskCardHeightPercent = 42f,
            bool showTaskMetadata = true,
            int? actionRowHeight = null)
            : base(title, initialTaskId)
        {
            _accentColor = accentColor;
            _taskTypes = taskTypes;
            _actionTiles = actionTiles;
            _showTaskMetadata = showTaskMetadata;

            Size = new Size(1120, 840);
            MinimumSize = new Size(980, 740);
            if (showContactHistory)
            {
                ConfigureWideTaskWindow(840, 740);
                _contactHistory = new PracticeContactHistoryControl();
                Shown += (_, _) => _contactHistory.FocusLatest();
            }
            KeyPreview = true;

            InitializeGuidedUi(title, taskCardHeightPercent, actionRowHeight);
            LoadData();

            KeyDown += GuidedTaskFormBase_KeyDown;
        }

        private void InitializeGuidedUi(string title, float taskCardHeightPercent, int? actionRowHeight)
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

            TableLayoutPanel cards = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = _contactHistory == null ? 2 : 3,
                RowCount = 2,
                Margin = Padding.Empty
            };

            if (_contactHistory == null)
            {
                cards.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 390));
                cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            }
            else
            {
                cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
                cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 41));
                cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
            }
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, taskCardHeightPercent));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100f - taskCardHeightPercent));

            Control contactCard = BuildContactCard();
            cards.Controls.Add(contactCard, 0, 0);
            cards.SetRowSpan(contactCard, 2);
            cards.Controls.Add(BuildTaskCard(title), 1, 0);
            cards.Controls.Add(BuildActionCard(actionRowHeight), 1, 1);
            if (_contactHistory != null)
            {
                _contactHistoryCard = CreateTaskCard("Kontaktverlauf", _accentColor, _contactHistory, emphasized: true);
                _contactHistoryCard.Margin = new Padding(TaskSectionGap, 0, 0, 0);
                cards.Controls.Add(_contactHistoryCard, 2, 0);
                cards.SetRowSpan(_contactHistoryCard, 2);
            }

            root.Controls.Add(cards, 0, 1);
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

            btnPrevious = CreateNavButton(_contactHistory == null ? "<" : "Zurück");
            btnRandom = CreateNavButton("Zufall");
            btnNext = CreateNavButton(_contactHistory == null ? ">" : "Weiter");

            btnPrevious.Click += (_, _) => MoveTo(_currentIndex - 1);
            btnRandom.Click += (_, _) => MoveToRandomTask();
            btnNext.Click += (_, _) => MoveTo(_currentIndex + 1);

            return CreateTaskNavigationCard(btnPrevious, lblPosition, btnRandom, btnNext, _contactHistory != null,
                _accentColor, Color.FromArgb(255, 247, 237));
        }

        private Control BuildContactCard()
        {
            TableLayoutPanel content = new()
            {
                ColumnCount = 1,
                RowCount = 3
            };

            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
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
            content.Controls.Add(CreatePracticeTaskLinks(_accentColor), 0, 2);

            Control card = CreateTaskCard("Kontakt", _accentColor, content, emphasized: true);
            card.Margin = new Padding(0, 0, TaskSectionGap, 0);
            return card;
        }

        private Control BuildTaskCard(string title)
        {
            TableLayoutPanel content = new()
            {
                ColumnCount = 1,
                RowCount = 2
            };

            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            lblTaskTitle = new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 14f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            lblTaskDetails = new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.TopLeft
            };

            content.Controls.Add(lblTaskTitle, 0, 0);
            content.Controls.Add(lblTaskDetails, 0, 1);

            Control card = CreateTaskCard(title, _accentColor, content, emphasized: true);
            card.Margin = new Padding(0, 0, 0, TaskSectionGap);
            return card;
        }

        private Control BuildActionCard(int? actionRowHeight)
        {
            TableLayoutPanel content = new()
            {
                ColumnCount = 1,
                RowCount = 2
            };

            const int columns = 4;
            int rows = Math.Max(2, (_actionTiles.Length + columns - 1) / columns);
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, rows * (actionRowHeight ?? 63)));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            tilePanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                ColumnCount = columns,
                RowCount = rows
            };

            for (int column = 0; column < columns; column++)
            {
                tilePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
            }

            for (int row = 0; row < rows; row++)
            {
                tilePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));
            }

            for (int index = 0; index < _actionTiles.Length; index++)
            {
                if (string.IsNullOrEmpty(_actionTiles[index])) continue;
                Button button = CreateActionTile(_actionTiles[index]);
                _tileButtons.Add(button);
                AddTaskTile(tilePanel, button, index % columns, index / columns);
            }

            txtNotes = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, TaskSectionGap, 0, 0),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true
            };

            content.Controls.Add(tilePanel, 0, 0);
            content.Controls.Add(txtNotes, 0, 1);

            return CreateTaskCard("Aufgabe bearbeiten", Color.FromArgb(210, 214, 220), content);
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
            button.Click += (_, _) => SelectAction(text);
            return button;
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

        protected DialogResult ShowOverContactHistory(Form form) =>
            ShowTaskSideDialog(form, _contactHistoryCard ?? throw new InvalidOperationException("Der Kontaktverlauf fehlt."));

        protected void LoadData()
        {
            Dictionary<string, PracticeEntry> practicesById = _practiceDataStore
                .LoadPractices()
                .ToDictionary(practice => practice.Id, StringComparer.OrdinalIgnoreCase);

            _rows.Clear();
            _rows.AddRange(LoadTasksForWorkList(_taskStore, task => task.IsActionableOn(DateTime.Today))
                .Where(task => _taskTypes.Contains(task.Type, StringComparer.OrdinalIgnoreCase))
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
            CurrentTaskChanging?.Invoke(this, EventArgs.Empty);
            bool hasRows = _rows.Count > 0;
            btnPrevious.Enabled = hasRows && _currentIndex > 0;
            btnNext.Enabled = hasRows && _currentIndex < _rows.Count - 1;
            btnRandom.Enabled = hasRows && _rows.Count > 1;

            if (!hasRows)
            {
                lblPosition.Text = "0 von 0";
                lblPracticeName.Text = "Keine fällige Aufgabe";
                lblPracticeDetails.Text = "Für diese Aufgabenart ist aktuell nichts fällig.";
                lblTaskTitle.Text = "";
                lblTaskDetails.Text = "";
                txtNotes.Clear();
                tilePanel.Enabled = false;
                ShowPracticeTasks(null);
                _contactHistory?.SetPractice(null);
                SelectAction("");
                CurrentTaskChanged?.Invoke(this, EventArgs.Empty);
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
                $"Website: {FormatEmpty(practice?.Website)}";

            lblTaskTitle.Text = row.Task.Title;
            lblTaskDetails.Text = _showTaskMetadata
                ? $"{row.Task.Description}\r\n\r\n" +
                  $"Fällig: {row.Task.DueDateText}\r\n" +
                  $"Kanal: {FormatEmpty(row.Task.Channel)}\r\n" +
                  $"Quelle: {FormatEmpty(row.Task.Source)}\r\n" +
                  $"Priorität: {row.Task.PriorityComputed}"
                : row.Task.Description;

            txtNotes.Text = row.Task.Notes;
            tilePanel.Enabled = CanWorkOnTask(row.Task);
            txtNotes.ReadOnly = !tilePanel.Enabled;
            ShowPracticeTasks(row.Task, practice);
            _contactHistory?.SetPractice(practice);
            SelectAction("");
            CurrentTaskChanged?.Invoke(this, EventArgs.Empty);
        }

        private void MoveTo(int index)
        {
            if (_rows.Count == 0)
            {
                return;
            }

            _currentIndex = Math.Clamp(index, 0, _rows.Count - 1);
            ShowCurrentTask();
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

        private void GuidedTaskFormBase_KeyDown(object? sender, KeyEventArgs e)
        {
            if (!ContentPanel.Enabled || ActiveControl is TextBoxBase or DateTimePicker or ComboBox || _contactHistory?.ContainsFocus == true)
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

        protected void SelectAction(string action) => SelectActions(action);

        protected void SelectActions(params string[] actions)
        {
            foreach (Button button in _tileButtons)
            {
                bool selected = actions.Contains(button.Text, StringComparer.OrdinalIgnoreCase);
                button.BackColor = selected ? Color.FromArgb(219, 236, 255) : Color.White;
                button.FlatAppearance.BorderColor = selected ? Color.FromArgb(48, 112, 190) : Color.FromArgb(205, 205, 205);
                button.Font = new Font(SystemFonts.DefaultFont, selected ? FontStyle.Bold : FontStyle.Regular);
            }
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

        private sealed record TaskPracticeRow(PracticeTask Task, PracticeEntry? Practice);
    }
}
