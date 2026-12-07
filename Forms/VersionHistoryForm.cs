namespace TherapieTerminPlaner
{
    internal sealed class VersionHistoryForm : Form
    {
        private readonly bool _privateChannel;
        private readonly CancellationTokenSource _lifetime = new();
        private readonly ListBox _releases = new() { Dock = DockStyle.Fill, FormattingEnabled = true, AccessibleName = "Veröffentlichte Versionen" };
        private readonly TextBox _notes = new()
        {
            Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
            BackColor = SystemColors.Window, AccessibleName = "Versionshinweise"
        };
        private readonly Button _reload = new() { Text = "Historie neu laden", AutoSize = true };
        private readonly Label _status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

        public VersionHistoryForm(bool privateChannel)
        {
            _privateChannel = privateChannel;
            Text = "Version & Historie";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(920, 600);
            MinimumSize = new Size(620, 380);

            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            layout.Controls.Add(new Label
            {
                Text = $"Installierte Version {ReleaseUpdater.InstalledVersion.ToString(3)}",
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 15, FontStyle.Bold)
            }, 0, 0);

            TableLayoutPanel history = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            history.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
            history.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Control releasesCard = TaskWorkFormBase.CreateTaskCard("Versionen", Color.FromArgb(79, 119, 196), _releases);
            releasesCard.Margin = new Padding(0, 0, 10, 0);
            history.Controls.Add(releasesCard, 0, 0);
            history.Controls.Add(TaskWorkFormBase.CreateTaskCard("Versionshinweise", Color.FromArgb(79, 119, 196), _notes), 1, 0);
            layout.Controls.Add(history, 0, 1);

            TableLayoutPanel footer = new() { Dock = DockStyle.Fill, ColumnCount = 3 };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Button close = new() { Text = "Schließen", AutoSize = true, Anchor = AnchorStyles.Left, DialogResult = DialogResult.Cancel };
            _reload.Anchor = AnchorStyles.Left;
            footer.Controls.Add(_status, 0, 0);
            footer.Controls.Add(_reload, 1, 0);
            footer.Controls.Add(close, 2, 0);
            layout.Controls.Add(footer, 0, 2);
            Controls.Add(layout);
            CancelButton = close;

            _releases.Format += (_, e) =>
            {
                if (e.ListItem is ReleaseHistoryEntry release)
                    e.Value = release.PublishedAt is { } date ? $"{release.Tag}   {date.ToLocalTime():dd.MM.yyyy}" : release.Tag;
            };
            _releases.SelectedIndexChanged += (_, _) => ShowNotes();
            Shown += async (_, _) => await LoadHistoryAsync();
            _reload.Click += async (_, _) => await LoadHistoryAsync();
            Disposed += (_, _) =>
            {
                _lifetime.Cancel();
                _lifetime.Dispose();
            };
        }

        private async Task LoadHistoryAsync()
        {
            _reload.Enabled = false;
            _status.Text = "Versionshistorie wird geladen …";
            try
            {
                using CancellationTokenSource request = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
                request.CancelAfter(TimeSpan.FromSeconds(45));
                IReadOnlyList<ReleaseHistoryEntry> history = await new ReleaseUpdater(_privateChannel).LoadHistoryAsync(request.Token);
                if (IsDisposed) return;
                _releases.Items.Clear();
                _releases.Items.AddRange(history.ToArray());
                if (_releases.Items.Count > 0) _releases.SelectedIndex = 0;
                _status.Text = history.Count == 0 ? "Keine veröffentlichten Versionen vorhanden." : "";
            }
            catch (Exception error) when (error is HttpRequestException or IOException or InvalidOperationException or
                System.Text.Json.JsonException or KeyNotFoundException or OperationCanceledException)
            {
                if (!IsDisposed)
                    _status.Text = error is OperationCanceledException ? "Versionshistorie konnte nicht rechtzeitig geladen werden." : error.Message;
            }
            finally
            {
                if (!IsDisposed) _reload.Enabled = true;
            }
        }

        private void ShowNotes()
        {
            _notes.Text = _releases.SelectedItem is ReleaseHistoryEntry release
                ? (release.Title + "\n\n" + (string.IsNullOrWhiteSpace(release.Notes) ? "Keine Versionshinweise vorhanden." : release.Notes)).ReplaceLineEndings()
                : "";
            _notes.Select(0, 0);
            _notes.ScrollToCaret();
        }
    }
}
