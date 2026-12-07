using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    internal sealed class ContactResearchTaskWindow : GuidedTaskWindowBase
    {
        public ContactResearchTaskWindow(string? initialTaskId = null)
            : base("Kontakt recherchieren", Ui.Rgb(174, 178, 184),
                new[] { PracticeTaskTypes.ResearchContactPath, PracticeTaskTypes.ResearchContactData },
                new[]
                {
                    "Website prüfen", "E-Mail recherchieren", "Telefon recherchieren", "116117 erneut prüfen",
                    "Manuell anrufen", "Keine Daten gefunden", "Später prüfen", "Recherche erledigt"
                },
                initialTaskId: initialTaskId)
        {
        }
    }

    internal sealed class PhoneCallbackTaskWindow : GuidedTaskWindowBase
    {
        public PhoneCallbackTaskWindow(string? initialTaskId = null)
            : base("Telefonischer Rückruf", Ui.Rgb(231, 126, 55),
                new[] { PracticeTaskTypes.PhoneCallback },
                new[]
                {
                    "Rückruf durchgeführt", "Nicht erreicht", "Neuer Rückruf", "Warteliste",
                    "Termin erhalten", "Unterlagen nötig", "Absage", "Unklar"
                },
                showContactHistory: true, initialTaskId: initialTaskId)
        {
        }
    }

    internal sealed class ReplyQuestionTaskWindow : GuidedTaskWindowBase
    {
        public ReplyQuestionTaskWindow(string? initialTaskId = null)
            : base("Antworten und Rückfragen", Ui.Rgb(238, 204, 92),
                new[] { PracticeTaskTypes.ReviewReply, PracticeTaskTypes.AnswerQuestion },
                new[]
                {
                    "Antwort lesen", "Rückfrage beantworten", "Terminangebot prüfen", "Unterlagen gefordert",
                    "Warteliste", "Absage", "Ungeeignet", "Unklar"
                },
                showContactHistory: true, initialTaskId: initialTaskId)
        {
        }
    }

    internal sealed class PostalDocumentTaskWindow : GuidedTaskWindowBase
    {
        private readonly PracticeTaskStore _tasks = new();

        internal PostalDocumentTaskWindow(string? initialTaskId = null)
            : base(PostalDocumentReminder.Title, TaskCatalog.DocumentsColor,
                new[] { PracticeTaskTypes.ReviewPostalDocuments }, new[] { "Erledigt" },
                showContactHistory: true, initialTaskId: initialTaskId, taskCardHeightPercent: 33)
        {
            ActionEditor.IsReadOnly = true;
            CurrentTaskChanged += (_, _) => ActionEditor.IsReadOnly = true;
            ActionButtons[0].Click += async (_, _) => await CompleteReminderAsync();
        }

        private async Task CompleteReminderAsync()
        {
            if (CurrentTask is not { } task || !CanWorkOnTask(task)) return;
            try
            {
                task.Status = PracticeTaskStatus.Done;
                task.CompletedAt = DateTime.Now;
                _tasks.Save(task);
                LoadData();
            }
            catch (Exception error)
            {
                SelectAction("");
                await Dialogs.ShowAsync(this, error.Message, "Postversand prüfen", DialogIcon.Warning);
            }
        }
    }

    public sealed class WaitingTaskRow
    {
        internal WaitingTaskRow(PracticeTask task) => Task = task;
        internal PracticeTask Task { get; }
        public string PracticeName => Task.PracticeName;
        public string Since => Task.CreatedAt.ToString("dd.MM.yyyy HH:mm");
        public string Channel => Task.Channel;
    }

    internal sealed class PracticeWaitingTaskWindow : TaskWorkWindowBase
    {
        private readonly PracticeTaskStore _store = new();
        private readonly string _taskType;
        private readonly DataGrid _list = Ui.DataGrid();
        private readonly Button _received = new() { Width = 150, IsEnabled = false };
        private readonly TextBox _details = Ui.MultiLineBox(readOnly: true);

        internal PracticeWaitingTaskWindow(string title, Color color, string taskType, string? initialTaskId)
            : base(title, initialTaskId)
        {
            _taskType = taskType;
            _list.Columns.Add(Ui.Column("Praxis", nameof(WaitingTaskRow.PracticeName), 300));
            _list.Columns.Add(Ui.Column("Wartet seit", nameof(WaitingTaskRow.Since), 150));
            _list.Columns.Add(Ui.Column("Kontaktweg", nameof(WaitingTaskRow.Channel), 130));
            _list.SelectionChanged += (_, _) => ShowSelection();

            Grid layout = Ui.Grid("70*,30*");
            layout.Add(_list);
            _details.Margin = new Thickness(0, TaskSectionGap, 0, 0);
            layout.Add(_details, 1);
            ContentPanel.Children.Add(CreateTaskCard("Wartende Aufgaben", color, layout, emphasized: true));

            _received.Content = taskType == PracticeTaskTypes.AwaitPracticeCall ? "Rückruf erhalten" : "Antwort erhalten";
            _received.Click += (_, _) =>
            {
                if (_list.SelectedItem is not WaitingTaskRow selected) return;
                PracticeTask? current = _store.LoadOpenTasks().FirstOrDefault(task => task.Id == selected.Task.Id);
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
            List<WaitingTaskRow> rows = LoadTasksForWorkList(_store, _ => true)
                .Where(task => task.Type == _taskType && task.Status == PracticeTaskStatus.Waiting)
                .OrderBy(task => task.CreatedAt)
                .Select(task => new WaitingTaskRow(task)).ToList();
            _list.ItemsSource = rows;
            _list.SelectedItem = rows.FirstOrDefault();
            ShowSelection();
        }

        private void ShowSelection()
        {
            PracticeTask? task = (_list.SelectedItem as WaitingTaskRow)?.Task;
            _received.IsEnabled = task != null;
            _details.Text = task?.Description ?? ((_list.ItemsSource as IList<WaitingTaskRow>)?.Count == 0 ? "Keine wartenden Aufgaben." : "");
        }
    }
}
