using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;

namespace TherapieTerminPlaner
{
    internal sealed class FeedbackContactWindow : TaskWorkWindowBase
    {
        private const string Recipient = "butalive666@googlemail.com";
        private readonly TextBox _message = Ui.MultiLineBox();
        private readonly TextBlock _status = Ui.Text(foreground: Ui.GrayText);
        private readonly Button _send = Ui.Button("Nachricht senden", 155);
        private bool _sending;

        internal FeedbackContactWindow() : base("Feedback & Kontakt")
        {
            Width = 690;
            Height = 480;
            MinWidth = 450;
            MinHeight = 320;
            AutomationProperties.SetName(_message, "Nachricht");

            Grid layout = Ui.Grid("*,Auto");
            layout.Add(CreateTaskCard("Nachricht", Ui.Rgb(79, 119, 196), _message));
            _status.Margin = new Thickness(0, 8, 0, 0);
            layout.Add(_status, 1);
            ContentPanel.Children.Add(layout);
            AddBottomActionButton(_send);
            CloseButton.IsCancel = true;
            _send.IsEnabled = false;
            _message.TextChanged += (_, _) => _send.IsEnabled = !_sending && !string.IsNullOrWhiteSpace(_message.Text);
            _send.Click += async (_, _) => await SendAsync();
            Closing += (_, args) => args.Cancel |= _sending;
        }

        private async Task SendAsync()
        {
            if (_sending || string.IsNullOrWhiteSpace(_message.Text)) return;
            _sending = true;
            _send.IsEnabled = false;
            _message.IsReadOnly = true;
            _status.Text = "Nachricht wird gesendet …";
            try
            {
                MailSettings settings = new AppSettingsStore().Load().Mail;
                string password = MailService.GetConfiguredSmtpPassword(settings);
                var mail = new MailService();
                using var message = mail.CreateMessage(settings, "", Recipient, "Feedback zum TherapieTerminPlaner", _message.Text.Trim());
                await mail.SendMessageAsync(settings, password, message);
                _message.Clear();
                _status.Text = "Nachricht gesendet.";
            }
            catch (LocalMailClientCancelledException)
            {
                _status.Text = "Versand abgebrochen.";
            }
            catch (Exception error)
            {
                _status.Text = "";
                string message = error.Message.Replace(Recipient, "die Feedback-Adresse", StringComparison.OrdinalIgnoreCase);
                await Dialogs.ShowAsync(this, message, "Feedback konnte nicht gesendet werden", DialogIcon.Warning);
            }
            finally
            {
                _sending = false;
                _message.IsReadOnly = false;
                _send.IsEnabled = !string.IsNullOrWhiteSpace(_message.Text);
            }
        }
    }

    internal sealed class VersionHistoryWindow : TaskWorkWindowBase
    {
        internal VersionHistoryWindow() : base("Version & Historie")
        {
            Width = 920;
            Height = 600;
            MinWidth = 600;
            MinHeight = 380;
            CloseButton.IsCancel = true;

            var assembly = typeof(VersionHistoryWindow).Assembly;
            HeaderLabel.Text = $"Installierte Version {assembly.GetName().Version?.ToString(3)}";
            IReadOnlyList<VersionNote> entries = LoadHistory();
            ListBox versions = new() { ItemsSource = entries };
            TextBox notes = Ui.MultiLineBox(readOnly: true);
            AutomationProperties.SetName(notes, "Versionshinweise");
            versions.SelectionChanged += (_, _) =>
            {
                notes.Text = (versions.SelectedItem as VersionNote)?.Notes ?? "";
                notes.CaretIndex = 0;
            };

            Grid history = Ui.Grid("*", "210,8,*");
            history.Add(CreateTaskCard("Versionen", Ui.Rgb(79, 119, 196), versions));
            history.Add(CreateTaskCard("Versionshinweise", Ui.Rgb(79, 119, 196), notes), 0, 2);
            ContentPanel.Children.Add(history);
            if (entries.Count > 0) versions.SelectedIndex = 0;
            else notes.Text = "Keine Versionshinweise vorhanden.";
        }

        private static IReadOnlyList<VersionNote> LoadHistory()
        {
            using Stream? stream = typeof(VersionHistoryWindow).Assembly
                .GetManifestResourceStream("TherapieTerminPlaner.VersionHistory.md");
            if (stream == null) return [];

            using var reader = new StreamReader(stream);
            string changelog = reader.ReadToEnd().ReplaceLineEndings("\n");
            return changelog.Split("\n## ", StringSplitOptions.RemoveEmptyEntries)
                .Skip(1)
                .Select(section => section.Split('\n', 2))
                .Select(parts => new VersionNote(parts[0].Trim(), parts.Length == 2 ? parts[1].Trim().Replace("**", "") : ""))
                .ToArray();
        }

        private sealed record VersionNote(string Title, string Notes)
        {
            public override string ToString() => Title;
        }
    }
}
