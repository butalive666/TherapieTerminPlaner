using System.ComponentModel;

namespace TherapieTerminPlaner
{
    public class PracticeDetailsForm : Form
    {
        private readonly PracticeEntry _practice;
        private readonly PracticeTask? _selectedTask;
        private readonly MailHistoryStore _mailHistoryStore = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly MailService _mailService = new();
        private readonly BindingList<MailHistoryEntry> _historyEntries = new();
        private readonly BindingList<string> _attachments = new();

        private TextBox txtName = null!;
        private TextBox txtTyp = null!;
        private TextBox txtEmail = null!;
        private TextBox txtPhone = null!;
        private TextBox txtWebsite = null!;
        private TextBox txtOpeningHours = null!;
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
        private ListView lstDocuments = null!;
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

        public PracticeDetailsForm(PracticeEntry practice, PracticeTask? selectedTask = null)
        {
            _practice = practice;
            _selectedTask = selectedTask;

            InitializeComponent();
            InitializeStatusFields();
            InitializeHistoryGrid();
            LoadPracticeIntoForm();
            LoadHistory();
        }

        private void InitializeComponent()
        {
            Text = $"Praxisdetails – {_practice.Name}";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(780, 560);
            Size = new Size(1320, 940);
            Load += (_, _) =>
            {
                Size available = Screen.FromControl(Owner ?? this).WorkingArea.Size;
                MinimumSize = new Size(Math.Min(MinimumSize.Width, available.Width), Math.Min(MinimumSize.Height, available.Height));
                Size = new Size(Math.Min(Width, available.Width), Math.Min(Height, available.Height));
            };

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            root.Controls.Add(new Label
            {
                Text = _practice.Name, Dock = DockStyle.Fill, AutoEllipsis = true,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 17, FontStyle.Bold)
            }, 0, 0);
            Panel viewport = new() { Dock = DockStyle.Fill, AutoScroll = true };
            TableLayoutPanel tiles = new()
            {
                Dock = DockStyle.Top, ColumnCount = 2, RowCount = 3,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            tiles.RowStyles.Add(new RowStyle(SizeType.Absolute, 398));
            tiles.RowStyles.Add(new RowStyle(SizeType.Absolute, 156));
            tiles.RowStyles.Add(new RowStyle(SizeType.Absolute, 238));
            BuildDetailsTiles(tiles);
            BuildMailTiles(tiles);
            viewport.Controls.Add(tiles);
            root.Controls.Add(viewport, 0, 1);
            root.Controls.Add(BuildButtonPanel(), 0, 2);

            Controls.Add(root);
        }

        private void BuildDetailsTiles(TableLayoutPanel tiles)
        {
            txtName = CreateTextBox();
            txtTyp = CreateTextBox();
            txtEmail = CreateTextBox();
            txtPhone = CreateTextBox();
            txtWebsite = CreateTextBox();
            txtOpeningHours = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical };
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

            AddTile(tiles, "Praxis und Kontakt", Color.FromArgb(79, 119, 196), BuildFields(
                ("Name", txtName), ("Fachrichtung", txtTyp), ("E-Mail", txtEmail), ("Telefon", txtPhone),
                ("Webseite", txtWebsite), ("Straße", txtStrasse), ("PLZ", txtPLZ), ("Ort", txtOrt),
                ("Quelle", txtQuelle), ("Öffnungszeiten", txtOpeningHours)), 0, 0);
            AddTile(tiles, "Status und Wiedervorlage", Color.FromArgb(83, 176, 112), BuildFields(
                ("Status", cmbStatus), ("Erstkontakt", txtErsteAnfrageAm), ("Letzte Anfrage", txtLetzteAnfrageAm),
                ("Antwort?", cmbHatAntwort), ("Letzte Antwort", txtLetzteAntwortAm), ("Wartezeit / Termin", txtWartezeitOderTermin),
                ("Nächste Aktion", txtNaechsteAktion), ("Wiedervorlage", txtWiedervorlageAm),
                ("Priorität", new TextBox { ReadOnly = true, Text = _practice.Prioritaet.ToString() }),
                ("Datenqualität", new TextBox { ReadOnly = true, Text = _practice.QualityScore.ToString() })), 1, 0);
            AddTile(tiles, "Notizen", Color.FromArgb(238, 204, 92), txtNotes, 0, 1);
            AddTile(tiles, _selectedTask == null ? "Offene Aufgaben" : "Ausgewählte Aufgabe und weitere Aufgaben",
                Color.FromArgb(231, 126, 55), BuildTaskOverview(), 1, 1);
        }

        private void BuildMailTiles(TableLayoutPanel tiles)
        {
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

            Panel historyGroup = new();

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

            Panel documentsGroup = new();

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

            lstDocuments = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                HeaderStyle = ColumnHeaderStyle.None,
                MultiSelect = false,
                FullRowSelect = true,
                ShowGroups = true
            };
            lstDocuments.Columns.Add("Datei");
            lstDocuments.SizeChanged += (_, _) => lstDocuments.Columns[0].Width =
                Math.Max(0, lstDocuments.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
            lstDocuments.SelectedIndexChanged += (_, _) =>
                btnOpenDocument.Enabled = lstDocuments.SelectedItems.Count > 0 && lstDocuments.SelectedItems[0].Tag is string;
            btnOpenDocument.Enabled = false;
            lstDocuments.DoubleClick += (_, _) => OpenSelectedDocument();

            documentsToolbar.Controls.Add(btnOpenDocument);
            documentsGroup.Controls.Add(lstDocuments);
            documentsGroup.Controls.Add(documentsToolbar);

            AddTile(tiles, "Mailverlauf", Color.FromArgb(79, 119, 196), historyGroup, 0, 2);
            AddTile(tiles, "Dokumente", Color.FromArgb(156, 119, 210), documentsGroup, 1, 2);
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
            txtOpeningHours.Text = _practice.OpeningHours;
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
            _practice.OpeningHours = txtOpeningHours.Text.Trim();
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

            foreach (MailHistoryEntry entry in _mailHistoryStore.LoadForPractice(_practice, includeLegacy: true))
            {
                _historyEntries.Add(entry);
            }
            LoadDocuments();
        }

        private void LoadDocuments()
        {
            lstDocuments.BeginUpdate();
            try
            {
                lstDocuments.Items.Clear();
                lstDocuments.Groups.Clear();
                btnOpenDocument.Enabled = false;
                HashSet<string> linkedPaths = new(StringComparer.OrdinalIgnoreCase);
                AddMailDocuments("Empfangen", "Eingehend");
                AddMailDocuments("Gesendet", "Ausgehend");

                ListViewGroup local = new("Ohne Versandzuordnung");
                lstDocuments.Groups.Add(local);
                foreach (string path in AttachmentPolicy.GetAllowedFilesFromFolder(AppPaths.GetPracticeDocumentsFolderPath(_practice)))
                {
                    if (!linkedPaths.Contains(path)) AddDocument(local, Path.GetFileName(path), path);
                }

                void AddMailDocuments(string title, string direction)
                {
                    ListViewGroup group = new(title);
                    lstDocuments.Groups.Add(group);
                    HashSet<string> shown = new(StringComparer.OrdinalIgnoreCase);
                    foreach (MailHistoryEntry mail in _historyEntries.Where(entry => !entry.IsQueuedForSend &&
                                 string.Equals(entry.Direction, direction, StringComparison.OrdinalIgnoreCase)))
                    {
                        List<string> paths = mail.AttachmentPaths ?? [];
                        List<string> names = mail.AttachmentFileNames ?? [];
                        for (int i = 0; i < paths.Count; i++)
                        {
                            string path = paths[i];
                            if (string.IsNullOrWhiteSpace(path)) continue;
                            linkedPaths.Add(path);
                            string name = names.Count == paths.Count && !string.IsNullOrWhiteSpace(names[i])
                                ? names[i] : Path.GetFileName(path);
                            if (shown.Add(path)) AddDocument(group, name, path);
                        }

                        if (paths.Count == names.Count && paths.All(path => !string.IsNullOrWhiteSpace(path))) continue;
                        foreach (string name in names.Where(name => !string.IsNullOrWhiteSpace(name)))
                        {
                            if (!paths.Any(path => string.Equals(Path.GetFileName(path), name, StringComparison.OrdinalIgnoreCase)) &&
                                shown.Add(name))
                                AddDocument(group, name, null);
                        }
                    }
                }

                void AddDocument(ListViewGroup group, string name, string? path)
                {
                    bool available = path != null && File.Exists(path) && AttachmentPolicy.IsAllowedAttachmentPath(path);
                    lstDocuments.Items.Add(new ListViewItem(available ? name : $"{name} (Datei nicht verfügbar)", group)
                    {
                        Tag = available ? path : null
                    });
                }
            }
            finally
            {
                lstDocuments.EndUpdate();
            }
        }

        private void OpenSelectedDocument()
        {
            if (lstDocuments.SelectedItems.Count == 0 || lstDocuments.SelectedItems[0].Tag is not string selectedDocument)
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

        private Control BuildFields(params (string Label, Control Field)[] fields)
        {
            TableLayoutPanel layout = new() { ColumnCount = 2, RowCount = fields.Length };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 119));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int row = 0; row < fields.Length; row++)
            {
                var (label, field) = fields[row];
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, field == txtOpeningHours ? 54 : 30));
                field.Dock = DockStyle.Fill;
                layout.Controls.Add(CreateLabel(label), 0, row);
                layout.Controls.Add(field, 1, row);
            }
            return layout;
        }

        private Control BuildTaskOverview()
        {
            List<string> lines = new();
            if (_selectedTask is { } selected)
            {
                lines.Add(FormatTask(selected));
                if (!string.IsNullOrWhiteSpace(selected.Description)) lines.Add(selected.Description);
                if (!string.IsNullOrWhiteSpace(selected.Notes)) lines.Add(selected.Notes);
            }

            var otherTasks = new PracticeTaskStore().LoadOpenTasks().Where(task =>
                string.Equals(task.PracticeId, _practice.Id, StringComparison.OrdinalIgnoreCase) && task.Id != _selectedTask?.Id);
            foreach (PracticeTask task in otherTasks)
            {
                if (lines.Count > 0) lines.Add("");
                lines.Add(FormatTask(task));
            }

            return new TextBox
            {
                ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, BackColor = SystemColors.Window,
                Text = lines.Count == 0 ? "Keine offenen Aufgaben." : string.Join(Environment.NewLine, lines)
            };

            static string FormatTask(PracticeTask task) => string.IsNullOrEmpty(task.DueDateText)
                ? $"{task.Title} · {task.Status}"
                : $"{task.Title} · {task.Status} · {task.DueDateText}";
        }

        private static void AddTile(TableLayoutPanel layout, string title, Color accent, Control content, int column, int row)
        {
            Control tile = TaskWorkFormBase.CreateTaskCard(title, accent, content);
            tile.Margin = new Padding(0, 0, 10, 10);
            layout.Controls.Add(tile, column, row);
        }
    }
}
