namespace TherapieTerminPlaner
{
    public class MailHistoryViewForm : Form
    {
        private readonly MailHistoryEntry _entry;

        public MailHistoryViewForm(MailHistoryEntry entry)
        {
            _entry = entry;
            InitializeComponent();
        }

        private void InitializeComponent()
        {
            Text = "Mail lesen";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(720, 520);
            Size = new Size(860, 650);

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

            Label header = new()
            {
                Text = $"{_entry.Direction} | {_entry.SentOrReceivedAt}",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };

            TextBox subject = new()
            {
                Text = _entry.Subject,
                Dock = DockStyle.Fill,
                ReadOnly = true
            };

            TextBox body = new()
            {
                Text = _entry.BodyText,
                Dock = DockStyle.Fill,
                ReadOnly = true,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical
            };

            Panel buttons = new() { Dock = DockStyle.Fill };

            Button btnReply = new()
            {
                Text = "Antwort verfassen",
                Size = new Size(135, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Visible = string.Equals(_entry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase)
            };

            Button btnClose = new()
            {
                Text = "Schließen",
                Size = new Size(105, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            btnReply.Click += (_, _) =>
            {
                DialogResult = DialogResult.OK;
                Close();
            };

            btnClose.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            buttons.Controls.Add(btnReply);
            buttons.Controls.Add(btnClose);
            buttons.Resize += (_, _) =>
            {
                btnClose.Location = new Point(buttons.Width - btnClose.Width, 7);
                btnReply.Location = new Point(btnClose.Left - btnReply.Width - 8, 7);
                btnReply.Visible = string.Equals(_entry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase);
            };

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(subject, 0, 1);
            root.Controls.Add(body, 0, 2);
            root.Controls.Add(buttons, 0, 3);

            Controls.Add(root);
        }
    }
}
