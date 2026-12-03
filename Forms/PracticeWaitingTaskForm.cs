namespace TherapieTerminPlaner
{
    internal sealed class PracticeWaitingTaskForm : TaskWorkFormBase
    {
        private readonly PracticeTaskStore _store = new();
        private readonly string _taskType;
        private readonly ListView _list = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, View = View.Details, FullRowSelect = true,
            MultiSelect = false, HideSelection = false
        };
        private readonly Button _received = new() { Width = 150, Enabled = false };
        private readonly TextBox _details = new()
        {
            Dock = DockStyle.Fill, Margin = new Padding(0, TaskSectionGap, 0, 0), Multiline = true,
            ReadOnly = true, ScrollBars = ScrollBars.Vertical
        };

        internal PracticeWaitingTaskForm(string title, Color color, string taskType, string? initialTaskId)
            : base(title, initialTaskId)
        {
            _taskType = taskType;
            _list.Columns.Add("Praxis", 300);
            _list.Columns.Add("Wartet seit", 150);
            _list.Columns.Add("Kontaktweg", 130);
            _list.SelectedIndexChanged += (_, _) => ShowSelection();

            TableLayoutPanel layout = new() { ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 70));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
            layout.Controls.Add(_list, 0, 0);
            layout.Controls.Add(_details, 0, 1);
            ContentPanel.Controls.Add(CreateTaskCard("Wartende Aufgaben", color, layout, emphasized: true));

            _received.Text = taskType == PracticeTaskTypes.AwaitPracticeCall ? "Rückruf erhalten" : "Antwort erhalten";
            _received.Click += (_, _) =>
            {
                if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not PracticeTask selected) return;
                PracticeTask? current = _store.LoadOpenTasks().FirstOrDefault(task => task.Id == selected.Id);
                if (current != null)
                {
                    current.Status = PracticeTaskStatus.Done;
                    current.CompletedAt = DateTime.Now;
                    _store.Save(current);
                }
                LoadWaitingTasks();
            };
            AddBottomActionButton(_received);
            LoadWaitingTasks();
        }

        private void LoadWaitingTasks()
        {
            _list.Items.Clear();
            foreach (PracticeTask task in LoadTasksForWorkList(_store, _ => true)
                         .Where(task => task.Type == _taskType && task.Status == PracticeTaskStatus.Waiting)
                         .OrderBy(task => task.CreatedAt))
            {
                _list.Items.Add(new ListViewItem([task.PracticeName, task.CreatedAt.ToString("dd.MM.yyyy HH:mm"), task.Channel])
                    { Tag = task });
            }
            if (_list.Items.Count > 0) _list.Items[0].Selected = true;
            ShowSelection();
        }

        private void ShowSelection()
        {
            var task = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as PracticeTask : null;
            _received.Enabled = task != null;
            _details.Text = task?.Description ?? (_list.Items.Count == 0 ? "Keine wartenden Aufgaben." : "");
        }
    }
}
