using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace TherapieTerminPlaner
{
    public sealed class SearchStepRow : INotifyPropertyChanged
    {
        private string _status = "Wartet";
        private string _count = "";
        private string _note = "";
        public string Step { get; init; } = "";
        public string Status { get => _status; set { _status = value; Raise(nameof(Status)); } }
        public string Count { get => _count; set { _count = value; Raise(nameof(Count)); } }
        public string Note { get => _note; set { _note = value; Raise(nameof(Note)); } }
        public event PropertyChangedEventHandler? PropertyChanged;
        private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    internal sealed class OnlineSearchProgressWindow : Window
    {
        private readonly ObservableCollection<SearchStepRow> _steps = new();
        private readonly ProgressBar _progress = new() { Minimum = 0, Maximum = 100, Height = 20 };
        private readonly TextBlock _percent = Ui.Text("0 %", wrap: false);
        private readonly TextBlock _status = Ui.Text("Suche wird vorbereitet …", foreground: Ui.GrayText, wrap: false, ellipsis: true);

        /// <summary>Wird ausgelöst, wenn auf Abbrechen geklickt wird.</summary>
        public event Action? CancelRequested;

        public OnlineSearchProgressWindow()
        {
            Title = "Online-Suche läuft";
            Width = 600;
            Height = 380;
            CanResize = false;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            DataGrid grid = Ui.DataGrid();
            grid.ItemsSource = _steps;
            grid.Columns.Add(Ui.Column("Schritt", nameof(SearchStepRow.Step), 250));
            grid.Columns.Add(Ui.Column("Status", nameof(SearchStepRow.Status), 120));
            grid.Columns.Add(Ui.Column("Treffer", nameof(SearchStepRow.Count), 80));
            grid.Columns.Add(Ui.FillColumn("Hinweis", nameof(SearchStepRow.Note)));

            Grid progressRow = Ui.Grid("Auto", "*,70");
            progressRow.Margin = new Thickness(0, 10, 0, 0);
            progressRow.Add(_progress);
            _percent.HorizontalAlignment = HorizontalAlignment.Right;
            progressRow.Add(_percent, 0, 1);

            Button cancel = new() { Content = "Suche abbrechen", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            cancel.Click += (_, _) =>
            {
                cancel.IsEnabled = false;
                _status.Text = "Suche wird abgebrochen …";
                CancelRequested?.Invoke();
            };

            Grid root = Ui.Grid("*,Auto,Auto,Auto");
            root.Margin = new Thickness(12);
            root.Add(grid);
            root.Add(progressRow, 1);
            _status.Margin = new Thickness(0, 8, 0, 0);
            root.Add(_status, 2);
            root.Add(cancel, 3);
            Content = root;
        }

        public void SetSteps(IEnumerable<string> stepNames) => Dispatcher.UIThread.Post(() =>
        {
            _steps.Clear();
            foreach (string step in stepNames) _steps.Add(new SearchStepRow { Step = step });
            SetProgress(0);
        });

        public void UpdateStep(string stepName, string status, int? count = null, string note = "") => Dispatcher.UIThread.Post(() =>
        {
            SearchStepRow? row = _steps.FirstOrDefault(s => string.Equals(s.Step, stepName, StringComparison.OrdinalIgnoreCase));
            if (row == null)
            {
                row = new SearchStepRow { Step = stepName };
                _steps.Add(row);
            }
            row.Status = status;
            row.Count = count?.ToString() ?? "";
            row.Note = note;
        });

        public void SetStatus(string text) => Dispatcher.UIThread.Post(() => _status.Text = text);

        public void SetProgress(int percent) => Dispatcher.UIThread.Post(() =>
        {
            int clamped = Math.Clamp(percent, 0, 100);
            _progress.Value = clamped;
            _percent.Text = clamped + " %";
        });
    }
}
