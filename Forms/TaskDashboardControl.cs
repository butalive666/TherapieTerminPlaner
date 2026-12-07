using System.ComponentModel;

namespace TherapieTerminPlaner
{
    public class TaskDashboardControl : UserControl
    {
        private readonly PracticeTaskStore _taskStore = new();
        private readonly BindingList<PracticeTask> _tasks = new();
        private DataGridView dgvTasks = null!;
        private Label lblStatus = null!;
        private Button btnClearTasks = null!;

        public event EventHandler? TasksChanged;
        internal event Action<PracticeTask>? TaskOpened;

        internal void ShowClearListButton(bool visible) => btnClearTasks.Visible = visible;

        public TaskDashboardControl()
        {
            InitializeComponent();
            InitializeGrid();
            LoadTasks();
        }

        public void LoadTasks()
        {
            _tasks.Clear();

            foreach (PracticeTask task in _taskStore.LoadOpenTasks())
            {
                _tasks.Add(task);
            }

            lblStatus.Text = $"{_tasks.Count} offene Aufgaben.";
        }

        private void InitializeComponent()
        {
            Dock = DockStyle.Fill;

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

            FlowLayoutPanel toolbar = new()
            {
                Dock = DockStyle.Fill,
                WrapContents = false
            };

            Button btnRefresh = new()
            {
                Text = "Aktualisieren",
                Width = 115,
                Height = 30,
                Margin = new Padding(0, 2, 8, 0)
            };

            btnClearTasks = new Button
            {
                Text = "Liste leeren",
                Visible = false,
                Width = 110,
                Height = 30,
                Margin = new Padding(0, 2, 8, 0)
            };

            btnRefresh.Click += (_, _) => LoadTasks();
            btnClearTasks.Click += btnClearTasks_Click;
            toolbar.Controls.Add(btnRefresh);
            toolbar.Controls.Add(btnClearTasks);

            dgvTasks = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoGenerateColumns = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = SystemColors.Window
            };

            dgvTasks.CellFormatting += dgvTasks_CellFormatting;
            dgvTasks.CellMouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left && e.ColumnIndex >= 0 && e.RowIndex >= 0)
                    OpenTask(dgvTasks.Rows[e.RowIndex]);
            };
            dgvTasks.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                OpenTask(dgvTasks.CurrentRow);
            };

            lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            root.Controls.Add(toolbar, 0, 0);
            root.Controls.Add(dgvTasks, 0, 1);
            root.Controls.Add(lblStatus, 0, 2);
            Controls.Add(root);
        }

        private void InitializeGrid()
        {
            dgvTasks.Columns.Clear();
            AddTextColumn(nameof(PracticeTask.PriorityComputed), "Priorität", 70);
            AddTextColumn(nameof(PracticeTask.DueDateText), "Fällig", 90);
            AddTextColumn(nameof(PracticeTask.Title), "Aufgabe", 190);
            AddTextColumn(nameof(PracticeTask.PracticeName), "Praxis", 220);
            AddTextColumn(nameof(PracticeTask.Channel), "Kanal", 95);
            AddTextColumn(nameof(PracticeTask.AutomationText), "Art", 120);
            AddTextColumn(nameof(PracticeTask.Description), "Beschreibung", 340);
            AddTextColumn(nameof(PracticeTask.Status), "Status", 90);

            dgvTasks.DataSource = _tasks;
        }

        private void OpenTask(DataGridViewRow? row)
        {
            if (row?.DataBoundItem is PracticeTask task) TaskOpened?.Invoke(task);
        }

        private void AddTextColumn(string propertyName, string headerText, int width)
        {
            dgvTasks.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = propertyName,
                HeaderText = headerText,
                Width = width,
                ReadOnly = true
            });
        }

        private void dgvTasks_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 ||
                e.ColumnIndex < 0 ||
                dgvTasks.Columns[e.ColumnIndex].DataPropertyName != nameof(PracticeTask.PriorityComputed) ||
                dgvTasks.Rows[e.RowIndex].DataBoundItem is not PracticeTask task)
            {
                return;
            }

            DataGridViewCellStyle cellStyle = e.CellStyle ?? new DataGridViewCellStyle();
            e.CellStyle = cellStyle;
            cellStyle.BackColor = GetTaskColor(task);
            cellStyle.ForeColor = GetReadableTextColor(cellStyle.BackColor);
            cellStyle.SelectionBackColor = cellStyle.BackColor;
            cellStyle.SelectionForeColor = cellStyle.ForeColor;
            cellStyle.Font = new Font(dgvTasks.Font, FontStyle.Bold);
        }

        private void btnClearTasks_Click(object? sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show(
                "Sollen wirklich alle Aufgaben aus der Datenbank gelöscht werden?\r\n\r\nDas ist zum Debuggen gedacht und kann nicht rückgängig gemacht werden.",
                "Aufgabenliste leeren",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (result != DialogResult.Yes)
            {
                return;
            }

            int deleted = _taskStore.ClearAllTasks();
            LoadTasks();
            TasksChanged?.Invoke(this, EventArgs.Empty);

            MessageBox.Show(
                $"{deleted} Aufgabe(n) wurden gelöscht.",
                "Aufgabenliste geleert",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private static Color GetTaskColor(PracticeTask task)
        {
            return task.ColorKey switch
            {
                "Appointment" => Color.FromArgb(83, 176, 112),
                "Documents" => Color.FromArgb(156, 119, 210),
                "ReplyReview" => Color.FromArgb(238, 204, 92),
                "PhoneCallback" => Color.FromArgb(231, 126, 55),
                "MailFollowUp" => Color.FromArgb(79, 119, 196),
                "MailFirstContact" => Color.FromArgb(142, 182, 231),
                "PhoneFirstContact" => Color.FromArgb(244, 173, 104),
                "Research" => Color.FromArgb(174, 178, 184),
                _ => Color.FromArgb(160, 170, 180)
            };
        }

        private static Color GetReadableTextColor(Color background)
        {
            double luminance = (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) / 255;
            return luminance < 0.55 ? Color.White : Color.Black;
        }
    }
}
