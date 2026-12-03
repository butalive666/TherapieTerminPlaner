using System.ComponentModel;

namespace TherapieTerminPlaner
{
    public class PracticeDetailsForm : Form
    {
        private readonly PracticeEntry _practice;
        private readonly MailHistoryStore _mailHistoryStore = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly MailService _mailService = new();
        private readonly BindingList<MailHistoryEntry> _historyEntries = new();
        private readonly BindingList<string> _documentPaths = new();
        private readonly BindingList<string> _attachments = new();

        private TextBox txtName = null!;
        private TextBox txtTyp = null!;
        private TextBox txtEmail = null!;
        private TextBox txtPhone = null!;
        private TextBox txtWebsite = null!;
        private TextBox txtStrasse = null!;
        private TextBox txtPLZ = null!;
        private TextBox txtOrt = null!;
        private TextBox txtQuelle = null!;
        private ComboBox cmbStatus = null!;
        private TextBox txtErsteAnfrageAm = null!;
        private TextBox txtLetzteAnfrageAm = null!;
        private ComboBox cmbHatAntwort = null!;
        private TextBox txtLetzteAntwortAm = null!;
        private TextBox txtWartezeitOderTermin = null!;
        private TextBox txtNaechsteAktion = null!;
        private TextBox txtWiedervorlageAm = null!;
        private TextBox txtNotes = null!;
        private DataGridView dgvHistory = null!;
        private ListBox lstDocuments = null!;
        private Button btnOpenDocument = null!;
        private TextBox txtReplySubject = null!;
        private TextBox txtReplyBody = null!;
        private ListBox lstAttachments = null!;
        private Button btnAddAttachment = null!;
        private Button btnRemoveAttachment = null!;
        private Button btnSendReply = null!;
        private Button btnOpenMail = null!;
        private Button btnReplyToMail = null!;
        private Button btnSave = null!;
        private Button btnCancel = null!;

        public PracticeDetailsForm(PracticeEntry practice)
        {
            _practice = practice;

            InitializeComponent();
            InitializeStatusFields();
            InitializeHistoryGrid();
            LoadPracticeIntoForm();
            LoadHistory();
            LoadDocuments();
        }

        private void InitializeComponent()
        {
            Text = "Praxisdetails";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(980, 720);
            Size = new Size(1120, 820);

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 380));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            root.Controls.Add(BuildDetailsPanel(), 0, 0);
            root.Controls.Add(BuildMailPanel(), 0, 1);
            root.Controls.Add(BuildButtonPanel(), 0, 2);

            Controls.Add(root);
        }

        private Control BuildDetailsPanel()
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 10
            };

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            txtName = CreateTextBox();
            txtTyp = CreateTextBox();
            txtEmail = CreateTextBox();
            txtPhone = CreateTextBox();
            txtWebsite = CreateTextBox();
            txtStrasse = CreateTextBox();
            txtPLZ = CreateTextBox();
            txtOrt = CreateTextBox();
            txtQuelle = CreateTextBox();
            cmbStatus = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
            txtErsteAnfrageAm = CreateTextBox();
            txtLetzteAnfrageAm = CreateTextBox();
            cmbHatAntwort = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
            txtLetzteAntwortAm = CreateTextBox();
            txtWartezeitOderTermin = CreateTextBox();
            txtNaechsteAktion = CreateTextBox();
            txtWiedervorlageAm = CreateTextBox();
            txtNotes = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                WordWrap = true
            };

            AddRow(layout, 0, "Name", txtName, "Typ", txtTyp);
            AddRow(layout, 1, "E-Mail", txtEmail, "Telefon", txtPhone);
            AddRow(layout, 2, "Webseite", txtWebsite, "Quelle", txtQuelle);
            AddRow(layout, 3, "Straße", txtStrasse, "PLZ", txtPLZ);
            AddRow(layout, 4, "Ort", txtOrt, "Status", cmbStatus);
            AddRow(layout, 5, "Erstkontakt", txtErsteAnfrageAm, "Letzte Anfrage", txtLetzteAnfrageAm);
            AddRow(layout, 6, "Antwort?", cmbHatAntwort, "Letzte Antwort", txtLetzteAntwortAm);
            AddRow(layout, 7, "Wartezeit / Termin", txtWartezeitOderTermin, "Nächste Aktion", txtNaechsteAktion);
            AddRow(layout, 8, "Wiedervorlage", txtWiedervorlageAm, "", new Panel());
            AddFullWidthRow(layout, 9, "Notizen", txtNotes, 96);

            return layout;
        }

        private Control BuildMailPanel()
        {
            SplitContainer split = new()
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterDistance = 650
            };

            dgvHistory = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoGenerateColumns = false,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = SystemColors.Window
            };

            GroupBox historyGroup = new()
            {
                Text = "Mailverlauf",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };

            Panel toolbar = new()
            {
                Dock = DockStyle.Top,
                Height = 36
            };

            btnOpenMail = new Button
            {
                Text = "Mail öffnen",
                Location = new Point(0, 3),
                Size = new Size(105, 29)
            };

            btnReplyToMail = new Button
            {
                Text = "Antwort verfassen",
                Location = new Point(112, 3),
                Size = new Size(135, 29)
            };

            btnOpenMail.Click += (_, _) => OpenSelectedHistoryMail();
            btnReplyToMail.Click += (_, _) => QueueReplyForSelectedHistoryMail();

            toolbar.Controls.Add(btnOpenMail);
            toolbar.Controls.Add(btnReplyToMail);

            historyGroup.Controls.Add(dgvHistory);
            historyGroup.Controls.Add(toolbar);

            GroupBox documentsGroup = new()
            {
                Text = "Dokumente",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };

            Panel documentsToolbar = new()
            {
                Dock = DockStyle.Top,
                Height = 36
            };

            btnOpenDocument = new Button
            {
                Text = "Öffnen",
                Location = new Point(0, 3),
                Size = new Size(90, 29)
            };

            btnOpenDocument.Click += (_, _) => OpenSelectedDocument();

            lstDocuments = new ListBox
            {
                Dock = DockStyle.Fill,
                FormattingEnabled = true,
                DataSource = _documentPaths
            };

            lstDocuments.Format += (_, e) =>
            {
                if (e.ListItem is string filePath)
                {
                    e.Value = Path.GetFileName(filePath);
                }
            };

            lstDocuments.DoubleClick += (_, _) => OpenSelectedDocument();

            documentsToolbar.Controls.Add(btnOpenDocument);
            documentsGroup.Controls.Add(lstDocuments);
            documentsGroup.Controls.Add(documentsToolbar);

            split.Panel1.Controls.Add(historyGroup);
            split.Panel2.Controls.Add(documentsGroup);

            return split;
        }

        private Control BuildReplyPanel()
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 4
            };

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

            txtReplySubject = CreateTextBox();
            txtReplyBody = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true
            };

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

            btnAddAttachment = new Button { Text = "Anhang hinzufügen", Dock = DockStyle.Top, Height = 30 };
            btnRemoveAttachment = new Button { Text = "Anhang entfernen", Dock = DockStyle.Top, Height = 30 };
            btnSendReply = new Button { Text = "Antwort senden", Dock = DockStyle.Right, Width = 140 };

            btnAddAttachment.Click += btnAddAttachment_Click;
            btnRemoveAttachment.Click += btnRemoveAttachment_Click;
            btnSendReply.Click += btnSendReply_Click;

            Panel attachmentButtons = new() { Dock = DockStyle.Fill };
            attachmentButtons.Controls.Add(btnRemoveAttachment);
            attachmentButtons.Controls.Add(btnAddAttachment);

            layout.Controls.Add(CreateLabel("Betreff"), 0, 0);
            layout.Controls.Add(txtReplySubject, 1, 0);
            layout.Controls.Add(CreateLabel("Text"), 0, 1);
            layout.Controls.Add(txtReplyBody, 1, 1);
            layout.Controls.Add(CreateLabel("Anhänge"), 0, 2);
            layout.Controls.Add(lstAttachments, 1, 2);
            layout.Controls.Add(attachmentButtons, 2, 2);
            layout.Controls.Add(btnSendReply, 1, 3);

            return layout;
        }

        private Control BuildButtonPanel()
        {
            Panel panel = new()
            {
                Dock = DockStyle.Fill
            };

            btnSave = new Button
            {
                Text = "Speichern",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Size = new Size(110, 30)
            };

            btnCancel = new Button
            {
                Text = "Schließen",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Size = new Size(110, 30)
            };

            btnSave.Click += btnSave_Click;
            btnCancel.Click += (_, _) => Close();

            panel.Controls.Add(btnSave);
            panel.Controls.Add(btnCancel);
            panel.Resize += (_, _) =>
            {
                btnCancel.Location = new Point(panel.Width - btnCancel.Width, 8);
                btnSave.Location = new Point(btnCancel.Left - btnSave.Width - 8, 8);
            };

            return panel;
        }

        private void InitializeStatusFields()
        {
            string[] statuses =
            {
                "Neu",
                "Ausgewählt",
                "Angefragt",
                "Antwort erhalten",
                "Termin möglich",
                "Warteliste",
                "Rückruf nötig",
                "Unterlagen nötig",
                "Absage",
                "Ungeeignet",
                "Wiedervorlage"
            };

            cmbStatus.Items.AddRange(statuses);
            cmbHatAntwort.Items.AddRange(new object[] { "", "Ja", "Nein" });
        }

        private void InitializeHistoryGrid()
        {
            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailHistoryEntry.SentOrReceivedAt),
                HeaderText = "Zeitpunkt",
                Width = 140
            });

            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailHistoryEntry.Direction),
                HeaderText = "Richtung",
                Width = 95
            });

            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailHistoryEntry.MailType),
                HeaderText = "Typ",
                Width = 130
            });

            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailHistoryEntry.Subject),
                HeaderText = "Betreff",
                Width = 260
            });

            dgvHistory.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(MailHistoryEntry.AnalysisSummary),
                HeaderText = "Analyse",
                Width = 360
            });

            dgvHistory.DataSource = _historyEntries;
            dgvHistory.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex >= 0)
                {
                    OpenSelectedHistoryMail();
                }
            };
        }

        private void LoadPracticeIntoForm()
        {
            txtName.Text = _practice.Name;
            txtTyp.Text = _practice.Typ;
            txtEmail.Text = _practice.Email;
            txtPhone.Text = _practice.Telefon;
            txtWebsite.Text = _practice.Website;
            txtStrasse.Text = _practice.Strasse;
            txtPLZ.Text = _practice.PLZ;
            txtOrt.Text = _practice.Ort;
            txtQuelle.Text = _practice.Quelle;
            cmbStatus.Text = string.IsNullOrWhiteSpace(_practice.Status) ? "Neu" : _practice.Status;
            txtErsteAnfrageAm.Text = _practice.ErsteAnfrageAm;
            txtLetzteAnfrageAm.Text = _practice.LetzteAnfrageAm;
            cmbHatAntwort.Text = _practice.HatAntwort;
            txtLetzteAntwortAm.Text = _practice.LetzteAntwortAm;
            txtWartezeitOderTermin.Text = _practice.WartezeitOderTermin;
            txtNaechsteAktion.Text = _practice.NaechsteAktion;
            txtWiedervorlageAm.Text = _practice.WiedervorlageAm;
            txtNotes.Text = _practice.Notizen;

        }

        private void SaveFormIntoPractice()
        {
            _practice.Name = txtName.Text.Trim();
            _practice.Typ = txtTyp.Text.Trim();
            _practice.Email = txtEmail.Text.Trim();
            _practice.Telefon = txtPhone.Text.Trim();
            _practice.Website = txtWebsite.Text.Trim();
            _practice.Strasse = txtStrasse.Text.Trim();
            _practice.PLZ = txtPLZ.Text.Trim();
            _practice.Ort = txtOrt.Text.Trim();
            _practice.Quelle = txtQuelle.Text.Trim();
            _practice.Status = string.IsNullOrWhiteSpace(cmbStatus.Text) ? "Neu" : cmbStatus.Text.Trim();
            _practice.ErsteAnfrageAm = txtErsteAnfrageAm.Text.Trim();
            _practice.LetzteAnfrageAm = txtLetzteAnfrageAm.Text.Trim();
            _practice.HatAntwort = cmbHatAntwort.Text.Trim();
            _practice.LetzteAntwortAm = txtLetzteAntwortAm.Text.Trim();
            _practice.WartezeitOderTermin = txtWartezeitOderTermin.Text.Trim();
            _practice.NaechsteAktion = txtNaechsteAktion.Text.Trim();
            _practice.WiedervorlageAm = txtWiedervorlageAm.Text.Trim();
            _practice.Notizen = txtNotes.Text.Trim();
        }

        private void LoadHistory()
        {
            _historyEntries.Clear();

            foreach (MailHistoryEntry entry in _mailHistoryStore.LoadForPractice(_practice))
            {
                _historyEntries.Add(entry);
            }
        }

        private void LoadDocuments()
        {
            _documentPaths.Clear();

            foreach (string filePath in AttachmentPolicy.GetAllowedFilesFromFolder(AppPaths.GetPracticeDocumentsFolderPath(_practice)))
            {
                _documentPaths.Add(filePath);
            }
        }

        private void OpenSelectedDocument()
        {
            if (lstDocuments.SelectedItem is not string selectedDocument)
            {
                MessageBox.Show("Bitte wähle zuerst ein Dokument aus.", "Dokumente", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                AttachmentPolicy.OpenAllowedFile(selectedDocument);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Das Dokument konnte nicht geöffnet werden.\n\n" + ex.Message, "Dokumente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private MailHistoryEntry? GetSelectedHistoryEntry()
        {
            if (dgvHistory.CurrentRow?.DataBoundItem is MailHistoryEntry entry)
            {
                return entry;
            }

            return null;
        }

        private void OpenSelectedHistoryMail()
        {
            MailHistoryEntry? entry = GetSelectedHistoryEntry();

            if (entry == null)
            {
                MessageBox.Show("Bitte wähle zuerst eine Mail aus.", "Mailverlauf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using MailHistoryViewForm form = new(entry);

            if (form.ShowDialog(this) == DialogResult.OK)
            {
                QueueReplyDraft(entry);
            }
        }

        private void QueueReplyForSelectedHistoryMail()
        {
            MailHistoryEntry? entry = GetSelectedHistoryEntry();

            if (entry == null)
            {
                MessageBox.Show("Bitte wähle zuerst eine Mail aus.", "Mailverlauf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            QueueReplyDraft(entry);
        }

        private void QueueReplyDraft(MailHistoryEntry sourceEntry)
        {
            if (!string.Equals(sourceEntry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Antworten können nur zu eingegangenen Mails vorbereitet werden.", "Antwort verfassen", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SaveFormIntoPractice();

            using MailReplyDraftForm form = new(_practice, sourceEntry);

            if (form.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            _mailHistoryStore.Append(form.DraftEntry);
            LoadHistory();

            if (Owner is MainForm mainForm)
            {
                mainForm.RefreshMailActionsFromChild();
            }

        }

        private async void btnSendReply_Click(object? sender, EventArgs e)
        {
            SaveFormIntoPractice();

            if (string.IsNullOrWhiteSpace(_practice.Email))
            {
                MessageBox.Show("Für diese Praxis ist keine E-Mail-Adresse hinterlegt.", "Antwort senden", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (string.IsNullOrWhiteSpace(txtReplySubject.Text) || string.IsNullOrWhiteSpace(txtReplyBody.Text))
            {
                MessageBox.Show("Bitte Betreff und Nachrichtentext ausfüllen.", "Antwort senden", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            AppSettings settings = _settingsStore.Load();

            string password;
            try
            {
                password = MailService.GetConfiguredSmtpPassword(settings.Mail);
            }
            catch (InvalidOperationException error)
            {
                MessageBox.Show(this, error.Message, "Antwort senden", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult confirm = MessageBox.Show(
                $"Diese individuelle Antwort wird an {_practice.Email} gesendet.",
                "Antwort senden",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm != DialogResult.Yes)
            {
                return;
            }

            btnSendReply.Enabled = false;
            btnSendReply.Text = "Sende...";

            bool accepted = false;
            try
            {
                List<string> attachments = _attachments.ToList();
                MimeKit.MimeMessage message = _mailService.CreateMessage(settings.Mail, _practice.Name, _practice.Email,
                    txtReplySubject.Text.Trim(), txtReplyBody.Text, attachments);
                await _mailService.SendMessageAsync(settings.Mail, password, message);
                accepted = true;
                _attachments.Clear();
                txtReplyBody.Clear();

                _mailHistoryStore.RecordSentMail(_practice, message, "Individuelle Antwort", DateTime.Now,
                    attachmentPaths: attachments);
                LoadHistory();
                MessageBox.Show(this, "Die Antwort wurde gesendet und im Mailverlauf gespeichert.",
                    "Antwort gesendet", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception error)
            {
                string title = accepted ? "Gesendet, aber lokal nicht vollständig gespeichert" : "Antwortversand fehlgeschlagen";
                MessageBox.Show(this, error.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnSendReply.Enabled = true;
                btnSendReply.Text = "Antwort senden";
            }
        }

        private void btnAddAttachment_Click(object? sender, EventArgs e)
        {
            using OpenFileDialog dialog = new()
            {
                Title = "Anhänge auswählen",
                Filter = "Alle Dateien (*.*)|*.*",
                Multiselect = true
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            foreach (string fileName in dialog.FileNames)
            {
                if (!_attachments.Contains(fileName))
                {
                    _attachments.Add(fileName);
                }
            }
        }

        private void btnRemoveAttachment_Click(object? sender, EventArgs e)
        {
            if (lstAttachments.SelectedItem is string selectedAttachment)
            {
                _attachments.Remove(selectedAttachment);
            }
        }

        private void btnSave_Click(object? sender, EventArgs e)
        {
            SaveFormIntoPractice();
            DialogResult = DialogResult.OK;
            Close();
        }

        private TextBox CreateTextBox()
        {
            return new TextBox { Dock = DockStyle.Fill };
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

        private void AddRow(
            TableLayoutPanel layout,
            int row,
            string leftLabel,
            Control leftControl,
            string rightLabel,
            Control rightControl)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
            layout.Controls.Add(CreateLabel(leftLabel), 0, row);
            layout.Controls.Add(leftControl, 1, row);

            if (!string.IsNullOrWhiteSpace(rightLabel))
            {
                layout.Controls.Add(CreateLabel(rightLabel), 2, row);
                layout.Controls.Add(rightControl, 3, row);
            }
        }

        private void AddFullWidthRow(
            TableLayoutPanel layout,
            int row,
            string label,
            Control control,
            int height)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.Controls.Add(CreateLabel(label), 0, row);
            layout.Controls.Add(control, 1, row);
            layout.SetColumnSpan(control, 3);
        }
    }
}
