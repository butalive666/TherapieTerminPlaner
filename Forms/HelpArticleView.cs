namespace TherapieTerminPlaner
{
    internal sealed class HelpArticleView : Panel
    {
        internal static readonly Color Accent = Color.FromArgb(107, 145, 198);
        private readonly Font _readingFont = new(SystemFonts.DefaultFont.FontFamily, 10.5f);
        private readonly Panel _stack = new() { Dock = DockStyle.Top, Margin = Padding.Empty };
        private readonly List<SectionView> _sections = [];

        internal HelpArticleView()
        {
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            AutoScroll = true;
            AccessibleName = "Hilfeinhalt";
            Controls.Add(_stack);
            SizeChanged += (_, _) => ResizeCards();
        }

        internal void ShowSections(IReadOnlyList<HelpSection> sections)
        {
            SuspendLayout();
            try
            {
                ClearCards();
                foreach (HelpSection section in sections)
                {
                    Image? image = LoadScreenshot(section.Screenshot);
                    if (image != null)
                    {
                        PictureBox picture = new()
                        {
                            Dock = DockStyle.Fill, Image = image, SizeMode = PictureBoxSizeMode.Zoom,
                            AccessibleName = section.Heading
                        };
                        LinkLabel zoom = new()
                        {
                            Text = "Screenshot vergrößern", Dock = DockStyle.Bottom, Height = 26,
                            TextAlign = ContentAlignment.BottomLeft, LinkBehavior = LinkBehavior.HoverUnderline
                        };
                        zoom.LinkClicked += (_, _) => ShowScreenshot(section.Heading, image);
                        Panel preview = new();
                        preview.Controls.Add(picture);
                        preview.Controls.Add(zoom);
                        AddCard(section.Heading, preview, "", image);
                    }
                    else if (section.Text.Length > 0)
                    {
                        Label body = new() { Text = section.Text, Font = _readingFont, UseMnemonic = false };
                        AddCard(section.Heading, body, section.Text, null);
                    }
                }
                ResizeCards();
            }
            finally
            {
                ResumeLayout();
            }
            AutoScrollPosition = Point.Empty;
        }

        private void AddCard(string title, Control content, string text, Image? image)
        {
            Control card = TaskWorkFormBase.CreateTaskCard(title, Accent, content);
            card.Dock = DockStyle.None;
            card.Margin = new Padding(0, 0, 0, TaskWorkFormBase.TaskSectionGap);
            _sections.Add(new SectionView(card, text, image));
            _stack.Controls.Add(card);
        }

        private void ResizeCards()
        {
            int width = Math.Max(170, ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 3);
            int contentWidth = Math.Max(120, width - 46);
            int top = 0;
            SuspendLayout();
            _stack.SuspendLayout();
            try
            {
                foreach (SectionView section in _sections)
                {
                    int height = section.Image is { } image
                        ? Math.Min(image.Height, contentWidth * image.Height / image.Width) + 26
                        : TextRenderer.MeasureText(section.Text, _readingFont, new Size(contentWidth, int.MaxValue),
                            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height + 4;
                    section.Card.SetBounds(0, top, width, height + 57);
                    top = section.Card.Bottom + TaskWorkFormBase.TaskSectionGap;
                }
                _stack.Height = top;
            }
            finally
            {
                _stack.ResumeLayout();
                ResumeLayout();
            }
        }

        private static Image? LoadScreenshot(string? fileName)
        {
            if (fileName == null) return null;
            using Stream? stream = typeof(HelpCatalog).Assembly
                .GetManifestResourceStream("TherapieTerminPlaner.Help.Screenshots." + fileName);
            if (stream == null) return null;
            using Image image = Image.FromStream(stream);
            return new Bitmap(image);
        }

        private void ShowScreenshot(string title, Image image)
        {
            Rectangle available = Screen.FromControl(this).WorkingArea;
            using Form preview = new()
            {
                Text = title,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(Math.Min(image.Width, available.Width - 70), Math.Min(image.Height, available.Height - 90)),
                ShowInTaskbar = false,
                KeyPreview = true
            };
            preview.Controls.Add(new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = image });
            preview.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) preview.Close(); };
            preview.ShowDialog(FindForm());
        }

        private void ClearCards()
        {
            foreach (SectionView section in _sections)
            {
                section.Card.Dispose();
                section.Image?.Dispose();
            }
            _sections.Clear();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearCards();
                _readingFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed record SectionView(Control Card, string Text, Image? Image);
    }
}
