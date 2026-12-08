using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    /// <summary>Geführte Aufgabenbearbeitung mit Navigation, Kontakt-, Aufgaben- und Aktionskarte (GuidedTaskFormBase).</summary>
    internal abstract class GuidedTaskWindowBase : TaskWorkWindowBase
    {
        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly string[] _taskTypes;
        private readonly string[] _actionTiles;
        private readonly Color _accentColor;
        private readonly PracticeContactHistoryView? _contactHistory;
        private Control? _contactHistoryCard;
        private readonly bool _showTaskMetadata;
        private readonly Random _random = new();
        private readonly List<TaskPracticeRow> _rows = new();
        private readonly List<Button> _tileButtons = new();

        private TextBlock lblPosition = null!;
        private Button btnPrevious = null!;
        private Button btnRandom = null!;
        private Button btnNext = null!;
        private TextBlock lblPracticeName = null!;
        private TextBlock lblPracticeDetails = null!;
        private TextBlock lblTaskTitle = null!;
        private TextBlock lblTaskDetails = null!;
        private TextBox txtNotes = null!;
        private Grid tilePanel = null!;

        private int _currentIndex;


        protected PracticeTask? CurrentTask => _rows.Count > 0 ? _rows[_currentIndex].Task : null;
        protected PracticeEntry? CurrentPractice => _rows.Count > 0 ? _rows[_currentIndex].Practice : null;
        protected IReadOnlyList<Button> ActionButtons => _tileButtons;
        protected TextBox ActionEditor => txtNotes;
        protected event EventHandler? CurrentTaskChanging;
        protected event EventHandler? CurrentTaskChanged;

        protected GuidedTaskWindowBase(string title, Color accentColor, string[] taskTypes, string[] actionTiles,
            bool showContactHistory = false, string? initialTaskId = null, double taskCardHeightPercent = 42,
            bool showTaskMetadata = true, int actionRowHeight = 63)
            : base(title, initialTaskId)
        {
            _accentColor = accentColor;
            _taskTypes = taskTypes;
            _actionTiles = actionTiles;
            _showTaskMetadata = showTaskMetadata;

            Width = 1120;
            Height = 840;
            MinWidth = 980;
            MinHeight = 740;
            if (showContactHistory)
            {
                ConfigureWideTaskWindow(840, 740);
                _contactHistory = new PracticeContactHistoryView();
                Opened += (_, _) => _contactHistory.FocusLatest();
            }

            InitializeGuidedUi(title, taskCardHeightPercent, actionRowHeight);
            LoadData();
            KeyDown += OnGuidedKeyDown;
        }

        private void InitializeGuidedUi(string title, double taskCardHeightPercent, int actionRowHeight)
        {
            Grid root = Ui.Grid("64,*");
            root.Add(BuildNavigationBar());

            string columns = _contactHistory == null ? "390,*" : "24*,41*,35*";
            Grid cards = Ui.Grid($"{taskCardHeightPercent.ToString(System.Globalization.CultureInfo.InvariantCulture)}*," +
                                 $"{(100 - taskCardHeightPercent).ToString(System.Globalization.CultureInfo.InvariantCulture)}*", columns);

            cards.Add(BuildContactCard(), 0, 0, 2);
            cards.Add(BuildTaskCard(title), 0, 1);
            cards.Add(BuildActionCard(actionRowHeight), 1, 1);
            if (_contactHistory != null)
            {
                _contactHistoryCard = CreateTaskCard("Kontaktverlauf", _accentColor, _contactHistory, emphasized: true);
                _contactHistoryCard.Margin = new Thickness(TaskSectionGap, 0, 0, 0);
                cards.Add(_contactHistoryCard, 0, 2, 2);
            }

            root.Add(cards, 1);
            ContentPanel.Children.Add(root);
        }

        private Control BuildNavigationBar()
        {
            lblPosition = Ui.Text(size: 20, bold: true, wrap: false);
            btnPrevious = CreateNavButton(_contactHistory == null ? "<" : "Zurück");
            btnRandom = CreateNavButton("Zufall");
            btnNext = CreateNavButton(_contactHistory == null ? ">" : "Weiter");
            btnPrevious.Click += (_, _) => MoveTo(_currentIndex - 1);
            btnRandom.Click += (_, _) => MoveToRandomTask();
            btnNext.Click += (_, _) => MoveTo(_currentIndex + 1);
            return Ui.TaskNavigationCard(btnPrevious, lblPosition, btnRandom, btnNext, _contactHistory != null,
                _accentColor, Ui.Rgb(255, 247, 237));
        }

        private static Button CreateNavButton(string text)
        {
            Button button = new() { Content = text, Cursor = new Cursor(StandardCursorType.Hand) };
            button.Classes.Add("tile");
            return button;
        }

        private Control BuildContactCard()
        {
            Grid content = Ui.Grid("60,150,*");
            lblPracticeName = Ui.Text(size: 20, bold: true, ellipsis: true);
            lblPracticeDetails = Ui.Text();
            lblPracticeDetails.VerticalAlignment = VerticalAlignment.Top;
            content.Add(lblPracticeName);
            content.Add(lblPracticeDetails, 1);
            content.Add(CreatePracticeTaskLinks(_accentColor), 2);
            Control card = CreateTaskCard("Kontakt", _accentColor, content, emphasized: true);
            card.Margin = new Thickness(0, 0, TaskSectionGap, 0);
            return card;
        }

        private Control BuildTaskCard(string title)
        {
            Grid content = Ui.Grid("42,*");
            lblTaskTitle = Ui.Text(size: 18, bold: true, ellipsis: true);
            lblTaskDetails = Ui.Text();
            lblTaskDetails.VerticalAlignment = VerticalAlignment.Top;
            content.Add(lblTaskTitle);
            content.Add(new ScrollViewer { Content = lblTaskDetails }, 1);
            Control card = CreateTaskCard(title, _accentColor, content, emphasized: true);
            card.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            return card;
        }

        private Control BuildActionCard(int rowHeight)
        {
            int rows = Math.Max(2, (_actionTiles.Length + 3) / 4);
            Grid content = Ui.Grid($"{rows * rowHeight},*");
            tilePanel = Ui.Grid(string.Join(",", Enumerable.Repeat("*", rows)), "*,*,*,*");
            for (int index = 0; index < _actionTiles.Length; index++)
            {
                if (string.IsNullOrEmpty(_actionTiles[index])) continue;
                string text = _actionTiles[index];
                Button button = Ui.Tile(text);
                button.Click += (_, _) => SelectAction(text);
                _tileButtons.Add(button);
                Ui.AddTaskTile(tilePanel, button, index % 4, index / 4);
            }

            txtNotes = Ui.MultiLineBox();
            txtNotes.NewLine = "\n";
            txtNotes.Margin = new Thickness(0, TaskSectionGap, 0, 0);
            content.Add(tilePanel);
            content.Add(txtNotes, 1);
            return CreateTaskCard("Aufgabe bearbeiten", Ui.Rgb(210, 214, 220), content);
        }

        protected void AddAppointmentProposalInputs(CalendarDatePicker date, ComboBox period, Button add)
        {
            Grid inputs = Ui.Grid("*", "46*,54*,36");
            date.Margin = new Thickness(0, 0, 6, 0);
            period.Margin = new Thickness(0, 0, 6, 0);
            inputs.Add(date);
            inputs.Add(period, 0, 1);
            inputs.Add(add, 0, 2);
            Ui.AddTaskTile(tilePanel, inputs, 0, 2, columnSpan: 3);
        }

        protected Task<DialogResult> ShowOverContactHistoryAsync(Window form) =>
            ShowTaskSideDialogAsync(form, _contactHistoryCard ?? throw new InvalidOperationException("Der Kontaktverlauf fehlt."));

        protected void LoadData()
        {
            Dictionary<string, PracticeEntry> practicesById = _practiceDataStore.LoadPractices()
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
            btnPrevious.IsEnabled = hasRows && _currentIndex > 0;
            btnNext.IsEnabled = hasRows && _currentIndex < _rows.Count - 1;
            btnRandom.IsEnabled = hasRows && _rows.Count > 1;

            if (!hasRows)
            {
                lblPosition.Text = "0 von 0";
                lblPracticeName.Text = "Keine fällige Aufgabe";
                lblPracticeDetails.Text = "Für diese Aufgabenart ist aktuell nichts fällig.";
                lblTaskTitle.Text = "";
                lblTaskDetails.Text = "";
                txtNotes.Text = "";
                tilePanel.IsEnabled = false;
                ShowPracticeTasks(null);
                _contactHistory?.SetPractice(null);
                SelectAction("");
                CurrentTaskChanged?.Invoke(this, EventArgs.Empty);
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];
            PracticeEntry? practice = row.Practice;
            lblPosition.Text = $"{_currentIndex + 1} von {_rows.Count}";
            lblPracticeName.Text = !string.IsNullOrWhiteSpace(practice?.Name) ? practice.Name : row.Task.PracticeName;
            lblPracticeDetails.Text =
                $"{practice?.Typ ?? ""}\n" +
                $"{practice?.Strasse ?? ""}\n" +
                $"{FormatLocation(practice)}\n" +
                $"Telefon: {Ui.FormatEmpty(practice?.Telefon)}\n" +
                $"E-Mail: {Ui.FormatEmpty(practice?.Email)}\n" +
                $"Website: {Ui.FormatEmpty(practice?.Website)}";

            lblTaskTitle.Text = row.Task.Title;
            lblTaskDetails.Text = _showTaskMetadata
                ? $"{row.Task.Description}\n\n" +
                  $"Fällig: {row.Task.DueDateText}\n" +
                  $"Kanal: {Ui.FormatEmpty(row.Task.Channel)}\n" +
                  $"Quelle: {Ui.FormatEmpty(row.Task.Source)}\n" +
                  $"Priorität: {row.Task.PriorityComputed}"
                : row.Task.Description;

            txtNotes.Text = row.Task.Notes;
            tilePanel.IsEnabled = CanWorkOnTask(row.Task);
            txtNotes.IsReadOnly = !tilePanel.IsEnabled;
            ShowPracticeTasks(row.Task, practice);
            _contactHistory?.SetPractice(practice);
            SelectAction("");
            CurrentTaskChanged?.Invoke(this, EventArgs.Empty);
        }

        private void MoveTo(int index)
        {
            if (_rows.Count == 0) return;
            _currentIndex = Math.Clamp(index, 0, _rows.Count - 1);
            ShowCurrentTask();
        }

        private void MoveToRandomTask()
        {
            if (_rows.Count <= 1) return;
            int nextIndex;
            do
            {
                nextIndex = _random.Next(_rows.Count);
            }
            while (nextIndex == _currentIndex);
            MoveTo(nextIndex);
        }

        private void OnGuidedKeyDown(object? sender, KeyEventArgs e)
        {
            if (!ContentPanel.IsEnabled || FocusManager?.GetFocusedElement() is TextBox or ComboBox or CalendarDatePicker ||
                _contactHistory?.IsKeyboardFocusWithin == true)
            {
                return;
            }

            if (e.Key == Key.Left)
            {
                MoveTo(_currentIndex - 1);
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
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
                Ui.SetTileSelected(button, actions.Contains(Ui.GetTileText(button), StringComparer.OrdinalIgnoreCase));
            }
        }

        private static string FormatLocation(PracticeEntry? practice) => practice == null
            ? ""
            : string.Join(" ", new[] { practice.PLZ, practice.Ort }.Where(part => !string.IsNullOrWhiteSpace(part)));

        private sealed record TaskPracticeRow(PracticeTask Task, PracticeEntry? Practice);
    }
}
