using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;

namespace TherapieTerminPlaner
{
    /// <summary>Antwortentwurf für eine Posteingangsnachricht (MailReplyDraftForm).</summary>
    internal sealed class MailReplyDraftWindow : Window
    {
        private readonly PracticeEntry? _practice;
        private readonly string _recipientAddress;
        private readonly MailHistoryEntry _sourceEntry;
        private readonly AppSettingsStore _settingsStore = new();
        private readonly List<string> _availableAttachments = new();
        private readonly List<string> _attachments = new();
        private readonly TextBox txtSubject = new();
        private readonly TextBox txtBody = Ui.MultiLineBox();
        private readonly ListBox lstAvailableAttachments = new();
        private readonly ListBox lstAttachments = new();

        public MailHistoryEntry DraftEntry { get; private set; } = new();

        public MailReplyDraftWindow(PracticeEntry? practice, MailHistoryEntry sourceEntry, string? recipientAddress = null)
        {
            _practice = practice;
            _sourceEntry = sourceEntry;
            _recipientAddress = recipientAddress ?? practice?.Email ?? "";

            Title = $"Antwort an {_recipientAddress}";
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            MinWidth = 760;
            MinHeight = 560;
            Width = 900;
            Height = 680;

            Grid root = Ui.Grid("36,*,140,44", "110,*,185");
            root.Margin = new Thickness(12);
            txtSubject.Text = CreateReplySubject(_sourceEntry.Subject);
            txtBody.Text = "\r\n\r\n--- Ursprüngliche Nachricht ---\r\n" + _sourceEntry.BodyText;
            txtBody.Margin = new Thickness(0, 4);

            FuncDataTemplate<string> fileNameTemplate = new((path, _) => new TextBlock { Text = Path.GetFileName(path ?? "") });
            lstAvailableAttachments.ItemTemplate = fileNameTemplate;
            lstAttachments.ItemTemplate = fileNameTemplate;
            lstAvailableAttachments.DoubleTapped += (_, _) => AddSelectedAvailableAttachment();

            Button btnAdd = new() { Content = "Aus Liste hinzufügen", HorizontalAlignment = HorizontalAlignment.Stretch };
            Button btnBrowse = new() { Content = "Datei auswählen", HorizontalAlignment = HorizontalAlignment.Stretch };
            Button btnRemove = new() { Content = "Anhang entfernen", HorizontalAlignment = HorizontalAlignment.Stretch };
            btnAdd.Click += (_, _) => AddSelectedAvailableAttachment();
            btnBrowse.Click += async (_, _) => await BrowseAttachmentAsync();
            btnRemove.Click += (_, _) =>
            {
                if (lstAttachments.SelectedItem is string selected)
                {
                    _attachments.Remove(selected);
                    RefreshLists();
                }
            };
            StackPanel attachmentButtons = new() { Spacing = 4, Margin = new Thickness(8, 0, 0, 0) };
            attachmentButtons.Children.Add(btnAdd);
            attachmentButtons.Children.Add(btnBrowse);
            attachmentButtons.Children.Add(btnRemove);

            Grid lists = Ui.Grid("Auto,*", "*,8,*");
            lists.Add(Ui.Text("Standardordner und Praxisdokumente", wrap: false));
            lists.Add(lstAvailableAttachments, 1);
            lists.Add(Ui.Text("Ausgewählt", wrap: false), 0, 2);
            lists.Add(lstAttachments, 1, 2);

            Button btnQueue = new() { Content = "Antwort senden", Width = 175 };
            Button btnCancel = new() { Content = "Abbrechen", Width = 105, IsCancel = true };
            btnQueue.Click += async (_, _) => await QueueAsync();
            btnCancel.Click += (_, _) => Close(false);
            StackPanel bottom = Ui.Row(8, btnQueue, btnCancel);
            bottom.HorizontalAlignment = HorizontalAlignment.Right;

            root.Add(Ui.RequiredLabel("Betreff"));
            root.Add(txtSubject, 0, 1, 1, 2);
            TextBlock textLabel = Ui.RequiredLabel("Text");
            textLabel.VerticalAlignment = VerticalAlignment.Top;
            root.Add(textLabel, 1);
            root.Add(txtBody, 1, 1, 1, 2);
            TextBlock attachmentLabel = Ui.Text("Verfügbare Anhänge");
            attachmentLabel.VerticalAlignment = VerticalAlignment.Top;
            root.Add(attachmentLabel, 2);
            root.Add(lists, 2, 1);
            root.Add(attachmentButtons, 2, 2);
            root.Add(bottom, 3, 1, 1, 2);
            Content = root;

            LoadAvailableAttachments();
        }

        private async Task QueueAsync()
        {
            if (string.IsNullOrWhiteSpace(txtSubject.Text) || string.IsNullOrWhiteSpace(txtBody.Text))
            {
                await Dialogs.ShowAsync(this, "Bitte Betreff und Nachrichtentext ausfüllen.", "Antwort vorbereiten");
                return;
            }

            DraftEntry = new MailHistoryEntry
            {
                PracticeKey = _practice == null ? "" : MailHistoryStore.CreatePracticeKey(_practice),
                PracticeName = _practice?.Name ?? "",
                PracticeEmail = _practice?.Email ?? _recipientAddress,
                Direction = "Ausgehend geplant",
                MailType = "Individuelle Antwort",
                From = "",
                To = _recipientAddress,
                Subject = txtSubject.Text.Trim(),
                BodyText = txtBody.Text ?? "",
                SentOrReceivedAt = DateTextFormatter.FormatDate(DateTime.Today),
                SortTimestamp = DateTextFormatter.FormatSortTimestamp(DateTime.Now),
                AttachmentFileNames = _attachments.Select(Path.GetFileName).Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!).ToList(),
                AttachmentPaths = _attachments.ToList(),
                ReplyToHistoryEntryId = _sourceEntry.Id,
                InReplyToMessageId = _sourceEntry.SourceMessageId,
                IsQueuedForSend = true
            };
            Close(true);
        }

        private void LoadAvailableAttachments()
        {
            _availableAttachments.Clear();
            AppSettings settings = _settingsStore.Load();
            AddFromFolder(settings.Workflow.DefaultAttachmentFolderPath);
            if (_practice != null) AddFromFolder(AppPaths.GetPracticeDocumentsFolderPath(_practice));
            foreach (string attachmentPath in _sourceEntry.AttachmentPaths.Where(File.Exists)) AddAvailable(attachmentPath);
            RefreshLists();
        }

        private void AddFromFolder(string folderPath)
        {
            foreach (string filePath in AttachmentPolicy.GetAllowedFilesFromFolder(folderPath)) AddAvailable(filePath);
        }

        private void AddAvailable(string filePath)
        {
            if (AttachmentPolicy.IsAllowedAttachmentPath(filePath) && File.Exists(filePath) && !_availableAttachments.Contains(filePath))
            {
                _availableAttachments.Add(filePath);
            }
        }

        private void AddSelectedAvailableAttachment()
        {
            if (lstAvailableAttachments.SelectedItem is string selected) AddReplyAttachment(selected);
        }

        private async Task BrowseAttachmentAsync()
        {
            string defaultFolderPath = _settingsStore.Load().Workflow.DefaultAttachmentFolderPath;
            List<string> files = await Dialogs.OpenFilesAsync(this, "Anhänge auswählen", true,
                Directory.Exists(defaultFolderPath) ? defaultFolderPath : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Dialogs.AttachmentFiles);
            foreach (string file in files) AddReplyAttachment(file);
        }

        private void AddReplyAttachment(string fileName)
        {
            if (AttachmentPolicy.IsAllowedAttachmentPath(fileName) && File.Exists(fileName) && !_attachments.Contains(fileName))
            {
                _attachments.Add(fileName);
                RefreshLists();
            }
        }

        private void RefreshLists()
        {
            lstAvailableAttachments.ItemsSource = _availableAttachments.ToList();
            lstAttachments.ItemsSource = _attachments.ToList();
        }

        private static string CreateReplySubject(string subject) =>
            subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? subject : "Re: " + subject;
    }
}
