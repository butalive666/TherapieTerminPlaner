namespace TherapieTerminPlaner
{
    public class DashboardOverviewControl : UserControl
    {
        private const int SummaryCardWidth = 190;
        private const int SummaryCardHeight = 108;
        private const int SummaryCardGap = 10;
        private const int NextTaskCardWidth = SummaryCardWidth * 2 + SummaryCardGap;
        private const int NextTaskCardHeight = SummaryCardHeight * 2 + SummaryCardGap;

        private readonly PracticeTaskStore _taskStore = new();
        private Panel summaryPanel = null!;
        private Label lblOpenTotal = null!;
        private Label lblDueToday = null!;
        private Label lblOverdue = null!;
        private Label lblAutomated = null!;
        private Label lblManual = null!;

        public event EventHandler? TaskWorkChanged;

        internal int MissingSummaryHeight => Math.Max(0, summaryPanel.AutoScrollMinSize.Height - summaryPanel.ClientSize.Height);

        public DashboardOverviewControl()
        {
            InitializeComponent();
            LoadData();
        }

        public void LoadData()
        {
            List<PracticeTask> tasks = _taskStore.LoadOpenTasks();

            lblOpenTotal.Text = tasks.Count.ToString();
            lblDueToday.Text = tasks.Count(task => task.DueAt.HasValue && task.DueAt.Value.Date == DateTime.Today).ToString();
            lblOverdue.Text = tasks.Count(task => task.DueAt.HasValue && task.DueAt.Value.Date < DateTime.Today).ToString();
            lblAutomated.Text = tasks.Count(task => task.IsAutomated).ToString();
            lblManual.Text = tasks.Count(task => !task.IsAutomated).ToString();

            BuildSummary(tasks);
        }

        private void InitializeComponent()
        {
            Dock = DockStyle.Fill;

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            root.Controls.Add(BuildStatsPanel(), 0, 0);

            summaryPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(0, 0, 8, 0)
            };
            summaryPanel.Resize += (_, _) => LayoutSummaryCards();

            GroupBox summaryGroup = new()
            {
                Text = "Aufgabenübersicht",
                Dock = DockStyle.Fill,
                Padding = new Padding(10)
            };

            summaryGroup.Controls.Add(summaryPanel);
            root.Controls.Add(summaryGroup, 0, 1);
            Controls.Add(root);
        }

        private Control BuildStatsPanel()
        {
            TableLayoutPanel stats = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 5,
                RowCount = 1
            };

            for (int i = 0; i < 5; i++)
            {
                stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            }

            lblOpenTotal = new Label();
            lblDueToday = new Label();
            lblOverdue = new Label();
            lblAutomated = new Label();
            lblManual = new Label();

            stats.Controls.Add(CreateStatBlock("Offen", lblOpenTotal), 0, 0);
            stats.Controls.Add(CreateStatBlock("Heute", lblDueToday), 1, 0);
            stats.Controls.Add(CreateStatBlock("Überfällig", lblOverdue), 2, 0);
            stats.Controls.Add(CreateStatBlock("Automatisierbar", lblAutomated), 3, 0);
            stats.Controls.Add(CreateStatBlock("Manuell", lblManual), 4, 0);

            return stats;
        }

        private static Control CreateStatBlock(string title, Label valueLabel)
        {
            Panel panel = new()
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
                BackColor = Color.White,
                Margin = new Padding(0, 0, 8, 8)
            };

            Label titleLabel = new()
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 20,
                ForeColor = SystemColors.GrayText,
                TextAlign = ContentAlignment.MiddleLeft
            };

            valueLabel.Dock = DockStyle.Fill;
            valueLabel.Font = new Font(valueLabel.Font.FontFamily, 18f, FontStyle.Bold);
            valueLabel.TextAlign = ContentAlignment.MiddleLeft;

            panel.Controls.Add(valueLabel);
            panel.Controls.Add(titleLabel);
            return panel;
        }

        private void BuildSummary(List<PracticeTask> tasks)
        {
            summaryPanel.SuspendLayout();
            summaryPanel.Controls.Clear();

            summaryPanel.Controls.Add(CreateNextTaskCard(tasks));

            foreach (TaskSummaryDefinition definition in GetSummaryDefinitions())
            {
                List<PracticeTask> matchingTasks = tasks
                    .Where(task => definition.TaskTypes.Contains(task.Type, StringComparer.OrdinalIgnoreCase))
                    .ToList();

                bool waitingForPractice = definition.TaskTypes.Any(PracticeTaskTypes.IsWaitingForPractice);
                int active = waitingForPractice ? matchingTasks.Count : matchingTasks.Count(IsTaskActiveNow);
                int dueToday = tasks.Count(task =>
                    definition.TaskTypes.Contains(task.Type, StringComparer.OrdinalIgnoreCase) &&
                    task.IsActionableOn(DateTime.Today) && task.DueAt.HasValue &&
                    task.DueAt.Value.Date == DateTime.Today);
                int overdue = matchingTasks.Count(task =>
                    task.DueAt.HasValue &&
                    task.DueAt.Value.Date < DateTime.Today);
                int planned = matchingTasks.Count(task =>
                    !string.Equals(task.Status, PracticeTaskStatus.Waiting, StringComparison.OrdinalIgnoreCase) &&
                    !IsTaskActiveNow(task) &&
                    task.DueAt.HasValue &&
                    task.DueAt.Value.Date > DateTime.Today);
                int paused = matchingTasks.Count(task =>
                    string.Equals(task.Status, PracticeTaskStatus.Waiting, StringComparison.OrdinalIgnoreCase) &&
                    !task.IsActionableOn(DateTime.Today));

                summaryPanel.Controls.Add(CreateSummaryCard(definition, active, dueToday, overdue, planned, paused, waitingForPractice));
            }

            summaryPanel.ResumeLayout();
            LayoutSummaryCards();
        }

        private static bool IsTaskActiveNow(PracticeTask task) => task.IsActionableOn(DateTime.Today);

        private Control CreateSummaryCard(TaskSummaryDefinition definition, int active, int dueToday, int overdue, int planned, int paused,
            bool waitingForPractice)
        {
            Panel card = new()
            {
                Width = 190,
                Height = 108,
                BackColor = Color.White,
                Cursor = Cursors.Hand,
                Tag = definition
            };

            Panel colorBar = new()
            {
                Dock = DockStyle.Left,
                Width = 10,
                BackColor = definition.Color
            };

            Label title = new()
            {
                Text = definition.Title,
                Dock = DockStyle.Top,
                Height = 32,
                Padding = new Padding(10, 8, 8, 0),
                Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
                AutoEllipsis = true
            };

            Label count = new()
            {
                Text = active.ToString(),
                Dock = DockStyle.Left,
                Width = 70,
                Padding = new Padding(10, 0, 0, 0),
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 22f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            Label due = new()
            {
                Text = waitingForPractice ? "wartend" : $"fällig: {dueToday}\r\nüberfällig: {overdue}\r\ngeplant: {planned}\r\npausiert: {paused}",
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 4, 8, 0),
                ForeColor = SystemColors.GrayText,
                TextAlign = ContentAlignment.TopLeft,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 8.5f)
            };

            Panel body = new()
            {
                Dock = DockStyle.Fill,
                Cursor = Cursors.Hand
            };

            title.Cursor = Cursors.Hand;
            count.Cursor = Cursors.Hand;
            due.Cursor = Cursors.Hand;
            colorBar.Cursor = Cursors.Hand;

            body.Controls.Add(due);
            body.Controls.Add(count);
            card.Controls.Add(body);
            card.Controls.Add(title);
            card.Controls.Add(colorBar);
            RegisterSummaryCardClick(card, definition);
            card.Paint += (_, e) =>
            {
                using Pen pen = new(Color.FromArgb(220, 220, 220));
                Rectangle border = card.ClientRectangle;
                border.Width -= 1;
                border.Height -= 1;
                e.Graphics.DrawRectangle(pen, border);
            };

            return card;
        }

        private Control CreateNextTaskCard(List<PracticeTask> tasks)
        {
            PracticeTask? nextTask = tasks
                .Where(IsTaskActiveNow)
                .OrderByDescending(task => task.PriorityComputed)
                .ThenBy(task => task.DueAt ?? DateTime.MaxValue)
                .ThenBy(task => task.PracticeName)
                .FirstOrDefault();

            Panel card = new()
            {
                Width = NextTaskCardWidth,
                Height = NextTaskCardHeight,
                BackColor = Color.White,
                Cursor = nextTask == null ? Cursors.Default : Cursors.Hand
            };

            Panel colorBar = new()
            {
                Dock = DockStyle.Left,
                Width = 10,
                BackColor = nextTask == null ? Color.FromArgb(150, 150, 150) : GetTaskDefinitionColor(nextTask)
            };

            Label title = new()
            {
                Text = "Nächste Aufgabe",
                Dock = DockStyle.Top,
                Height = 58,
                Padding = new Padding(16, 14, 12, 0),
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 18f, FontStyle.Bold),
                ForeColor = SystemColors.ControlText
            };

            Label taskTitle = new()
            {
                Text = nextTask?.Title ?? "Keine aktive Aufgabe",
                Dock = DockStyle.Top,
                Height = 70,
                Padding = new Padding(16, 8, 16, 0),
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 14f, FontStyle.Regular),
                AutoEllipsis = true
            };

            Label details = new()
            {
                Text = nextTask == null
                    ? "0 aktive Aufgaben"
                    : BuildNextTaskDetails(nextTask, tasks),
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 4, 16, 12),
                ForeColor = SystemColors.GrayText,
                TextAlign = ContentAlignment.TopLeft,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 11f, FontStyle.Bold)
            };

            card.Controls.Add(details);
            card.Controls.Add(taskTitle);
            card.Controls.Add(title);
            card.Controls.Add(colorBar);

            if (nextTask != null)
            {
                RegisterNextTaskCardClick(card, nextTask);
            }

            card.Paint += (_, e) =>
            {
                using Pen pen = new(Color.FromArgb(210, 210, 210));
                Rectangle border = card.ClientRectangle;
                border.Width -= 1;
                border.Height -= 1;
                e.Graphics.DrawRectangle(pen, border);
            };

            return card;
        }

        private void LayoutSummaryCards()
        {
            if (summaryPanel == null || summaryPanel.IsDisposed)
            {
                return;
            }

            int availableWidth = Math.Max(SummaryCardWidth, summaryPanel.ClientSize.Width - summaryPanel.Padding.Horizontal);
            int columns = Math.Max(1, (availableWidth + SummaryCardGap) / (SummaryCardWidth + SummaryCardGap));
            int maxBottom = 0;

            if (summaryPanel.Controls.Count == 0)
            {
                summaryPanel.AutoScrollMinSize = Size.Empty;
                return;
            }

            Control nextTaskCard = summaryPanel.Controls[0];
            nextTaskCard.SetBounds(0, 0, NextTaskCardWidth, NextTaskCardHeight);
            maxBottom = Math.Max(maxBottom, nextTaskCard.Bottom);

            int column = columns >= 3 ? 2 : 0;
            int row = columns >= 3 ? 0 : 2;

            for (int index = 1; index < summaryPanel.Controls.Count; index++)
            {
                while (columns >= 3 && row < 2 && column < 2)
                {
                    AdvanceGridPosition(columns, ref column, ref row);
                }

                if (column >= columns)
                {
                    column = 0;
                    row++;
                }

                Control card = summaryPanel.Controls[index];
                int left = column * (SummaryCardWidth + SummaryCardGap);
                int top = row * (SummaryCardHeight + SummaryCardGap);
                card.SetBounds(left, top, SummaryCardWidth, SummaryCardHeight);
                maxBottom = Math.Max(maxBottom, card.Bottom);

                AdvanceGridPosition(columns, ref column, ref row);
            }

            summaryPanel.AutoScrollMinSize = new Size(0, maxBottom + SummaryCardGap);
        }

        private static void AdvanceGridPosition(int columns, ref int column, ref int row)
        {
            column++;

            if (column >= columns)
            {
                column = 0;
                row++;
            }
        }

        private static string BuildNextTaskDetails(PracticeTask task, List<PracticeTask> tasks)
        {
            TaskSummaryDefinition? definition = GetSummaryDefinitions()
                .FirstOrDefault(candidate => candidate.TaskTypes.Contains(task.Type, StringComparer.OrdinalIgnoreCase));

            int count = definition == null
                ? 1
                : tasks.Count(candidate =>
                    definition.TaskTypes.Contains(candidate.Type, StringComparer.OrdinalIgnoreCase) &&
                    IsTaskActiveNow(candidate));

            return $"Anzahl: {count}";
        }

        private void RegisterNextTaskCardClick(Control root, PracticeTask task)
        {
            root.Click += (_, _) => OpenTaskFormForTask(task);

            foreach (Control child in root.Controls)
            {
                child.Cursor = Cursors.Hand;
                RegisterNextTaskCardClick(child, task);
            }
        }

        private void RegisterSummaryCardClick(Control root, TaskSummaryDefinition definition)
        {
            root.Click += (_, _) => OpenTaskForm(definition);

            foreach (Control child in root.Controls)
            {
                child.Cursor = Cursors.Hand;
                RegisterSummaryCardClick(child, definition);
            }
        }

        private void OpenTaskForm(TaskSummaryDefinition definition) => RunTaskWindows(CreateTaskForm(definition));

        private void OpenTaskFormForTask(PracticeTask task) => RunTaskWindows(CreateTaskForm(task));

        private void RunTaskWindows(TaskWorkFormBase form)
        {
            Form? owner = FindForm();
            while (true)
            {
                PracticeTask? requested;
                using (form)
                {
                    form.StartPosition = FormStartPosition.CenterParent;
                    requested = form.ShowDialog(owner) == DialogResult.Retry ? form.RequestedTask : null;
                }
                if (requested == null) break;

                PracticeTask? next = _taskStore.LoadOpenTasks().FirstOrDefault(task =>
                    string.Equals(task.Id, requested.Id, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(task.PracticeId, requested.PracticeId, StringComparison.OrdinalIgnoreCase));
                if (next == null)
                {
                    MessageBox.Show(owner, "Die ausgewählte Aufgabe ist nicht mehr offen.", "Aufgaben",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    break;
                }
                form = CreateTaskForm(next);
            }
            LoadData();
            TaskWorkChanged?.Invoke(this, EventArgs.Empty);
        }

        private static TaskWorkFormBase CreateTaskForm(TaskSummaryDefinition definition, string? taskId = null)
        {
            string? waitingType = definition.TaskTypes.FirstOrDefault(PracticeTaskTypes.IsWaitingForPractice);
            if (waitingType != null)
            {
                return new PracticeWaitingTaskForm(definition.Title, definition.Color, waitingType, taskId);
            }

            if (definition.TaskTypes.Contains(PracticeTaskTypes.FirstContactMail, StringComparer.OrdinalIgnoreCase))
            {
                return new FirstContactMailTaskForm(taskId);
            }

            if (definition.TaskTypes.Contains(PracticeTaskTypes.ConfirmAppointment, StringComparer.OrdinalIgnoreCase))
            {
                return new AppointmentConfirmationTaskForm(taskId);
            }

            if (definition.TaskTypes.Contains(PracticeTaskTypes.AttendAppointment, StringComparer.OrdinalIgnoreCase))
            {
                return new AppointmentAttendanceTaskForm(taskId);
            }

            if (definition.TaskTypes.Contains(PracticeTaskTypes.SendDocuments, StringComparer.OrdinalIgnoreCase))
            {
                return new DocumentRequestTaskForm(taskId);
            }

            if (definition.TaskTypes.Contains(PracticeTaskTypes.ReviewPostalDocuments, StringComparer.OrdinalIgnoreCase))
            {
                return new PostalDocumentTaskForm(taskId);
            }

            if (definition.TaskTypes.Contains(PracticeTaskTypes.ReviewReply, StringComparer.OrdinalIgnoreCase) ||
                definition.TaskTypes.Contains(PracticeTaskTypes.AnswerQuestion, StringComparer.OrdinalIgnoreCase))
            {
                return new ReplyQuestionTaskForm(taskId);
            }

            if (definition.TaskTypes.Contains(PracticeTaskTypes.PhoneCallback, StringComparer.OrdinalIgnoreCase))
            {
                return new PhoneCallbackTaskForm(taskId);
            }

            if (definition.TaskTypes.Contains(PracticeTaskTypes.FollowUpNoResponse, StringComparer.OrdinalIgnoreCase) ||
                definition.TaskTypes.Contains(PracticeTaskTypes.FollowUpWaitingList, StringComparer.OrdinalIgnoreCase) ||
                definition.TaskTypes.Contains(PracticeTaskTypes.Recontact, StringComparer.OrdinalIgnoreCase))
            {
                return new MailFollowUpTaskForm(taskId);
            }

            if (definition.TaskTypes.Contains(PracticeTaskTypes.FirstContactPhone, StringComparer.OrdinalIgnoreCase))
            {
                return new FirstContactPhoneTaskForm(taskId);
            }

            return new ContactResearchTaskForm(taskId);
        }

        private static TaskWorkFormBase CreateTaskForm(PracticeTask task)
        {
            if (string.Equals(task.Type, PracticeTaskTypes.CalendarExport, StringComparison.OrdinalIgnoreCase))
            {
                return new AppointmentConfirmationTaskForm(task.Id);
            }
            TaskSummaryDefinition? definition = GetSummaryDefinitions()
                .FirstOrDefault(candidate => candidate.TaskTypes.Contains(task.Type, StringComparer.OrdinalIgnoreCase));

            return definition == null
                ? new ContactResearchTaskForm(task.Id)
                : CreateTaskForm(definition, task.Id);
        }

        private static Color GetTaskDefinitionColor(PracticeTask task)
        {
            TaskSummaryDefinition? definition = GetSummaryDefinitions()
                .FirstOrDefault(candidate => candidate.TaskTypes.Contains(task.Type, StringComparer.OrdinalIgnoreCase));

            return definition?.Color ?? Color.FromArgb(95, 100, 108);
        }

        private static List<TaskSummaryDefinition> GetSummaryDefinitions()
        {
            return new List<TaskSummaryDefinition>
            {
                new("Termin wahrnehmen", Color.FromArgb(83, 176, 112), PracticeTaskTypes.AttendAppointment),
                new("Termin / Bestätigung", Color.FromArgb(83, 176, 112), PracticeTaskTypes.ConfirmAppointment),
                new("Unterlagen", DocumentRequestTaskForm.DocumentsColor, PracticeTaskTypes.SendDocuments),
                new(PostalDocumentReminder.Title, DocumentRequestTaskForm.DocumentsColor, PracticeTaskTypes.ReviewPostalDocuments),
                new("Antwort / Rückfrage", Color.FromArgb(238, 204, 92), PracticeTaskTypes.ReviewReply, PracticeTaskTypes.AnswerQuestion),
                new("Telefonischer Rückruf", Color.FromArgb(231, 126, 55), PracticeTaskTypes.PhoneCallback),
                new("Auf Rückruf warten", Color.FromArgb(218, 147, 104), PracticeTaskTypes.AwaitPracticeCall),
                new("Auf Mailantwort warten", Color.FromArgb(121, 152, 206), PracticeTaskTypes.AwaitPracticeMail),
                new("Mail-Nachfassen", Color.FromArgb(79, 119, 196), PracticeTaskTypes.FollowUpNoResponse, PracticeTaskTypes.FollowUpWaitingList, PracticeTaskTypes.Recontact),
                new("Erstkontakt Mail", Color.FromArgb(142, 182, 231), PracticeTaskTypes.FirstContactMail),
                new("Erstkontakt Telefon", Color.FromArgb(244, 173, 104), PracticeTaskTypes.FirstContactPhone),
                new("Recherche", Color.FromArgb(174, 178, 184), PracticeTaskTypes.ResearchContactPath, PracticeTaskTypes.ResearchContactData)
            };
        }

        private sealed record TaskSummaryDefinition(string Title, Color Color, params string[] TaskTypes);
    }
}
