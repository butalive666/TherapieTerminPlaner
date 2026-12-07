namespace TherapieTerminPlaner
{
    internal sealed class CallbackWaitingTaskForm : TaskWorkFormBase
    {
        private readonly PracticeTaskStore _store = new();
        private readonly PracticeDataStore _practices = new();
        private readonly MailHistoryStore _history = new();
        private readonly WorkflowSettings _workflow = new AppSettingsStore().Load().Workflow;
        private readonly DataGridView _tasks = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, BackgroundColor = SystemColors.Window,
            ReadOnly = true, RowHeadersVisible = false, MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells
        };
        private readonly Label _empty = new() { Dock = DockStyle.Fill, Text = "Keine offenen Rückrufbitten." };
        private readonly TextBox _context = new()
        {
            Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
            AccessibleName = "Anlass und Frist des Rückrufs"
        };
        private readonly PhoneConversationNoteControl _note = new();
        private readonly Panel _outcomeArea = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        private readonly Button _complete = new() { Text = "Rückruf erfassen", Width = 145, Enabled = false };
        private readonly Color _accent;
        private WaitingRow? _selected;
        private PhoneCallbackOutcomeControl? _outcomes;
        private bool _refreshing;

        internal CallbackWaitingTaskForm(string title, Color accent, string? initialTaskId)
            : base(title, initialTaskId)
        {
            _accent = accent;
            ConfigureWideTaskWindow(805, 690);
            _tasks.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _tasks.DefaultCellStyle.Padding = new Padding(6);
            _tasks.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
            _tasks.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Wartet seit / Frist", Width = 145, SortMode = DataGridViewColumnSortMode.NotSortable
            });
            _tasks.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Praxis und Kontakt", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 120, SortMode = DataGridViewColumnSortMode.NotSortable
            });

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            var list = new Panel();
            list.Controls.Add(_tasks);
            list.Controls.Add(_empty);
            Control taskCard = CreateTaskCard("Offene Rückrufbitten", accent, list, emphasized: true);
            taskCard.Margin = new Padding(0, 0, TaskSectionGap, 0);
            layout.Controls.Add(taskCard, 0, 0);

            var editor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
            editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, PhoneCallbackOutcomeControl.PanelHeight));
            Control contextCard = CreateTaskCard("Anlass und Frist", accent, _context);
            contextCard.Margin = new Padding(0, 0, 0, TaskSectionGap);
            editor.Controls.Add(contextCard, 0, 0);
            editor.Controls.Add(CreateTaskCard("Gesprächsnotiz", accent, _note), 0, 1);
            editor.Controls.Add(_outcomeArea, 0, 2);
            layout.Controls.Add(editor, 1, 0);
            ContentPanel.Controls.Add(layout);

            AddBottomActionButton(_complete);
            _complete.Click += (_, _) => CompleteCallback();
            _tasks.CurrentCellChanged += (_, _) => SelectTask();
            FormClosing += (_, e) => { if (!_note.Save()) e.Cancel = true; };
            LoadTasks();
        }

        private void LoadTasks()
        {
            _refreshing = true;
            try
            {
                _tasks.Rows.Clear();
                var practices = _practices.LoadPractices().ToDictionary(practice => practice.Id, StringComparer.OrdinalIgnoreCase);
                foreach (PracticeTask task in LoadTasksForWorkList(_store, _ => true)
                    .Where(task => task.Type == PracticeTaskTypes.AwaitPracticeCall && task.Status == PracticeTaskStatus.Waiting)
                    .OrderBy(task => task.CreatedAt).ThenBy(task => task.PracticeName))
                {
                    practices.TryGetValue(task.PracticeId, out PracticeEntry? practice);
                    DateTime deadline = CallbackWaitWorkflow.Deadline(task.CreatedAt, _workflow.CallbackWaitDays);
                    string contact = string.Join("\r\n", new[] { practice?.Name ?? task.PracticeName, practice?.Telefon, practice?.Email }
                        .Where(text => !string.IsNullOrWhiteSpace(text)));
                    int row = _tasks.Rows.Add($"{task.CreatedAt:dd.MM.yyyy}\r\nBis {deadline:dd.MM.yyyy}", contact);
                    _tasks.Rows[row].Tag = new WaitingRow(task, practice, deadline);
                }
                bool hasRows = _tasks.Rows.Count > 0;
                _empty.Visible = !hasRows;
                _tasks.Visible = hasRows;
                if (hasRows) _tasks.CurrentCell = _tasks.Rows[0].Cells[0];
            }
            finally
            {
                _refreshing = false;
            }
            SelectTask();
        }

        private void SelectTask()
        {
            if (_refreshing) return;
            WaitingRow? next = _tasks.CurrentRow?.Tag as WaitingRow;
            if (next == _selected) return;
            if (!_note.Save())
            {
                RestoreSelection();
                return;
            }
            try
            {
                string savedNote = next == null ? "" : _store.LoadPhoneGuideNote(next.Task.Id);
                _selected = next;
                _context.Text = next == null ? "" :
                    $"{next.Task.Description}\r\n\r\nWartet seit {next.Task.CreatedAt:dd.MM.yyyy}, Frist bis {next.Deadline:dd.MM.yyyy HH:mm}.";
                _note.LoadNote(savedNote, next?.Practice == null ? null : note => _store.SavePhoneGuideNote(next.Task.Id, note));
                _outcomes?.Dispose();
                _outcomes = next?.Practice == null ? null : new PhoneCallbackOutcomeControl(_accent, _workflow.PhoneRetryDays);
                if (_outcomes != null) _outcomeArea.Controls.Add(_outcomes);
                _complete.Enabled = _outcomes != null;
            }
            catch (Exception error)
            {
                RestoreSelection();
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RestoreSelection()
        {
            _refreshing = true;
            try
            {
                _tasks.CurrentCell = _tasks.Rows.Cast<DataGridViewRow>()
                    .FirstOrDefault(row => row.Tag is WaitingRow waiting && waiting == _selected)?.Cells[0];
            }
            finally
            {
                _refreshing = false;
            }
        }

        private void CompleteCallback()
        {
            if (_selected is not { Practice: { } practice } row || _outcomes == null || !_note.Save()) return;
            try
            {
                MailHistoryEntry? source = _history.FindIncomingForTask(row.Task, practice);
                _store.CompletePhoneCallback(row.Task, PhoneCallbackWorkflow.Finish(row.Task, practice,
                    source, _outcomes.GetSelection(), _workflow, _note.SavedNote, DateTime.Now));
                LoadTasks();
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private sealed record WaitingRow(PracticeTask Task, PracticeEntry? Practice, DateTime Deadline);
    }
}
