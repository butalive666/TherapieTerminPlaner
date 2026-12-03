namespace TherapieTerminPlaner
{
    internal sealed class SentMailControl : UserControl
    {
        private readonly DataGridView _messages = new()
        {
            Dock = DockStyle.Fill, ReadOnly = true, RowHeadersVisible = false, MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, BackgroundColor = SystemColors.Window
        };
        private readonly TextBox _preview = new()
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            BackColor = SystemColors.Window, AccessibleName = "Gesendete Mail im Klartext"
        };
        private bool _loading;

        internal SentMailControl()
        {
            Dock = DockStyle.Fill;
            _messages.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Gesendet", Width = 150, SortMode = DataGridViewColumnSortMode.NotSortable
            });
            _messages.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "An", Width = 255, SortMode = DataGridViewColumnSortMode.NotSortable
            });
            _messages.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Betreff", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });

            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            layout.Controls.Add(_messages, 0, 0);
            layout.Controls.Add(_preview, 0, 1);
            Controls.Add(layout);
            _messages.CurrentCellChanged += (_, _) => { if (!_loading) ShowSelectedMessage(); };
        }

        internal void ShowMessages(IReadOnlyList<MailHistoryEntry> history)
        {
            string? previous = (_messages.CurrentRow?.Tag as MailHistoryEntry)?.Id;
            _loading = true;
            try
            {
                _messages.Rows.Clear();
                DataGridViewRow? selected = null;
                foreach (MailHistoryEntry entry in history)
                {
                    int row = _messages.Rows.Add(FormatDate(entry), entry.To, entry.Subject);
                    _messages.Rows[row].Tag = entry;
                    if (entry.Id == previous) selected = _messages.Rows[row];
                }

                if (_messages.Rows.Count > 0) _messages.CurrentCell = (selected ?? _messages.Rows[0]).Cells[0];
            }
            finally
            {
                _loading = false;
            }
            ShowSelectedMessage();
        }

        private void ShowSelectedMessage()
        {
            if (_messages.CurrentRow?.Tag is not MailHistoryEntry message)
            {
                _preview.Text = "Keine gesendeten Nachrichten.";
                return;
            }

            List<string> lines =
            [
                message.Subject,
                $"Von: {message.From}",
                $"An: {message.To}",
                $"Gesendet: {FormatDate(message)}"
            ];
            if (message.AttachmentFileNames is { Count: > 0 })
                lines.Add("Anhänge: " + string.Join(", ", message.AttachmentFileNames));
            lines.Add("");
            lines.Add((message.BodyText ?? "").ReplaceLineEndings("\r\n"));
            _preview.Text = string.Join("\r\n", lines);
            _preview.Select(0, 0);
        }

        private static string FormatDate(MailHistoryEntry message) =>
            DateTextFormatter.ParseSortTimestamp(message.SortTimestamp)?.ToString("dd.MM.yyyy HH:mm")
            ?? message.SentOrReceivedAt;
    }
}
