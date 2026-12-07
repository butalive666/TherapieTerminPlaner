namespace TherapieTerminPlaner
{
    public partial class SettingsForm
    {
        private TabControl tabSettings = null!;
        private TabPage tabMail = null!;
        private TextBox txtEmailAddress = null!;
        private Label label3 = null!;
        private TextBox txtDisplayName = null!;
        private Label label2 = null!;
        private ComboBox cmbMailProvider = null!;
        private Label label1 = null!;
        private TabPage tabSet = null!;
        private GroupBox grpImap = null!;
        private NumericUpDown numImapPort = null!;
        private Label label7 = null!;
        private TextBox txtImapHost = null!;
        private Label label6 = null!;
        private CheckBox chkShowPassword = null!;
        private TextBox txtPassword = null!;
        private Label label5 = null!;
        private TextBox txtUserName = null!;
        private Label label4 = null!;
        private GroupBox grpSmtp = null!;
        private CheckBox chkSmtpUseStartTls = null!;
        private NumericUpDown numSmtpPort = null!;
        private Label label8 = null!;
        private TextBox txtSmtpHost = null!;
        private TextBox txtCalendarExportRecipient = null!;
        private NumericUpDown numMessageSizeLimitMb = null!;
        private Label label9 = null!;
        private CheckBox chkImapUseSsl = null!;
        private Panel panel2 = null!;
        private Button btnCancel = null!;
        private Button btnSaveSettings = null!;
        private Button btnTestMailSettings = null!;
        private NumericUpDown numWaitingListFollowUpDays = null!;
        private Label label11 = null!;
        private NumericUpDown numNoResponseFollowUpDays = null!;
        private Label label10 = null!;
        private NumericUpDown numPauseUncheckedFirstContactMailDays = null!;
        private Label label15 = null!;
        private NumericUpDown numPauseUncheckedMailFollowUpDays = null!;
        private Label label16 = null!;
        private NumericUpDown numPhoneRetryDays = null!;
        private NumericUpDown numCallbackWaitDays = null!;
        private Label label17 = null!;
        private CheckBox chkCheckMailOnStartup = null!;
        private NumericUpDown numMailCheckIntervalMinutes = null!;
        private Label label12 = null!;
        private Label label13 = null!;
        private TrackBar trkMailDelaySeconds = null!;
        private Label lblMailDelaySecondsValue = null!;
        private TextBox txtDefaultAttachmentFolderPath = null!;
        private Button btnBrowseDefaultAttachmentFolder = null!;
        private Label label14 = null!;
        private ComboBox cmbBundesland = null!;
        private TabPage tabMailTemplates = null!;
        private RadioButton rdoTemplateFirstContact = null!;
        private RadioButton rdoTemplateWaitingListFollowUp = null!;
        private RadioButton rdoTemplateNoResponseFollowUp = null!;
        private RadioButton rdoTemplateAppointmentConfirmation = null!;
        private TextBox txtTemplateSubject = null!;
        private TextBox txtTemplateBody = null!;
        private FlowLayoutPanel flpTemplatePlaceholders = null!;
        private TabPage tabDebug = null!;
        private CheckBox chkEditSearchTerms = null!;
        private CheckBox chkEditSpecialty = null!;
        private CheckBox chkEnableOpenStreetMap = null!;
        private CheckBox chkEnableWebSearch = null!;
        private CheckBox chkEnableKvRegister = null!;
        private CheckBox chkEnableClinicSources = null!;
        private CheckBox chkShowMailDebug = null!;
        private CheckBox chkShowClearTaskListButton = null!;
        private CheckBox chkUsePrivateUpdateChannel = null!;
        private Button btnCheckForUpdates = null!;
        private CheckBox chkShowOnlineSearchDebug = null!;
        private CheckBox chkDebugElevenSixteenSearch = null!;
        private CheckBox chkDebugOpenStreetMapSearch = null!;
        private CheckBox chkDebugWebSearch = null!;
        private CheckBox chkDebugKvRegisterSearch = null!;
        private CheckBox chkDebugClinicSourcesSearch = null!;

        private void InitializeComponent()
        {
            SuspendLayout();

            Text = "Einstellungen";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(740, 620);

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };

            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));

            tabSettings = new TabControl
            {
                Dock = DockStyle.Fill,
                Padding = new Point(12, 5)
            };

            tabMail = new TabPage("Mail");
            tabSet = new TabPage("Ablauf");
            tabMailTemplates = new TabPage("Mailvorlagen");
            tabDebug = new TabPage("Debug");

            BuildMailTab();
            BuildWorkflowTab();
            BuildMailTemplatesTab();
            BuildDebugTab();

            tabSettings.TabPages.Add(tabMail);
            tabSettings.TabPages.Add(tabSet);
            tabSettings.TabPages.Add(tabMailTemplates);
            tabSettings.TabPages.Add(tabDebug);

            panel2 = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10)
            };

            btnSaveSettings = new Button
            {
                Text = "Speichern",
                DialogResult = DialogResult.None,
                Size = new Size(115, 36),
                Margin = new Padding(8, 0, 0, 0)
            };

            btnCancel = new Button
            {
                Text = "Abbrechen",
                Size = new Size(115, 36),
                Margin = new Padding(8, 0, 0, 0)
            };

            FlowLayoutPanel actionButtons = new()
            {
                Dock = DockStyle.Right,
                Width = 250,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 7, 0, 0)
            };

            actionButtons.Controls.Add(btnSaveSettings);
            actionButtons.Controls.Add(btnCancel);
            panel2.Controls.Add(actionButtons);

            root.Controls.Add(tabSettings, 0, 0);
            root.Controls.Add(panel2, 0, 1);

            Controls.Add(root);
            AcceptButton = btnSaveSettings;
            CancelButton = btnCancel;

            ResumeLayout(false);
        }

        private void BuildMailTab()
        {
            tabMail.AutoScroll = true;

            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 9,
                Padding = new Padding(14)
            };

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            label1 = CreateLabel("Anbieter");
            cmbMailProvider = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };

            label2 = CreateLabel("Anzeigename");
            txtDisplayName = new TextBox { Dock = DockStyle.Fill };

            label3 = CreateLabel("E-Mail-Adresse");
            txtEmailAddress = new TextBox { Dock = DockStyle.Fill };
            txtCalendarExportRecipient = new TextBox { Dock = DockStyle.Fill };
            numMessageSizeLimitMb = new NumericUpDown
            {
                Dock = DockStyle.Left,
                Width = 96,
                Minimum = 1,
                Maximum = MailSettings.MaximumMessageSizeMb
            };

            label4 = CreateLabel("Benutzername");
            txtUserName = new TextBox { Dock = DockStyle.Fill };

            label5 = CreateLabel("Passwort");
            Panel passwordPanel = new() { Dock = DockStyle.Fill, Height = 30 };
            txtPassword = new TextBox { Dock = DockStyle.Fill, UseSystemPasswordChar = true };
            chkShowPassword = new CheckBox { Text = "anzeigen", Dock = DockStyle.Right, Width = 85 };
            passwordPanel.Controls.Add(txtPassword);
            passwordPanel.Controls.Add(chkShowPassword);

            grpImap = CreateServerGroup("IMAP");
            grpSmtp = CreateServerGroup("SMTP");

            BuildImapGroup();
            BuildSmtpGroup();

            btnTestMailSettings = new Button
            {
                Text = "Verbindung testen",
                Dock = DockStyle.Top,
                Height = 36,
                Margin = new Padding(10, 24, 0, 0)
            };

            TableLayoutPanel smtpAndTestPanel = new()
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };

            smtpAndTestPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            smtpAndTestPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            smtpAndTestPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            smtpAndTestPanel.Controls.Add(grpSmtp, 0, 0);
            smtpAndTestPanel.Controls.Add(btnTestMailSettings, 1, 0);

            AddRow(layout, 0, label1, cmbMailProvider);
            AddRow(layout, 1, label2, txtDisplayName);
            AddRow(layout, 2, label3, txtEmailAddress);
            AddRow(layout, 3, label4, txtUserName);
            AddRow(layout, 4, label5, passwordPanel);

            AddRow(layout, 5, CreateLabel("Kalenderexport an"), txtCalendarExportRecipient);
            AddRow(layout, 6, CreateLabel("Mailgröße (MB)"), numMessageSizeLimitMb);
            layout.Controls.Add(grpImap, 0, 7);
            layout.SetColumnSpan(grpImap, 2);
            layout.Controls.Add(smtpAndTestPanel, 0, 8);
            layout.SetColumnSpan(smtpAndTestPanel, 2);

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            tabMail.Controls.Add(layout);
        }

        private void BuildImapGroup()
        {
            TableLayoutPanel layout = CreateServerLayout();
            label6 = CreateLabel("Server");
            txtImapHost = new TextBox { Dock = DockStyle.Fill };
            label7 = CreateLabel("Port");
            numImapPort = CreatePortInput();
            chkImapUseSsl = new CheckBox { Text = "SSL/TLS verwenden", Dock = DockStyle.Fill };

            AddRow(layout, 0, label6, txtImapHost);
            AddRow(layout, 1, label7, numImapPort);
            layout.Controls.Add(chkImapUseSsl, 1, 2);

            grpImap.Controls.Add(layout);
        }

        private void BuildSmtpGroup()
        {
            TableLayoutPanel layout = CreateServerLayout();
            label9 = CreateLabel("Server");
            txtSmtpHost = new TextBox { Dock = DockStyle.Fill };
            label8 = CreateLabel("Port");
            numSmtpPort = CreatePortInput();
            chkSmtpUseStartTls = new CheckBox { Text = "STARTTLS/SSL verwenden", Dock = DockStyle.Fill };

            AddRow(layout, 0, label9, txtSmtpHost);
            AddRow(layout, 1, label8, numSmtpPort);
            layout.Controls.Add(chkSmtpUseStartTls, 1, 2);

            grpSmtp.Controls.Add(layout);
        }

        private void BuildWorkflowTab()
        {
            tabSet.AutoScroll = true;

            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 11,
                Padding = new Padding(14)
            };

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));

            label10 = CreateLabel("Nachfrage ohne Antwort nach Tagen");
            numNoResponseFollowUpDays = CreateDaysInput();

            label11 = CreateLabel("Warteliste nachfragen nach Tagen");
            numWaitingListFollowUpDays = CreateDaysInput();

            label15 = CreateLabel("Abgewählte Erstkontakt-Mails pausieren");
            numPauseUncheckedFirstContactMailDays = CreateDaysInput();

            label16 = CreateLabel("Abgewählte Nachfass-Mails pausieren");
            numPauseUncheckedMailFollowUpDays = CreateDaysInput();

            label17 = CreateLabel("Telefonisch erneut versuchen nach Tagen");
            numPhoneRetryDays = CreateDaysInput();
            numCallbackWaitDays = CreateDaysInput();

            label12 = CreateLabel("Verzögerung zwischen Mails");
            TableLayoutPanel delayPanel = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };
            delayPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            delayPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
            trkMailDelaySeconds = new TrackBar
            {
                Minimum = 1,
                Maximum = 120,
                TickFrequency = 10,
                Dock = DockStyle.Fill,
                AutoSize = false,
                Height = 48,
                Margin = new Padding(0, 8, 8, 0)
            };
            lblMailDelaySecondsValue = new Label
            {
                Text = "10 Sekunden",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight
            };
            delayPanel.Controls.Add(trkMailDelaySeconds, 0, 0);
            delayPanel.Controls.Add(lblMailDelaySecondsValue, 1, 0);

            chkCheckMailOnStartup = new CheckBox
            {
                Text = "Beim Start neue Mails abrufen und auswerten",
                Dock = DockStyle.Fill
            };
            numMailCheckIntervalMinutes = new NumericUpDown
            {
                Minimum = 0, Maximum = 1440, Width = 90, Dock = DockStyle.Left
            };

            label13 = CreateLabel("Standardordner für Anhänge");
            TableLayoutPanel attachmentFolderPanel = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };
            attachmentFolderPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            attachmentFolderPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            txtDefaultAttachmentFolderPath = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 7, 6, 0)
            };
            btnBrowseDefaultAttachmentFolder = new Button
            {
                Text = "...",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 4, 0, 4)
            };
            attachmentFolderPanel.Controls.Add(txtDefaultAttachmentFolderPath, 0, 0);
            attachmentFolderPanel.Controls.Add(btnBrowseDefaultAttachmentFolder, 1, 0);

            label14 = CreateLabel("Bundesland für KV-Suche");
            cmbBundesland = new ComboBox
            {
                Dock = DockStyle.Left,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 240
            };

            AddRow(layout, 0, label10, numNoResponseFollowUpDays);
            AddRow(layout, 1, label11, numWaitingListFollowUpDays);
            AddRow(layout, 2, label15, numPauseUncheckedFirstContactMailDays);
            AddRow(layout, 3, label16, numPauseUncheckedMailFollowUpDays);
            AddRow(layout, 4, label17, numPhoneRetryDays);
            AddRow(layout, 5, CreateLabel("Auf Rückruf warten (Tage)"), numCallbackWaitDays);
            AddRow(layout, 6, label12, delayPanel);
            layout.Controls.Add(chkCheckMailOnStartup, 1, 7);
            AddRow(layout, 8, CreateLabel("Mailabruf alle Minuten (0 = aus)"), numMailCheckIntervalMinutes);
            AddRow(layout, 9, label13, attachmentFolderPanel);
            AddRow(layout, 10, label14, cmbBundesland);

            tabSet.Controls.Add(layout);
        }

        private void BuildMailTemplatesTab()
        {
            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 5,
                Padding = new Padding(14)
            };

            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 245));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            GroupBox mailTypeGroup = new()
            {
                Text = "Mailart",
                Dock = DockStyle.Fill,
                Padding = new Padding(10)
            };

            FlowLayoutPanel mailTypePanel = new()
            {
                Dock = DockStyle.Fill,
                WrapContents = true
            };

            rdoTemplateFirstContact = new RadioButton { Text = "Erstkontaktmail", AutoSize = true, Margin = new Padding(0, 8, 22, 0) };
            rdoTemplateWaitingListFollowUp = new RadioButton { Text = "Nachfrage wegen Warteliste", AutoSize = true, Margin = new Padding(0, 8, 22, 0) };
            rdoTemplateNoResponseFollowUp = new RadioButton { Text = "Nachfrage bei keiner Antwort", AutoSize = true, Margin = new Padding(0, 8, 22, 0) };
            rdoTemplateAppointmentConfirmation = new RadioButton { Text = "Terminbestätigung", AutoSize = true, Margin = new Padding(0, 8, 22, 0) };

            mailTypePanel.Controls.AddRange(new Control[]
            {
                rdoTemplateFirstContact,
                rdoTemplateWaitingListFollowUp,
                rdoTemplateNoResponseFollowUp,
                rdoTemplateAppointmentConfirmation
            });
            mailTypeGroup.Controls.Add(mailTypePanel);

            txtTemplateSubject = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 6)
            };

            txtTemplateBody = CreateTemplateBodyTextBox();

            GroupBox placeholdersGroup = new()
            {
                Text = "Platzhalter",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };

            flpTemplatePlaceholders = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true
            };

            placeholdersGroup.Controls.Add(flpTemplatePlaceholders);

            root.Controls.Add(mailTypeGroup, 0, 0);
            root.SetColumnSpan(mailTypeGroup, 2);
            root.Controls.Add(CreateLabel("Betreff"), 0, 1);
            root.Controls.Add(txtTemplateSubject, 0, 2);
            root.Controls.Add(CreateLabel("Mailtext"), 0, 3);
            root.Controls.Add(txtTemplateBody, 0, 4);
            root.Controls.Add(placeholdersGroup, 1, 1);
            root.SetRowSpan(placeholdersGroup, 4);

            tabMailTemplates.Controls.Add(root);
            InitializeTemplatePlaceholderLinks();
        }

        private void InitializeTemplatePlaceholderLinks()
        {
            string[] placeholders =
            {
                MailTemplateService.OwnNamePlaceholder,
                "{PraxisName}",
                "{Typ}",
                "{Ort}",
                "{PLZ}",
                "{Email}",
                "{ErsteAnfrageAm}",
                "{LetzteAnfrageAm}",
                "{LetzteAntwortAm}",
                "{WartezeitOderTermin}",
                "{Wartezeit}",
                "{Termin}",
                "{NaechsteAktion}",
                "{WiedervorlageAm}"
            };

            foreach (string placeholder in placeholders)
            {
                LinkLabel link = new()
                {
                    Text = placeholder,
                    AutoSize = true,
                    Margin = new Padding(5),
                    LinkBehavior = LinkBehavior.HoverUnderline
                };

                link.Click += (_, _) => InsertTemplatePlaceholderAtCursor(placeholder);
                flpTemplatePlaceholders.Controls.Add(link);
            }
        }

        private TextBox CreateTemplateBodyTextBox()
        {
            return new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                AcceptsTab = true,
                WordWrap = true
            };
        }

        private void BuildDebugTab()
        {
            tabDebug.AutoScroll = true;
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 8,
                Padding = new Padding(14)
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 115));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 180));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            layout.Controls.Add(BuildUpdateOptions(), 0, 0);
            layout.Controls.Add(BuildOnlineSearchOptions(), 0, 1);

            chkShowOnlineSearchDebug = new CheckBox
            {
                Text = "Debugfenster für Online-Suche anzeigen",
                Dock = DockStyle.Fill
            };

            GroupBox searchDebugGroup = new()
            {
                Text = "Suchquellen im Debugmodus",
                Dock = DockStyle.Fill,
                Padding = new Padding(12)
            };

            TableLayoutPanel checks = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5
            };

            for (int row = 0; row < 5; row++)
            {
                checks.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            }

            chkDebugElevenSixteenSearch = CreateDebugCheckBox("116117.de-Suche manuell/debuggen");
            chkDebugOpenStreetMapSearch = CreateDebugCheckBox("OpenStreetMap-Suche manuell/debuggen");
            chkDebugWebSearch = CreateDebugCheckBox("Internetsuche manuell/debuggen");
            chkDebugKvRegisterSearch = CreateDebugCheckBox("KV-Register-Suche manuell/debuggen");
            chkDebugClinicSourcesSearch = CreateDebugCheckBox("Kliniken/Ambulanzen/MVZ manuell/debuggen");

            checks.Controls.Add(chkDebugElevenSixteenSearch, 0, 0);
            checks.Controls.Add(chkDebugOpenStreetMapSearch, 0, 1);
            checks.Controls.Add(chkDebugWebSearch, 0, 2);
            checks.Controls.Add(chkDebugKvRegisterSearch, 0, 3);
            checks.Controls.Add(chkDebugClinicSourcesSearch, 0, 4);
            searchDebugGroup.Controls.Add(checks);

            Label hint = new()
            {
                Text = "Wenn eine Suchquelle im Debugmodus aktiv ist, wird das Debugfenster automatisch eingeschaltet. Wird das Debugfenster ausgeschaltet, werden auch die Quellen-Debugmodi deaktiviert.",
                Dock = DockStyle.Fill,
                ForeColor = SystemColors.GrayText,
                TextAlign = ContentAlignment.TopLeft
            };

            layout.Controls.Add(chkShowOnlineSearchDebug, 0, 2);
            layout.Controls.Add(searchDebugGroup, 0, 3);
            layout.Controls.Add(hint, 0, 4);
            chkShowMailDebug = new CheckBox
            {
                Text = "Debugfenster für Mail und Aufgaben anzeigen",
                Dock = DockStyle.Top,
                AutoSize = true,
                Margin = new Padding(3, 10, 3, 3)
            };
            layout.Controls.Add(chkShowMailDebug, 0, 5);
            chkShowClearTaskListButton = CreateDebugCheckBox("„Liste leeren“ im Aufgaben-Tab anzeigen");
            layout.Controls.Add(chkShowClearTaskListButton, 0, 6);

            Button resetData = new()
            {
                Text = "Lokale Arbeitsdaten zurücksetzen",
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                AutoSize = true,
                MinimumSize = new Size(0, 34)
            };
            resetData.Click += async (_, _) => await ConfirmLocalDataResetAsync();
            layout.Controls.Add(resetData, 0, 7);

            tabDebug.Controls.Add(layout);
        }

        private Control BuildOnlineSearchOptions()
        {
            chkEditSearchTerms = CreateDebugCheckBox("Suchbegriffe bearbeiten");
            chkEditSpecialty = CreateDebugCheckBox("Fachrichtung bearbeiten");
            chkEnableOpenStreetMap = CreateDebugCheckBox("OpenStreetMap / Overpass freigeben");
            chkEnableWebSearch = CreateDebugCheckBox("Internetsuche freigeben");
            chkEnableKvRegister = CreateDebugCheckBox("KV-Register freigeben");
            chkEnableClinicSources = CreateDebugCheckBox("Kliniken / Ambulanzen / MVZ freigeben");

            TableLayoutPanel options = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            for (int row = 0; row < options.RowCount; row++)
            {
                options.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
            }

            options.Controls.Add(chkEditSearchTerms, 0, 0);
            options.Controls.Add(chkEditSpecialty, 0, 1);
            options.Controls.Add(chkEnableOpenStreetMap, 1, 0);
            options.Controls.Add(chkEnableWebSearch, 1, 1);
            options.Controls.Add(chkEnableKvRegister, 1, 2);
            options.Controls.Add(chkEnableClinicSources, 1, 3);

            GroupBox group = new() { Text = "Online-Suche", Dock = DockStyle.Fill, Padding = new Padding(12) };
            group.Controls.Add(options);
            return group;
        }

        private CheckBox CreateDebugCheckBox(string text)
        {
            return new CheckBox
            {
                Text = text,
                Dock = DockStyle.Fill,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private GroupBox CreateServerGroup(string text)
        {
            return new GroupBox
            {
                Text = text,
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10)
            };
        }

        private TableLayoutPanel CreateServerLayout()
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 3
            };

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

            return layout;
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

        private NumericUpDown CreatePortInput()
        {
            return new NumericUpDown
            {
                Minimum = 1,
                Maximum = 65535,
                Dock = DockStyle.Left,
                Width = 90
            };
        }

        private NumericUpDown CreateDaysInput()
        {
            return new NumericUpDown
            {
                Minimum = 1,
                Maximum = 365,
                Dock = DockStyle.Left,
                Width = 90
            };
        }

        private void AddRow(TableLayoutPanel layout, int row, Control label, Control editor)
        {
            layout.Controls.Add(label, 0, row);
            layout.Controls.Add(editor, 1, row);
        }
    }
}
