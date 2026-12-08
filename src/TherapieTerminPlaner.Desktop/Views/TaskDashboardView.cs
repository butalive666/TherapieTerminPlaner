using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace TherapieTerminPlaner
{
    /// <summary>Tabelle aller offenen Aufgaben (TaskDashboardControl).</summary>
    internal sealed class TaskDashboardView : UserControl
    {
        private readonly PracticeTaskStore _taskStore = new();
        private readonly DataGrid _grid = Ui.DataGrid();
        private readonly TextBlock _status = Ui.Text(wrap: false, ellipsis: true);

        public event EventHandler? TasksChanged;
        internal event Func<PracticeTask, Task>? TaskOpened;

        private readonly Button _clear = Ui.Button("Liste leeren", 110, 30);

        public TaskDashboardView()
        {
            Grid root = Ui.Grid("40,*,28");
            root.Margin = new Thickness(12);
            Button refresh = Ui.Button("Aktualisieren", 115, 30, (_, _) => LoadTasks());
            _clear.IsVisible = false;
            _clear.Click += async (_, _) => await ClearTasksAsync();
            root.Add(Ui.Row(8, refresh, _clear));

            _grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Priorität",
                Width = new DataGridLength(80),
                SortMemberPath = nameof(PracticeTask.PriorityComputed),
                CellTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<PracticeTask>((task, _) =>
                {
                    if (task == null) return new TextBlock();
                    Color background = MonthCalendarView.GetTaskColor(task);
                    return new Border
                    {
                        Background = Ui.Brush(background),
                        Child = new TextBlock
                        {
                            Text = task.PriorityComputed.ToString(),
                            FontWeight = FontWeight.Bold,
                            Foreground = Ui.Brush(Ui.ReadableTextColor(background)),
                            Margin = new Thickness(6, 2),
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                        }
                    };
                })
            });
            _grid.Columns.Add(Ui.Column("Fällig", nameof(PracticeTask.DueDateText), 90));
            _grid.Columns.Add(Ui.Column("Aufgabe", nameof(PracticeTask.Title), 190));
            _grid.Columns.Add(Ui.Column("Praxis", nameof(PracticeTask.PracticeName), 220));
            _grid.Columns.Add(Ui.Column("Kanal", nameof(PracticeTask.Channel), 95));
            _grid.Columns.Add(Ui.Column("Art", nameof(PracticeTask.AutomationText), 120));
            _grid.Columns.Add(Ui.Column("Beschreibung", nameof(PracticeTask.Description), 340));
            _grid.Columns.Add(Ui.Column("Status", nameof(PracticeTask.Status), 90));
            _grid.DoubleTapped += async (_, args) =>
            {
                if (args.Source is Visual visual && visual.FindAncestorOfType<DataGridRow>(includeSelf: true) != null)
                    await OpenSelectedTaskAsync();
            };
            _grid.KeyDown += async (_, args) =>
            {
                if (args.Key != Key.Enter) return;
                args.Handled = true;
                await OpenSelectedTaskAsync();
            };
            root.Add(_grid, 1);
            root.Add(_status, 2);
            Content = root;
            LoadTasks();
        }

        internal void ShowClearListButton(bool visible) => _clear.IsVisible = visible;

        private Task OpenSelectedTaskAsync() =>
            _grid.SelectedItem is PracticeTask task && TaskOpened is { } open ? open(task) : Task.CompletedTask;

        public void LoadTasks()
        {
            List<PracticeTask> tasks = _taskStore.LoadOpenTasks();
            _grid.ItemsSource = tasks;
            _status.Text = $"{tasks.Count} offene Aufgaben.";
        }

        private async Task ClearTasksAsync()
        {
            if (!await Dialogs.ConfirmAsync(this,
                    "Sollen wirklich alle Aufgaben aus der Datenbank gelöscht werden?\n\nDas ist zum Debuggen gedacht und kann nicht rückgängig gemacht werden.",
                    "Aufgabenliste leeren", DialogIcon.Warning, defaultNo: false))
            {
                return;
            }

            int deleted = _taskStore.ClearAllTasks();
            LoadTasks();
            TasksChanged?.Invoke(this, EventArgs.Empty);
            await Dialogs.ShowAsync(this, $"{deleted} Aufgabe(n) wurden gelöscht.", "Aufgabenliste geleert");
        }
    }
}
