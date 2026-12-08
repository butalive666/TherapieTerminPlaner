using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    /// <summary>Liste der weiteren offenen Aufgaben einer Praxis (PracticeTaskLinksControl).</summary>
    internal sealed class PracticeTaskLinksView : UserControl
    {
        private readonly TextBlock _count = Ui.Text(bold: true, wrap: false);
        private readonly StackPanel _links = new() { Spacing = 6 };

        public event Action<PracticeTask>? TaskSelected;

        public PracticeTaskLinksView()
        {
            Grid layout = Ui.Grid("28,*");
            layout.Add(_count);
            layout.Add(new ScrollViewer { Content = _links }, 1);
            Content = layout;
        }

        public void ShowTasks(PracticeTask? current, IReadOnlyList<PracticeTask> tasks)
        {
            _links.Children.Clear();
            _count.Text = current == null ? "" : $"Offene Aufgaben: {tasks.Count}";
            if (current == null) return;

            DateTime today = DateTime.Today;
            if (!current.IsActionableOn(today))
            {
                _links.Children.Add(Ui.Text($"Diese Aufgabe – {GetTiming(current)}", foreground: Ui.GrayText));
            }

            foreach (PracticeTask task in tasks.Where(task => task.Id != current.Id).OrderByDescending(task => task.IsActionableOn(today)))
            {
                string title = string.IsNullOrWhiteSpace(task.Title) ? task.Type.Replace('_', ' ') : task.Title;
                string timing = task.IsActionableOn(today) ? "" : $" – {GetTiming(task)}";
                TextBlock link = new()
                {
                    Text = title + timing,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = Ui.LinkBrush,
                    Cursor = new Cursor(StandardCursorType.Hand)
                };
                link.PointerEntered += (_, _) => link.TextDecorations = TextDecorations.Underline;
                link.PointerExited += (_, _) => link.TextDecorations = null;
                link.PointerReleased += (_, _) => TaskSelected?.Invoke(task);
                _links.Children.Add(link);
            }
        }

        private static string GetTiming(PracticeTask task) => task.DueAt is { } date ? $"fällig am {date:dd.MM.yyyy}" : "wartet";
    }
}
