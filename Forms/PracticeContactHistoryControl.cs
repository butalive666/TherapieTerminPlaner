namespace TherapieTerminPlaner
{
    internal sealed class PracticeContactHistoryControl : UserControl
    {
        private readonly MailHistoryStore _mailHistory = new();
        private readonly DataGridView _contacts = new()
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            BackgroundColor = SystemColors.Window,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable
        };
        private readonly Label _heading = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold)
        };
        private readonly TextBox _details = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, Multiline = true, ReadOnly = true,
            BackColor = SystemColors.Window, ScrollBars = ScrollBars.Vertical
        };
        private bool _loading;

        public PracticeContactHistoryControl()
        {
            _contacts.Columns.Add(new DataGridViewTextBoxColumn
                { HeaderText = "Datum", MinimumWidth = 75, FillWeight = 28, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable });
            _contacts.Columns.Add(new DataGridViewTextBoxColumn
                { HeaderText = "Kontakt", MinimumWidth = 80, FillWeight = 28, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable });
            _contacts.Columns.Add(new DataGridViewTextBoxColumn
                { HeaderText = "Betreff / Notiz", MinimumWidth = 95, FillWeight = 44, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable });
            _contacts.SelectionChanged += (_, _) =>
            {
                if (!_loading) ShowSelection();
            };

            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
            layout.Controls.Add(_contacts, 0, 0);
            layout.Controls.Add(_heading, 0, 1);
            layout.Controls.Add(_details, 0, 2);
            Controls.Add(layout);
        }

        public void SetPractice(PracticeEntry? practice)
        {
            List<PracticeContact> entries = practice == null ? [] :
                PracticeContactHistory.Build(_mailHistory.LoadForPractice(practice, includeLegacy: true), practice.Notizen);
            _loading = true;
            try
            {
                _contacts.Rows.Clear();
                foreach (PracticeContact contact in entries)
                {
                    int index = _contacts.Rows.Add(contact.DateText, contact.Channel, contact.Title);
                    _contacts.Rows[index].Tag = contact;
                }
                if (_contacts.Rows.Count > 0)
                {
                    var latest = _contacts.Rows[_contacts.Rows.Count - 1];
                    _contacts.CurrentCell = latest.Cells[0];
                    latest.Selected = true;
                }
            }
            finally
            {
                _loading = false;
            }
            ShowSelection();
        }

        public void FocusLatest()
        {
            if (_contacts.Rows.Count > 0) _contacts.Focus();
        }

        private void ShowSelection()
        {
            PracticeContact? contact = _contacts.SelectedRows.Count > 0
                ? _contacts.SelectedRows[0].Tag as PracticeContact
                : null;
            _heading.Text = contact?.Channel ?? "Keine Kontakte im Verlauf";
            _details.Text = contact?.Details.ReplaceLineEndings(Environment.NewLine) ?? "";
            _details.SelectionStart = 0;
            _details.ScrollToCaret();
        }
    }
}
