using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    internal sealed class CallbackWaitingTaskWindow : TaskWorkWindowBase
    {
        private readonly PracticeTaskStore _store = new();
        private readonly PracticeDataStore _practices = new();
        private readonly MailHistoryStore _history = new();
        private readonly WorkflowSettings _workflow = new AppSettingsStore().Load().Workflow;
        private readonly DataGrid _tasks = Ui.DataGrid();
        private readonly TextBox _context = Ui.MultiLineBox(readOnly: true);
        private readonly PhoneConversationNoteView _note = new();
        private readonly Panel _outcomeArea = new();
        private readonly Button _complete = new() { Content = "Ergebnis speichern", MinWidth = 155, IsEnabled = false };
        private readonly Color _accent;
        private WaitingRow? _selected;
        private PhoneCallbackOutcomeView? _outcomes;
        private bool _refreshing;

        internal CallbackWaitingTaskWindow(string title, Color accent, string? initialTaskId)
            : base(title, initialTaskId)
        {
            _accent = accent;
            ConfigureWideTaskWindow(760, 660);
            _tasks.Columns.Add(Ui.Column("Praxis", nameof(WaitingRow.PracticeName), 210));
            _tasks.Columns.Add(Ui.Column("Telefon", nameof(WaitingRow.Phone), 135));
            _tasks.Columns.Add(Ui.Column("Wartet seit", nameof(WaitingRow.Since), 105));
            _tasks.Columns.Add(Ui.Column("Frist bis", nameof(WaitingRow.Until), 105));
            _tasks.CanUserSortColumns = false;

            Grid right = Ui.Grid("130,*,Auto");
            Control contextCard = CreateTaskCard("Anlass und Frist", accent, _context);
            contextCard.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            right.Add(contextCard);
            right.Add(CreateTaskCard("Gesprächsnotiz", accent, _note), 1);
            right.Add(_outcomeArea, 2);

            Grid layout = Ui.Grid("*", "46*,54*");
            Control listCard = CreateTaskCard("Wartende Rückrufe", accent, _tasks, emphasized: true);
            listCard.Margin = new Thickness(0, 0, TaskSectionGap, 0);
            layout.Add(listCard);
            layout.Add(right, 0, 1);
            ContentPanel.Children.Add(layout);

            AddBottomActionButton(_complete);
            _complete.Click += async (_, _) => await CompleteCallbackAsync();
            _tasks.SelectionChanged += async (_, _) => await SelectTaskAsync();
            Closing += (_, args) => args.Cancel |= !_note.Save();
            LoadTasks();
        }

        private void LoadTasks()
        {
            var practices = _practices.LoadPractices().ToDictionary(practice => practice.Id, StringComparer.OrdinalIgnoreCase);
            WaitingRow[] rows = LoadTasksForWorkList(_store, _ => true)
                .Where(task => task.Type == PracticeTaskTypes.AwaitPracticeCall && task.Status == PracticeTaskStatus.Waiting)
                .OrderBy(task => task.CreatedAt).ThenBy(task => task.PracticeName)
                .Select(task => new WaitingRow(task, practices.GetValueOrDefault(task.PracticeId),
                    CallbackWaitWorkflow.Deadline(task.CreatedAt, _workflow.CallbackWaitDays)))
                .ToArray();
            _refreshing = true;
            _tasks.ItemsSource = rows;
            _refreshing = false;
            _tasks.SelectedItem = rows.FirstOrDefault();
            if (rows.Length == 0) ShowSelection(null, "");
        }

        private async Task SelectTaskAsync()
        {
            if (_refreshing) return;
            WaitingRow? next = _tasks.SelectedItem as WaitingRow;
            if (next == _selected) return;

            if (!_note.Save())
            {
                RestoreSelection();
                return;
            }

            try
            {
                string savedNote = next == null ? "" : _store.LoadPhoneGuideNote(next.Task.Id);
                ShowSelection(next, savedNote);
            }
            catch (Exception error)
            {
                RestoreSelection();
                await Dialogs.ShowAsync(this, error.Message, Title ?? "Auf Rückruf warten", DialogIcon.Warning);
            }
        }

        private void ShowSelection(WaitingRow? row, string savedNote)
        {
            _selected = row;
            _context.Text = row == null ? "Keine wartenden Rückrufe." :
                $"{row.Task.Description}\n\nWartet seit {row.Task.CreatedAt:dd.MM.yyyy}, Frist bis {row.Deadline:dd.MM.yyyy HH:mm}.";
            _note.LoadNote(savedNote, row?.Practice == null ? null : note => _store.SavePhoneGuideNote(row.Task.Id, note));
            _outcomeArea.Children.Clear();
            _outcomes = row?.Practice == null ? null : new PhoneCallbackOutcomeView(_accent, _workflow.PhoneRetryDays);
            if (_outcomes != null) _outcomeArea.Children.Add(_outcomes);
            _complete.IsEnabled = _outcomes != null;
        }

        private void RestoreSelection()
        {
            _refreshing = true;
            _tasks.SelectedItem = _selected;
            _refreshing = false;
        }

        private async Task CompleteCallbackAsync()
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
                await Dialogs.ShowAsync(this, error.Message, Title ?? "Auf Rückruf warten", DialogIcon.Warning);
            }
        }

        private sealed record WaitingRow(PracticeTask Task, PracticeEntry? Practice, DateTime Deadline)
        {
            public string PracticeName => Practice?.Name ?? Task.PracticeName;
            public string Phone => Practice?.Telefon ?? "";
            public string Since => Task.CreatedAt.ToString("dd.MM.yyyy");
            public string Until => Deadline.ToString("dd.MM.yyyy");
        }
    }
}
