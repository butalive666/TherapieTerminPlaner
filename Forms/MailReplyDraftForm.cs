using System.ComponentModel;

namespace TherapieTerminPlaner
{
    public class MailReplyDraftForm : Form
    {
        private readonly PracticeEntry? _practice;
        private readonly string _recipientAddress;
        private readonly MailHistoryEntry _sourceEntry;
        private readonly AppSettingsStore _settingsStore = new();
        private readonly BindingList<string> _availableAttachments = new();
        private readonly BindingList<string> _attachments = new();

        private TextBox txtSubject = null!;
        private TextBox txtBody = null!;
        private ListBox lstAvailableAttachments = null!;
        private ListBox lstAttachments = null!;

        public MailHistoryEntry DraftEntry { get; private set; } = new();

        public MailReplyDraftForm(PracticeEntry? practice, MailHistoryEntry sourceEntry, string? recipientAddress = null)
        {
            _practice = practice;
            _sourceEntry = sourceEntry;
            _recipientAddress = recipientAddress ?? practice?.Email ?? "";

            InitializeComponent();
            LoadAvailableAttachments();
        }

        private void InitializeComponent()
        {
            Text = $"Antwort an {_recipientAddress}";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(760, 560);
            Size = new Size(900, 680);

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 5,
                Padding = new Padding(12)
            };

            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 185));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

            txtSubject = new TextBox
            {
                Dock = DockStyle.Fill,
                Text = CreateReplySubject(_sourceEntry.Subject)
            };

            txtBody = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                Text = "\r\n\r\n--- Ursprüngliche Nachricht ---\r\n" + _sourceEntry.BodyText
            };

            lstAvailableAttachments = new ListBox
            {
                Dock = DockStyle.Fill,
                FormattingEnabled = true,
                DataSource = _availableAttachments
            };

            lstAvailableAttachments.Format += (_, e) =>
            {
                if (e.ListItem is string filePath)
                {
                    e.Value = Path.GetFileName(filePath);
                }
            };

            lstAvailableAttachments.DoubleClick += (_, _) => AddSelectedAvailableAttachment();

            lstAttachments = new ListBox
            {
                Dock = DockStyle.Fill,
                FormattingEnabled = true,
                DataSource = _attachments
            };

            lstAttachments.Format += (_, e) =>
            {
                if (e.ListItem is string filePath)
                {
                    e.Value = Path.GetFileName(filePath);
                }
            };

            Button btnAddAttachment = new()
            {
                Text = "Aus Liste hinzufügen",
                Dock = DockStyle.Top,
                Height = 30
            };

            Button btnBrowseAttachment = new()
            {
                Text = "Datei auswählen",
                Dock = DockStyle.Top,
                Height = 30
            };

            Button btnRemoveAttachment = new()
            {
                Text = "Anhang entfernen",
                Dock = DockStyle.Top,
                Height = 30
            };

            btnAddAttachment.Click += (_, _) => AddSelectedAvailableAttachment();
            btnBrowseAttachment.Click += btnBrowseAttachment_Click;
            btnRemoveAttachment.Click += btnRemoveAttachment_Click;

            Panel attachmentButtons = new() { Dock = DockStyle.Fill };
            attachmentButtons.Controls.Add(btnRemoveAttachment);
            attachmentButtons.Controls.Add(btnBrowseAttachment);
            attachmentButtons.Controls.Add(btnAddAttachment);

            Panel bottomButtons = new() { Dock = DockStyle.Fill };

            Button btnQueue = new()
            {
                Text = "Antwort senden",
                Size = new Size(175, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            Button btnCancel = new()
            {
                Text = "Abbrechen",
                Size = new Size(105, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            btnQueue.Click += btnQueue_Click;
            btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            bottomButtons.Controls.Add(btnQueue);
            bottomButtons.Controls.Add(btnCancel);
            bottomButtons.Resize += (_, _) =>
            {
                btnCancel.Location = new Point(bottomButtons.Width - btnCancel.Width, 7);
                btnQueue.Location = new Point(btnCancel.Left - btnQueue.Width - 8, 7);
            };

            root.Controls.Add(CreateLabel("Betreff"), 0, 0);
            root.Controls.Add(txtSubject, 1, 0);
            root.SetColumnSpan(txtSubject, 2);

            root.Controls.Add(CreateLabel("Text"), 0, 1);
            root.Controls.Add(txtBody, 1, 1);
            root.SetColumnSpan(txtBody, 2);

            root.Controls.Add(CreateLabel("Verfügbare Anhänge"), 0, 2);
            root.Controls.Add(BuildAttachmentListsPanel(), 1, 2);
            root.Controls.Add(attachmentButtons, 2, 2);
            root.Controls.Add(bottomButtons, 1, 4);
            root.SetColumnSpan(bottomButtons, 2);

            Controls.Add(root);
        }

        private Control BuildAttachmentListsPanel()
        {
            SplitContainer split = new()
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterDistance = 330
            };

            GroupBox availableGroup = new()
            {
                Text = "Standardordner und Praxisdokumente",
                Dock = DockStyle.Fill,
                Padding = new Padding(6)
            };

            GroupBox selectedGroup = new()
            {
                Text = "Ausgewählt",
                Dock = DockStyle.Fill,
                Padding = new Padding(6)
            };

            availableGroup.Controls.Add(lstAvailableAttachments);
            selectedGroup.Controls.Add(lstAttachments);

            split.Panel1.Controls.Add(availableGroup);
            split.Panel2.Controls.Add(selectedGroup);

            return split;
        }

        private void btnQueue_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtSubject.Text) || string.IsNullOrWhiteSpace(txtBody.Text))
            {
                MessageBox.Show("Bitte Betreff und Nachrichtentext ausfüllen.", "Antwort vorbereiten", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                BodyText = txtBody.Text,
                SentOrReceivedAt = DateTextFormatter.FormatDate(DateTime.Today),
                SortTimestamp = DateTextFormatter.FormatSortTimestamp(DateTime.Now),
                AttachmentFileNames = _attachments
                    .Select(Path.GetFileName)
                    .Where(fileName => !string.IsNullOrWhiteSpace(fileName))
                    .Select(fileName => fileName!)
                    .ToList(),
                AttachmentPaths = _attachments.ToList(),
                ReplyToHistoryEntryId = _sourceEntry.Id,
                InReplyToMessageId = _sourceEntry.SourceMessageId,
                IsQueuedForSend = true
            };

            DialogResult = DialogResult.OK;
            Close();
        }

        private void LoadAvailableAttachments()
        {
            _availableAttachments.Clear();

            AppSettings settings = _settingsStore.Load();
            AddAvailableAttachmentsFromFolder(settings.Workflow.DefaultAttachmentFolderPath);
            if (_practice != null)
            {
                AddAvailableAttachmentsFromFolder(AppPaths.GetPracticeDocumentsFolderPath(_practice));
            }

            foreach (string attachmentPath in _sourceEntry.AttachmentPaths.Where(File.Exists))
            {
                AddAvailableAttachment(attachmentPath);
            }
        }

        private void AddAvailableAttachmentsFromFolder(string folderPath)
        {
            foreach (string filePath in AttachmentPolicy.GetAllowedFilesFromFolder(folderPath))
            {
                AddAvailableAttachment(filePath);
            }
        }

        private void AddAvailableAttachment(string filePath)
        {
            if (AttachmentPolicy.IsAllowedAttachmentPath(filePath) &&
                File.Exists(filePath) &&
                !_availableAttachments.Contains(filePath))
            {
                _availableAttachments.Add(filePath);
            }
        }

        private void AddSelectedAvailableAttachment()
        {
            if (lstAvailableAttachments.SelectedItem is string selectedAttachment)
            {
                AddReplyAttachment(selectedAttachment);
            }
        }

        private void btnBrowseAttachment_Click(object? sender, EventArgs e)
        {
            string defaultFolderPath = _settingsStore.Load().Workflow.DefaultAttachmentFolderPath;

            using OpenFileDialog dialog = new()
            {
                Title = "Anhänge auswählen",
                Filter = AttachmentPolicy.BuildOpenFileDialogFilter(),
                Multiselect = true,
                InitialDirectory = Directory.Exists(defaultFolderPath)
                    ? defaultFolderPath
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            foreach (string fileName in dialog.FileNames)
            {
                AddReplyAttachment(fileName);
            }
        }

        private void AddReplyAttachment(string fileName)
        {
            if (AttachmentPolicy.IsAllowedAttachmentPath(fileName) &&
                File.Exists(fileName) &&
                !_attachments.Contains(fileName))
            {
                _attachments.Add(fileName);
            }
        }

        private void btnRemoveAttachment_Click(object? sender, EventArgs e)
        {
            if (lstAttachments.SelectedItem is string selectedAttachment)
            {
                _attachments.Remove(selectedAttachment);
            }
        }

        private string CreateReplySubject(string subject)
        {
            if (subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase))
            {
                return subject;
            }

            return "Re: " + subject;
        }

        private Label CreateLabel(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }
    }
}
