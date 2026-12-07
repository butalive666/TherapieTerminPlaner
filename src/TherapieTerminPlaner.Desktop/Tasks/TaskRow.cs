using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;

namespace TherapieTerminPlaner
{
    /// <summary>Zeile einer Aufgabenliste mit Auswahlhäkchen (ersetzt ListView mit CheckBoxes).</summary>
    public sealed class TaskRow : INotifyPropertyChanged
    {
        private bool _isChecked;

        public TaskRow(PracticeTask task, PracticeEntry? practice)
        {
            Task = task;
            Practice = practice;
        }

        public PracticeTask Task { get; }
        public PracticeEntry? Practice { get; }
        public bool CanCheck { get; set; } = true;
        public bool Highlight { get; set; }

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                OnPropertyChanged();
                CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public event EventHandler? CheckedChanged;

        public string DueText => Task.DueDateText;
        public string PracticeName => !string.IsNullOrWhiteSpace(Practice?.Name) ? Practice!.Name : Task.PracticeName;
        public string Typ => Practice?.Typ ?? "";
        public string Location => Practice == null ? "" :
            string.Join(" ", new[] { Practice.PLZ, Practice.Ort }.Where(part => !string.IsNullOrWhiteSpace(part)));
        public string Email => Practice?.Email ?? "";
        public string Telefon => Practice?.Telefon ?? "";
        public string Source => Practice?.Quelle ?? Task.Source;
        public string Priority => Task.PriorityComputed.ToString();
        public string Title => Task.Title;
        public string Status => Task.Status;
        public string Extra1 { get; set; } = "";
        public string Extra2 { get; set; } = "";

        public event PropertyChangedEventHandler? PropertyChanged;

        public void Refresh() => OnPropertyChanged(string.Empty);

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        public static DataGridTemplateColumn CheckColumn(string header = "")
        {
            return new DataGridTemplateColumn
            {
                Header = header,
                Width = new DataGridLength(36),
                CellTemplate = new FuncDataTemplate<TaskRow>((row, _) =>
                {
                    CheckBox box = new()
                    {
                        HorizontalAlignment = HorizontalAlignment.Center,
                        [!CheckBox.IsCheckedProperty] = new Binding(nameof(IsChecked), BindingMode.TwoWay),
                        [!CheckBox.IsEnabledProperty] = new Binding(nameof(CanCheck))
                    };
                    return box;
                })
            };
        }

        /// <summary>Hebt Zeilen mit <see cref="Highlight"/> farbig hervor.</summary>
        public static void EnableHighlight(DataGrid grid, Avalonia.Media.Color color)
        {
            grid.LoadingRow += (_, args) =>
            {
                args.Row.Background = args.Row.DataContext is TaskRow { Highlight: true }
                    ? Ui.TintBrush(color, 30)
                    : null;
            };
        }
    }
}
