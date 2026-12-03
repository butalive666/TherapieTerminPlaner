namespace TherapieTerminPlaner
{
    internal sealed class MailDebugForm : Form
    {
        private readonly ComboBox _filter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 135 };
        private readonly CheckBox _follow = new() { Text = "Automatisch scrollen", AutoSize = true, Checked = true };
        private readonly Button _copy = new() { Text = "Kopieren", AutoSize = true };
        private readonly RichTextBox _log = new()
        {
            Dock = DockStyle.Fill, ReadOnly = true, WordWrap = false, DetectUrls = false,
            BackColor = SystemColors.Window, ScrollBars = RichTextBoxScrollBars.Both
        };
        private readonly System.Windows.Forms.Timer _timer = new() { Interval = 350 };
        private long _revision = -1;
        private MailDebugEntry[] _entries = [];

        public MailDebugForm()
        {
            Text = "Mail-Debug";
            Size = new Size(1010, 520);
            MinimumSize = new Size(610, 300);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;

            Button clear = new() { Text = "Protokoll leeren", AutoSize = true };
            _filter.Items.Add("Alle Ereignisse");
            foreach (MailDebugArea area in Enum.GetValues<MailDebugArea>()) _filter.Items.Add(area);
            _filter.SelectedIndex = 0;

            FlowLayoutPanel toolbar = new() { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(4) };
            toolbar.Controls.AddRange(new Control[] { _filter, _follow, _copy, clear });
            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(toolbar, 0, 0);
            layout.Controls.Add(_log, 0, 1);
            Controls.Add(layout);

            _filter.SelectedIndexChanged += (_, _) => RenderEntries();
            _follow.CheckedChanged += (_, _) => { if (_follow.Checked) ScrollToEnd(); };
            _copy.Click += (_, _) =>
            {
                if (_log.TextLength == 0) return;
                try { Clipboard.SetText(_log.SelectionLength > 0 ? _log.SelectedText : _log.Text); }
                catch (System.Runtime.InteropServices.ExternalException)
                {
                    MessageBox.Show(this, "Die Zwischenablage ist gerade belegt.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
            clear.Click += (_, _) =>
            {
                MailDiagnostics.Clear();
                RefreshEntries();
            };

            _timer.Tick += (_, _) => RefreshEntries();
            Shown += (_, _) =>
            {
                RefreshEntries();
                _timer.Start();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }

        private void RefreshEntries()
        {
            if (MailDiagnostics.ReadIfChanged(ref _revision) is { } snapshot)
            {
                _entries = snapshot;
                RenderEntries();
            }
        }

        private void RenderEntries()
        {
            int selectionStart = _log.SelectionStart;
            int selectionLength = _log.SelectionLength;
            IEnumerable<MailDebugEntry> visible = _filter.SelectedItem is MailDebugArea area
                ? _entries.Where(entry => entry.Area == area)
                : _entries;
            _log.Text = string.Join(Environment.NewLine, visible);
            _copy.Enabled = _log.TextLength > 0;
            if (_follow.Checked && selectionLength == 0)
            {
                ScrollToEnd();
            }
            else
            {
                int start = Math.Min(selectionStart, _log.TextLength);
                _log.Select(start, Math.Min(selectionLength, _log.TextLength - start));
                _log.ScrollToCaret();
            }
        }

        private void ScrollToEnd()
        {
            _log.Select(_log.TextLength, 0);
            _log.ScrollToCaret();
        }
    }
}
