namespace TherapieTerminPlaner
{
    internal sealed class FeedbackContactForm : Form
    {
        private const string Recipient = "butalive666@googlemail.com";
        private readonly TextBox _message = new()
        {
            Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, AccessibleName = "Nachricht"
        };
        private readonly Button _send = new() { Text = "Nachricht senden", AutoSize = true, Enabled = false };
        private readonly Label _status = new() { Dock = DockStyle.Fill, AutoEllipsis = true };
        private bool _sending;

        public FeedbackContactForm()
        {
            Text = "Feedback & Kontakt";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(690, 480);
            MinimumSize = new Size(450, 320);

            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(12) };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(TaskWorkFormBase.CreateTaskCard("Nachricht", Color.FromArgb(79, 119, 196), _message), 0, 0);
            _status.AutoSize = true;
            layout.Controls.Add(_status, 0, 1);

            FlowLayoutPanel actions = new() { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            Button close = new() { Text = "Schließen", AutoSize = true, DialogResult = DialogResult.Cancel };
            actions.Controls.Add(close);
            actions.Controls.Add(_send);
            layout.Controls.Add(actions, 0, 2);
            Controls.Add(layout);
            CancelButton = close;

            _message.TextChanged += (_, _) => _send.Enabled = !_sending && !string.IsNullOrWhiteSpace(_message.Text);
            _send.Click += async (_, _) => await SendAsync();
            FormClosing += (_, e) => e.Cancel |= _sending;
        }

        private async Task SendAsync()
        {
            if (_sending || string.IsNullOrWhiteSpace(_message.Text)) return;
            _sending = true;
            _send.Enabled = false;
            _message.ReadOnly = true;
            _status.ForeColor = SystemColors.ControlText;
            _status.Text = "Nachricht wird gesendet …";
            try
            {
                MailSettings settings = new AppSettingsStore().Load().Mail;
                string password = MailService.GetConfiguredSmtpPassword(settings);
                MailService mail = new();
                using var message = mail.CreateMessage(settings, "", Recipient, "Feedback zum TherapieTerminPlaner", _message.Text.Trim());
                await mail.SendMessageAsync(settings, password, message);
                _message.Clear();
                _status.Text = "Nachricht gesendet.";
            }
            catch (Exception error)
            {
                _status.Text = "";
                string details = error.Message.Replace(Recipient, "die Feedback-Adresse", StringComparison.OrdinalIgnoreCase);
                MessageBox.Show(this, details, "Feedback konnte nicht gesendet werden", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _sending = false;
                _message.ReadOnly = false;
                _send.Enabled = !string.IsNullOrWhiteSpace(_message.Text);
            }
        }
    }
}
