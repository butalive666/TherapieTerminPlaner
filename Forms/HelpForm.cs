namespace TherapieTerminPlaner
{
    internal sealed class HelpForm : TaskWorkFormBase
    {
        private readonly ListBox _chapters = new()
        {
            IntegralHeight = false, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 28, AccessibleName = "Hilfekapitel"
        };
        private readonly HelpArticleView _article = new();

        internal HelpTopic SelectedTopic => (_chapters.SelectedItem as HelpChapter)?.Topic ?? HelpTopic.Overview;

        internal HelpForm(HelpTopic topic) : base("Hilfe")
        {
            Size = new Size(1170, 830);
            MinimumSize = new Size(710, 480);
            BackColor = SystemColors.Control;
            Load += (_, _) => FitTaskWindowToWorkArea();

            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 290));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Control navigation = CreateTaskCard("Kapitel", HelpArticleView.Accent, _chapters, emphasized: true);
            navigation.Margin = new Padding(0, 0, TaskSectionGap, 0);
            layout.Controls.Add(navigation, 0, 0);
            layout.Controls.Add(_article, 1, 0);
            ContentPanel.Controls.Add(layout);

            _chapters.DrawItem += DrawChapter;
            _chapters.Items.AddRange(HelpCatalog.Chapters);
            _chapters.SelectedIndexChanged += (_, _) =>
            {
                if (_chapters.SelectedItem is not HelpChapter chapter) return;
                HeaderLabel.Text = chapter.Title;
                _article.ShowSections(chapter.Sections);
            };
            CancelButton = (Button)BottomActionPanel.Controls[0];
            SelectTopic(topic);
        }

        internal void SelectTopic(HelpTopic topic)
        {
            int index = Array.FindIndex(HelpCatalog.Chapters, chapter => chapter.Topic == topic);
            _chapters.SelectedIndex = Math.Max(0, index);
        }

        private void DrawChapter(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            e.DrawBackground();
            Rectangle bounds = Rectangle.Inflate(e.Bounds, -6, 0);
            TextRenderer.DrawText(e.Graphics, _chapters.Items[e.Index].ToString(), e.Font ?? _chapters.Font,
                bounds, e.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.DrawFocusRectangle();
        }
    }

    internal sealed class FirstStartHelpForm : TaskWorkFormBase
    {
        internal FirstStartHelpForm(Action acknowledge) : base("Kurzhilfe zum ersten Start")
        {
            HeaderLabel.Text = "Erste Schritte im TherapieTerminPlaner";
            MinimumSize = new Size(590, 470);
            Size = new Size(770, 720);
            MaximizeBox = false;
            Load += (_, _) => FitTaskWindowToWorkArea();
            HelpArticleView article = new();
            ContentPanel.Controls.Add(article);
            article.ShowSections(HelpCatalog.FirstStart);

            Button later = (Button)BottomActionPanel.Controls[0];
            later.Text = "Später lesen";
            CancelButton = later;
            Button read = new() { Text = "Ich habe die Kurzhilfe gelesen", Width = 235 };
            read.Click += (_, _) =>
            {
                try
                {
                    acknowledge();
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    MessageBox.Show(this, "Die Bestätigung konnte nicht gespeichert werden.\n\n" + error.Message,
                        "Kurzhilfe", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            AddBottomActionButton(read);
        }
    }
}
