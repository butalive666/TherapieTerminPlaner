namespace TherapieTerminPlaner
{
    internal sealed class PracticeTaskLinksControl : UserControl
    {
        private readonly Label _count = new()
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold)
        };
        private readonly FlowLayoutPanel _links = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false
        };

        public event Action<PracticeTask>? TaskSelected;

        public PracticeTaskLinksControl()
        {
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(_count, 0, 0);
            layout.Controls.Add(_links, 0, 1);
            Controls.Add(layout);
            _links.SizeChanged += (_, _) => ResizeLinks();
        }

        public void ShowTasks(PracticeTask? current, IReadOnlyList<PracticeTask> tasks)
        {
            _links.SuspendLayout();
            try
            {
                foreach (Control old in _links.Controls.Cast<Control>().ToArray()) old.Dispose();
                _count.Text = current == null ? "" : $"Offene Aufgaben: {tasks.Count}";
                if (current == null) return;

                DateTime today = DateTime.Today;
                if (!current.IsActionableOn(today))
                {
                    _links.Controls.Add(new Label
                    {
                        AutoSize = true, ForeColor = SystemColors.GrayText,
                        Text = $"Diese Aufgabe – {GetTiming(current)}", Margin = new Padding(0, 0, 0, 5)
                    });
                }

                foreach (PracticeTask task in tasks.Where(task => task.Id != current.Id)
                             .OrderByDescending(task => task.IsActionableOn(today)))
                {
                    string title = string.IsNullOrWhiteSpace(task.Title) ? task.Type.Replace('_', ' ') : task.Title;
                    string timing = task.IsActionableOn(today) ? "" : $" – {GetTiming(task)}";
                    LinkLabel link = new()
                    {
                        AutoSize = true, Text = title + timing, Margin = new Padding(0, 0, 0, 6),
                        LinkBehavior = LinkBehavior.HoverUnderline
                    };
                    link.LinkClicked += (_, _) => TaskSelected?.Invoke(task);
                    _links.Controls.Add(link);
                }
                ResizeLinks();
            }
            finally
            {
                _links.ResumeLayout();
            }
        }

        private static string GetTiming(PracticeTask task) => task.DueAt is { } date ? $"fällig am {date:dd.MM.yyyy}" : "wartet";

        private void ResizeLinks()
        {
            int available = Math.Max(1, _links.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
            foreach (Control item in _links.Controls) item.MaximumSize = new Size(available, 0);
        }
    }
}
