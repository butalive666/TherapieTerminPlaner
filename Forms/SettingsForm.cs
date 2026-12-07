using MailKit;

namespace TherapieTerminPlaner
{
    public partial class SettingsForm : Form
    {
        private const string TemplateFirstContactKey = "FirstContact";
        private const string TemplateWaitingListFollowUpKey = "WaitingListFollowUp";
        private const string TemplateNoResponseFollowUpKey = "NoResponseFollowUp";
        private const string TemplateAppointmentConfirmationKey = "AppointmentConfirmation";

        private readonly string _settingsFilePath;
        private AppSettings _settings = new();
        private bool _isLoading;
        private string _currentTemplateKey = TemplateFirstContactKey;

        public MailSettings CurrentMailSettings => _settings.Mail;
        public WorkflowSettings CurrentWorkflowSettings => _settings.Workflow;
        public MailTemplateSettings CurrentMailTemplateSettings => _settings.Templates;
        internal HelpTopic CurrentHelpTopic => tabSettings.SelectedTab?.Text switch
        {
            "Debug" => HelpTopic.Data,
            "Ablauf" => HelpTopic.WorkflowSettings,
            "Mailvorlagen" => HelpTopic.FirstContactMail,
            _ => HelpTopic.MailSettings
        };

        internal Func<Task>? ResetLocalDataAsync { get; set; }

        private async Task ConfirmLocalDataResetAsync()
        {
            if (ResetLocalDataAsync is not { } reset) return;
            if (MessageBox.Show(this,
                    "Alle lokalen Aufgaben, Praxis- und Rohdaten, Mailverläufe, Entwürfe im Postausgang, " +
                    "empfangenen Dateien und Praxisordner werden dauerhaft gelöscht.\n\n" +
                    "Deine gespeicherten Einstellungen und Mailvorlagen bleiben erhalten. Die Mails im Serverpostfach bleiben vorhanden.\n\n" +
                    "Lokale Arbeitsdaten jetzt zurücksetzen?",
                    "Lokale Arbeitsdaten zurücksetzen", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

            try
            {
                await reset();
                MessageBox.Show(this, "Die lokalen Arbeitsdaten wurden zurückgesetzt.",
                    "Datenreset", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "Der Datenreset konnte nicht vollständig abgeschlossen werden.\n\n" + error.Message,
                    "Datenreset", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }


        public SettingsForm()
        {
            InitializeComponent();

            _settingsFilePath = GetSettingsFilePath();

            InitializeEvents();
            InitializeProviderComboBox();
            InitializeBundeslandComboBox();

            LoadSettingsFromDisk();
            LoadSettingsIntoForm();
        }

        private void InitializeEvents()
        {
            cmbMailProvider.SelectedIndexChanged -= cmbMailProvider_SelectedIndexChanged;
            cmbMailProvider.SelectedIndexChanged += cmbMailProvider_SelectedIndexChanged;

            chkShowPassword.CheckedChanged -= chkShowPassword_CheckedChanged;
            chkShowPassword.CheckedChanged += chkShowPassword_CheckedChanged;

            btnSaveSettings.Click -= btnSaveSettings_Click;
            btnSaveSettings.Click += btnSaveSettings_Click;

            btnCancel.Click -= btnCancel_Click;
            btnCancel.Click += btnCancel_Click;

            btnTestMailSettings.Click -= btnTestMailSettings_Click;
            btnTestMailSettings.Click += btnTestMailSettings_Click;

            trkMailDelaySeconds.ValueChanged -= trkMailDelaySeconds_ValueChanged;
            trkMailDelaySeconds.ValueChanged += trkMailDelaySeconds_ValueChanged;

            btnBrowseDefaultAttachmentFolder.Click -= btnBrowseDefaultAttachmentFolder_Click;
            btnBrowseDefaultAttachmentFolder.Click += btnBrowseDefaultAttachmentFolder_Click;

            chkShowOnlineSearchDebug.CheckedChanged -= chkShowOnlineSearchDebug_CheckedChanged;
            chkShowOnlineSearchDebug.CheckedChanged += chkShowOnlineSearchDebug_CheckedChanged;

            chkDebugElevenSixteenSearch.CheckedChanged -= SearchDebugCheckBox_CheckedChanged;
            chkDebugOpenStreetMapSearch.CheckedChanged -= SearchDebugCheckBox_CheckedChanged;
            chkDebugWebSearch.CheckedChanged -= SearchDebugCheckBox_CheckedChanged;
            chkDebugKvRegisterSearch.CheckedChanged -= SearchDebugCheckBox_CheckedChanged;
            chkDebugClinicSourcesSearch.CheckedChanged -= SearchDebugCheckBox_CheckedChanged;

            chkDebugElevenSixteenSearch.CheckedChanged += SearchDebugCheckBox_CheckedChanged;
            chkDebugOpenStreetMapSearch.CheckedChanged += SearchDebugCheckBox_CheckedChanged;
            chkDebugWebSearch.CheckedChanged += SearchDebugCheckBox_CheckedChanged;
            chkDebugKvRegisterSearch.CheckedChanged += SearchDebugCheckBox_CheckedChanged;
            chkDebugClinicSourcesSearch.CheckedChanged += SearchDebugCheckBox_CheckedChanged;

            rdoTemplateFirstContact.CheckedChanged -= TemplateMailType_CheckedChanged;
            rdoTemplateWaitingListFollowUp.CheckedChanged -= TemplateMailType_CheckedChanged;
            rdoTemplateNoResponseFollowUp.CheckedChanged -= TemplateMailType_CheckedChanged;
            rdoTemplateAppointmentConfirmation.CheckedChanged -= TemplateMailType_CheckedChanged;

            rdoTemplateFirstContact.CheckedChanged += TemplateMailType_CheckedChanged;
            rdoTemplateWaitingListFollowUp.CheckedChanged += TemplateMailType_CheckedChanged;
            rdoTemplateNoResponseFollowUp.CheckedChanged += TemplateMailType_CheckedChanged;
            rdoTemplateAppointmentConfirmation.CheckedChanged += TemplateMailType_CheckedChanged;
        }

        private void InitializeProviderComboBox()
        {
            cmbMailProvider.Items.Clear();

            
            cmbMailProvider.Items.Add("GMX");
            cmbMailProvider.Items.Add("Benutzerdefiniert");

            cmbMailProvider.SelectedItem = "GMX";
        }

        private void LoadSettingsFromDisk()
        {
            _settings = new AppSettingsStore(_settingsFilePath).Load();
        }

        private void LoadSettingsIntoForm()
        {
            _isLoading = true;

            MailSettings mail = _settings.Mail;
            MailTemplateSettings templates = _settings.Templates ?? new MailTemplateSettings();
            _settings.Templates = templates;
            EnsureMailTemplateDefaults(templates);

            SelectComboBoxValue(cmbMailProvider, mail.Provider, "GMX");

            txtDisplayName.Text = mail.DisplayName;
            txtEmailAddress.Text = mail.EmailAddress;
            txtCalendarExportRecipient.Text = mail.CalendarExportRecipient;
            numMessageSizeLimitMb.Value = DocumentDispatchMail.SizeLimitMb(mail);
            txtUserName.Text = mail.UserName;


            txtPassword.Text = UnprotectPassword(mail.EncryptedPassword);

            txtImapHost.Text = mail.ImapHost;
            numImapPort.Value = ClampPort(mail.ImapPort);
            chkImapUseSsl.Checked = mail.ImapUseSsl;

            txtSmtpHost.Text = mail.SmtpHost;
            numSmtpPort.Value = ClampPort(mail.SmtpPort);
            chkSmtpUseStartTls.Checked = mail.SmtpUseStartTls;

            trkMailDelaySeconds.Value = ClampTrackBarValue(
            mail.DelayBetweenMailsSeconds,
            trkMailDelaySeconds.Minimum,
            trkMailDelaySeconds.Maximum);

            UpdateMailDelaySecondsLabel();

            numNoResponseFollowUpDays.Value = ClampDays(_settings.Workflow.NoResponseFollowUpDays);
            numWaitingListFollowUpDays.Value = ClampDays(_settings.Workflow.WaitingListFollowUpDays);
            numPauseUncheckedFirstContactMailDays.Value = ClampDays(_settings.Workflow.PauseUncheckedFirstContactMailDays);
            numPauseUncheckedMailFollowUpDays.Value = ClampDays(_settings.Workflow.PauseUncheckedMailFollowUpDays);
            numPhoneRetryDays.Value = ClampDays(_settings.Workflow.PhoneRetryDays);
            numCallbackWaitDays.Value = ClampDays(_settings.Workflow.CallbackWaitDays);
            chkCheckMailOnStartup.Checked = _settings.Workflow.CheckMailOnStartup;
            numMailCheckIntervalMinutes.Value = Math.Clamp(_settings.Workflow.MailCheckIntervalMinutes, 0, 1440);
            txtDefaultAttachmentFolderPath.Text = _settings.Workflow.DefaultAttachmentFolderPath;
            SelectComboBoxValue(cmbBundesland, _settings.OnlineSearch.Bundesland, "");
            chkEditSearchTerms.Checked = _settings.OnlineSearch.EditSearchTerms;
            chkEditSpecialty.Checked = _settings.OnlineSearch.EditSpecialty;
            chkEnableOpenStreetMap.Checked = _settings.OnlineSearch.EnableOpenStreetMap;
            chkEnableWebSearch.Checked = _settings.OnlineSearch.EnableWebSearch;
            chkEnableKvRegister.Checked = _settings.OnlineSearch.EnableKvRegister;
            chkEnableClinicSources.Checked = _settings.OnlineSearch.EnableClinicSources;
            chkShowOnlineSearchDebug.Checked = _settings.OnlineSearch.ShowDebugPanel;
            chkShowMailDebug.Checked = _settings.ShowMailDebugWindow;
            chkShowClearTaskListButton.Checked = _settings.ShowClearTaskListButton;
            chkUsePrivateUpdateChannel.Checked = _settings.UsePrivateUpdateChannel;
            chkDebugElevenSixteenSearch.Checked = _settings.OnlineSearch.DebugElevenSixteenSearch;
            chkDebugOpenStreetMapSearch.Checked = _settings.OnlineSearch.DebugOpenStreetMapSearch;
            chkDebugWebSearch.Checked = _settings.OnlineSearch.DebugWebSearch;
            chkDebugKvRegisterSearch.Checked = _settings.OnlineSearch.DebugKvRegisterSearch;
            chkDebugClinicSourcesSearch.Checked = _settings.OnlineSearch.DebugClinicSourcesSearch;

            _currentTemplateKey = TemplateFirstContactKey;
            rdoTemplateFirstContact.Checked = true;
            rdoTemplateWaitingListFollowUp.Checked = false;
            rdoTemplateNoResponseFollowUp.Checked = false;
            rdoTemplateAppointmentConfirmation.Checked = false;
            LoadMailTemplateIntoEditor(_currentTemplateKey);

            txtPassword.UseSystemPasswordChar = !chkShowPassword.Checked;

            _isLoading = false;

            if (string.IsNullOrWhiteSpace(txtImapHost.Text) &&
                string.IsNullOrWhiteSpace(txtSmtpHost.Text))
            {
                ApplyProviderDefaults();
            }
        }

        private void SaveFormIntoSettings()
        {
            SaveCurrentMailTemplateEditor();

            _settings.Mail.Provider = cmbMailProvider.SelectedItem?.ToString() ?? "Benutzerdefiniert";

            _settings.Mail.DisplayName = txtDisplayName.Text.Trim();
            _settings.Mail.EmailAddress = txtEmailAddress.Text.Trim();
            _settings.Mail.CalendarExportRecipient = txtCalendarExportRecipient.Text.Trim();
            _settings.Mail.MessageSizeLimitMb = (int)numMessageSizeLimitMb.Value;
            _settings.Mail.UserName = txtUserName.Text.Trim();

            _settings.Mail.EncryptedPassword = ProtectPassword(txtPassword.Text);

            _settings.Mail.ImapHost = txtImapHost.Text.Trim();
            _settings.Mail.ImapPort = (int)numImapPort.Value;
            _settings.Mail.ImapUseSsl = chkImapUseSsl.Checked;

            _settings.Mail.SmtpHost = txtSmtpHost.Text.Trim();
            _settings.Mail.SmtpPort = (int)numSmtpPort.Value;
            _settings.Mail.SmtpUseStartTls = chkSmtpUseStartTls.Checked;

            _settings.Mail.DelayBetweenMailsSeconds = trkMailDelaySeconds.Value;

            _settings.Workflow.NoResponseFollowUpDays = (int)numNoResponseFollowUpDays.Value;
            _settings.Workflow.WaitingListFollowUpDays = (int)numWaitingListFollowUpDays.Value;
            _settings.Workflow.PauseUncheckedFirstContactMailDays = (int)numPauseUncheckedFirstContactMailDays.Value;
            _settings.Workflow.PauseUncheckedMailFollowUpDays = (int)numPauseUncheckedMailFollowUpDays.Value;
            _settings.Workflow.PhoneRetryDays = (int)numPhoneRetryDays.Value;
            _settings.Workflow.CallbackWaitDays = (int)numCallbackWaitDays.Value;
            _settings.Workflow.CheckMailOnStartup = chkCheckMailOnStartup.Checked;
            _settings.Workflow.MailCheckIntervalMinutes = (int)numMailCheckIntervalMinutes.Value;
            _settings.Workflow.DefaultAttachmentFolderPath = txtDefaultAttachmentFolderPath.Text.Trim();
            _settings.OnlineSearch.Bundesland = cmbBundesland.SelectedItem?.ToString() ?? "";
            _settings.OnlineSearch.EditSearchTerms = chkEditSearchTerms.Checked;
            _settings.OnlineSearch.EditSpecialty = chkEditSpecialty.Checked;
            _settings.OnlineSearch.EnableOpenStreetMap = chkEnableOpenStreetMap.Checked;
            _settings.OnlineSearch.EnableWebSearch = chkEnableWebSearch.Checked;
            _settings.OnlineSearch.EnableKvRegister = chkEnableKvRegister.Checked;
            _settings.OnlineSearch.EnableClinicSources = chkEnableClinicSources.Checked;
            _settings.OnlineSearch.ShowDebugPanel = chkShowOnlineSearchDebug.Checked;
            _settings.ShowMailDebugWindow = chkShowMailDebug.Checked;
            _settings.ShowClearTaskListButton = chkShowClearTaskListButton.Checked;
            _settings.UsePrivateUpdateChannel = chkUsePrivateUpdateChannel.Checked;
            _settings.OnlineSearch.DebugElevenSixteenSearch = chkDebugElevenSixteenSearch.Checked;
            _settings.OnlineSearch.DebugOpenStreetMapSearch = chkDebugOpenStreetMapSearch.Checked;
            _settings.OnlineSearch.DebugWebSearch = chkDebugWebSearch.Checked;
            _settings.OnlineSearch.DebugKvRegisterSearch = chkDebugKvRegisterSearch.Checked;
            _settings.OnlineSearch.DebugClinicSourcesSearch = chkDebugClinicSourcesSearch.Checked;

        }

        private void TemplateMailType_CheckedChanged(object? sender, EventArgs e)
        {
            if (_isLoading)
            {
                return;
            }

            string selectedTemplateKey = GetSelectedTemplateKey();

            if (_currentTemplateKey == selectedTemplateKey)
            {
                return;
            }

            SaveCurrentMailTemplateEditor();
            _currentTemplateKey = selectedTemplateKey;
            LoadMailTemplateIntoEditor(_currentTemplateKey);
        }

        private string GetSelectedTemplateKey()
        {
            if (rdoTemplateWaitingListFollowUp.Checked)
            {
                return TemplateWaitingListFollowUpKey;
            }

            if (rdoTemplateNoResponseFollowUp.Checked)
            {
                return TemplateNoResponseFollowUpKey;
            }

            if (rdoTemplateAppointmentConfirmation.Checked)
            {
                return TemplateAppointmentConfirmationKey;
            }

            return TemplateFirstContactKey;
        }

        private void LoadMailTemplateIntoEditor(string templateKey)
        {
            _settings.Templates ??= new MailTemplateSettings();
            MailTemplateSettings templates = _settings.Templates;
            EnsureMailTemplateDefaults(templates);

            if (templateKey == TemplateWaitingListFollowUpKey)
            {
                txtTemplateSubject.Text = templates.WaitingListFollowUpSubject;
                txtTemplateBody.Text = templates.WaitingListFollowUpBody;
                return;
            }

            if (templateKey == TemplateNoResponseFollowUpKey)
            {
                txtTemplateSubject.Text = templates.NoResponseFollowUpSubject;
                txtTemplateBody.Text = templates.NoResponseFollowUpBody;
                return;
            }

            if (templateKey == TemplateAppointmentConfirmationKey)
            {
                txtTemplateSubject.Text = templates.AppointmentConfirmationSubject;
                txtTemplateBody.Text = templates.AppointmentConfirmationBody;
                return;
            }

            txtTemplateSubject.Text = templates.FirstContactSubject;
            txtTemplateBody.Text = templates.FirstContactBody;
        }

        private static void EnsureMailTemplateDefaults(MailTemplateSettings templates)
        {
            MailTemplateSettings defaults = new();

            if (string.IsNullOrWhiteSpace(templates.FirstContactSubject))
            {
                templates.FirstContactSubject = defaults.FirstContactSubject;
            }

            if (string.IsNullOrWhiteSpace(templates.FirstContactBody))
            {
                templates.FirstContactBody = defaults.FirstContactBody;
            }

            if (string.IsNullOrWhiteSpace(templates.WaitingListFollowUpSubject))
            {
                templates.WaitingListFollowUpSubject = defaults.WaitingListFollowUpSubject;
            }

            if (string.IsNullOrWhiteSpace(templates.WaitingListFollowUpBody))
            {
                templates.WaitingListFollowUpBody = defaults.WaitingListFollowUpBody;
            }

            if (string.IsNullOrWhiteSpace(templates.NoResponseFollowUpSubject))
            {
                templates.NoResponseFollowUpSubject = defaults.NoResponseFollowUpSubject;
            }

            if (string.IsNullOrWhiteSpace(templates.NoResponseFollowUpBody))
            {
                templates.NoResponseFollowUpBody = defaults.NoResponseFollowUpBody;
            }

            if (string.IsNullOrWhiteSpace(templates.AppointmentConfirmationSubject))
            {
                templates.AppointmentConfirmationSubject = defaults.AppointmentConfirmationSubject;
            }

            if (string.IsNullOrWhiteSpace(templates.AppointmentConfirmationBody))
            {
                templates.AppointmentConfirmationBody = defaults.AppointmentConfirmationBody;
            }
        }

        private void SaveCurrentMailTemplateEditor()
        {
            _settings.Templates ??= new MailTemplateSettings();
            MailTemplateSettings templates = _settings.Templates;

            if (_currentTemplateKey == TemplateWaitingListFollowUpKey)
            {
                templates.WaitingListFollowUpSubject = txtTemplateSubject.Text.Trim();
                templates.WaitingListFollowUpBody = txtTemplateBody.Text;
                return;
            }

            if (_currentTemplateKey == TemplateNoResponseFollowUpKey)
            {
                templates.NoResponseFollowUpSubject = txtTemplateSubject.Text.Trim();
                templates.NoResponseFollowUpBody = txtTemplateBody.Text;
                return;
            }

            if (_currentTemplateKey == TemplateAppointmentConfirmationKey)
            {
                templates.AppointmentConfirmationSubject = txtTemplateSubject.Text.Trim();
                templates.AppointmentConfirmationBody = txtTemplateBody.Text;
                return;
            }

            templates.FirstContactSubject = txtTemplateSubject.Text.Trim();
            templates.FirstContactBody = txtTemplateBody.Text;
        }

        private void InsertTemplatePlaceholderAtCursor(string placeholder)
        {
            int selectionStart = txtTemplateBody.SelectionStart;

            txtTemplateBody.Text = txtTemplateBody.Text.Insert(selectionStart, placeholder);
            txtTemplateBody.SelectionStart = selectionStart + placeholder.Length;
            txtTemplateBody.Focus();
        }

        private void SearchDebugCheckBox_CheckedChanged(object? sender, EventArgs e)
        {
            if (_isLoading)
            {
                return;
            }

            if (sender is CheckBox checkBox && checkBox.Checked)
            {
                chkShowOnlineSearchDebug.Checked = true;
            }
        }

        private void chkShowOnlineSearchDebug_CheckedChanged(object? sender, EventArgs e)
        {
            if (_isLoading || chkShowOnlineSearchDebug.Checked)
            {
                return;
            }

            chkDebugElevenSixteenSearch.Checked = false;
            chkDebugOpenStreetMapSearch.Checked = false;
            chkDebugWebSearch.Checked = false;
            chkDebugKvRegisterSearch.Checked = false;
            chkDebugClinicSourcesSearch.Checked = false;
        }

        private void InitializeBundeslandComboBox()
        {
            cmbBundesland.Items.Clear();
            cmbBundesland.Items.Add("");
            cmbBundesland.Items.Add("Baden-Württemberg");
            cmbBundesland.Items.Add("Bayern");
            cmbBundesland.Items.Add("Berlin");
            cmbBundesland.Items.Add("Brandenburg");
            cmbBundesland.Items.Add("Bremen");
            cmbBundesland.Items.Add("Hamburg");
            cmbBundesland.Items.Add("Hessen");
            cmbBundesland.Items.Add("Mecklenburg-Vorpommern");
            cmbBundesland.Items.Add("Niedersachsen");
            cmbBundesland.Items.Add("Nordrhein-Westfalen");
            cmbBundesland.Items.Add("Rheinland-Pfalz");
            cmbBundesland.Items.Add("Saarland");
            cmbBundesland.Items.Add("Sachsen");
            cmbBundesland.Items.Add("Sachsen-Anhalt");
            cmbBundesland.Items.Add("Schleswig-Holstein");
            cmbBundesland.Items.Add("Thüringen");
            cmbBundesland.SelectedIndex = 0;
        }

        private void btnBrowseDefaultAttachmentFolder_Click(object? sender, EventArgs e)
        {
            using FolderBrowserDialog dialog = new()
            {
                Description = "Standardordner für Anhänge auswählen",
                UseDescriptionForTitle = true,
                SelectedPath = Directory.Exists(txtDefaultAttachmentFolderPath.Text)
                    ? txtDefaultAttachmentFolderPath.Text
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                txtDefaultAttachmentFolderPath.Text = dialog.SelectedPath;
            }
        }

        private void trkMailDelaySeconds_ValueChanged(object? sender, EventArgs e)
        {
            UpdateMailDelaySecondsLabel();
        }

        private void UpdateMailDelaySecondsLabel()
        {
            lblMailDelaySecondsValue.Text = $"{trkMailDelaySeconds.Value} Sekunden";
        }

        private int ClampTrackBarValue(int value, int minimum, int maximum)
        {
            if (value < minimum)
            {
                return minimum;
            }

            if (value > maximum)
            {
                return maximum;
            }

            return value;
        }

        private decimal ClampDays(int days)
        {
            if (days < 1)
            {
                return 1;
            }

            if (days > 365)
            {
                return 365;
            }

            return days;
        }

        private void SaveSettingsToDisk()
        {
            new AppSettingsStore(_settingsFilePath).Save(_settings);
        }

        private void cmbMailProvider_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_isLoading)
            {
                return;
            }

            ApplyProviderDefaults();
        }

        private void ApplyProviderDefaults()
        {
            string provider = cmbMailProvider.SelectedItem?.ToString() ?? "";

            if (provider == "GMX")
            {
                txtImapHost.Text = "imap.gmx.net";
                numImapPort.Value = 993;
                chkImapUseSsl.Checked = true;

                txtSmtpHost.Text = "mail.gmx.net";
                numSmtpPort.Value = 587;
                chkSmtpUseStartTls.Checked = true;

                if (string.IsNullOrWhiteSpace(txtUserName.Text))
                {
                    txtUserName.Text = txtEmailAddress.Text.Trim();
                }

                return;
            }

            if (provider == "Benutzerdefiniert")
            {
                return;
            }
        }

        private void chkShowPassword_CheckedChanged(object? sender, EventArgs e)
        {
            txtPassword.UseSystemPasswordChar = !chkShowPassword.Checked;
        }

        private void btnSaveSettings_Click(object? sender, EventArgs e)
        {
            if (!ValidateMailSettings())
            {
                return;
            }

            string calendarRecipient = txtCalendarExportRecipient.Text.Trim();
            if (calendarRecipient.Length > 0 && !System.Net.Mail.MailAddress.TryCreate(calendarRecipient, out _))
            {
                MessageBox.Show(this, "Bitte gib für den Kalenderexport eine gültige E-Mail-Adresse ein.",
                    "Kalenderexport", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                tabSettings.SelectedTab = tabMail;
                txtCalendarExportRecipient.Focus();
                return;
            }

            SaveFormIntoSettings();
            SaveSettingsToDisk();

            MessageBox.Show(
                "Die Einstellungen wurden gespeichert.",
                "Einstellungen gespeichert",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );

            DialogResult = DialogResult.OK;
            Close();
        }

        private void btnCancel_Click(object? sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private async void btnTestMailSettings_Click(object? sender, EventArgs e)
        {
            if (!ValidateMailSettings())
            {
                return;
            }

            btnTestMailSettings.Enabled = false;
            btnTestMailSettings.Text = "Teste...";

            try
            {
                string password = txtPassword.Text;

                await TestSmtpConnectionAsync(password);
                int inboxMessageCount = await TestImapConnectionAsync(password);

                MessageBox.Show(
                    "Verbindungstest erfolgreich.\n\n" +
                    "SMTP: Testmail wurde gesendet.\n" +
                    "IMAP: Posteingang konnte geöffnet werden.\n" +
                    $"Nachrichten im Posteingang: {inboxMessageCount}",
                    "Mailverbindung erfolgreich",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Der Verbindungstest ist fehlgeschlagen.\n\n" +
                    ex.Message +
                    "\n\nHinweise:\n" +
                    "- Prüfe E-Mail-Adresse und Passwort/App-Passwort.\n" +
                    "- Prüfe, ob IMAP/POP3 im Postfach aktiviert ist.\n" +
                    "- Prüfe Server, Ports und SSL/TLS-Einstellungen.",
                    "Verbindungstest fehlgeschlagen",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
            finally
            {
                btnTestMailSettings.Enabled = true;
                btnTestMailSettings.Text = "Verbindung testen";
            }
        }

        private Task TestSmtpConnectionAsync(string password)
        {
            MailSettings settings = new()
            {
                EmailAddress = txtEmailAddress.Text.Trim(),
                DisplayName = txtDisplayName.Text.Trim(),
                UserName = txtUserName.Text.Trim(),
                SmtpHost = txtSmtpHost.Text.Trim(),
                SmtpPort = (int)numSmtpPort.Value,
                SmtpUseStartTls = chkSmtpUseStartTls.Checked
            };

            return new MailService().SendMessageAsync(settings, password,
                settings.DisplayName, settings.EmailAddress, "TherapieTerminPlaner - SMTP Testmail",
                "Dies ist eine automatische Testmail vom TherapieTerminPlaner.");
        }

        private async Task<int> TestImapConnectionAsync(string password)
        {
            MailSettings settings = new()
            {
                UserName = txtUserName.Text.Trim(),
                ImapHost = txtImapHost.Text.Trim(),
                ImapPort = (int)numImapPort.Value,
                ImapUseSsl = chkImapUseSsl.Checked
            };
            using var imapClient = await new MailService().OpenInboxAsync(settings, password, FolderAccess.ReadOnly);
            int messageCount = imapClient.Inbox.Count;
            await imapClient.DisconnectAsync(true);
            return messageCount;
        }

        private bool ValidateMailSettings()
        {
            if (string.IsNullOrWhiteSpace(txtEmailAddress.Text))
            {
                MessageBox.Show(
                    "Bitte gib eine E-Mail-Adresse ein.",
                    "E-Mail-Adresse fehlt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                txtEmailAddress.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtUserName.Text))
            {
                MessageBox.Show(
                    "Bitte gib einen Benutzernamen ein.",
                    "Benutzername fehlt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                txtUserName.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtPassword.Text))
            {
                MessageBox.Show(
                    "Bitte gib ein Passwort oder App-Passwort ein.",
                    "Passwort fehlt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                txtPassword.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtImapHost.Text))
            {
                MessageBox.Show(
                    "Bitte gib einen IMAP-Server ein.",
                    "IMAP-Server fehlt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                txtImapHost.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtSmtpHost.Text))
            {
                MessageBox.Show(
                    "Bitte gib einen SMTP-Server ein.",
                    "SMTP-Server fehlt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                txtSmtpHost.Focus();
                return false;
            }

            return true;
        }

        private string ProtectPassword(string password)
        {
            return PasswordProtector.Protect(password);
        }

        private string UnprotectPassword(string encryptedPassword)
        {
            return PasswordProtector.Unprotect(encryptedPassword);
        }

        private decimal ClampPort(int port)
        {
            if (port < 1)
            {
                return 1;
            }

            if (port > 65535)
            {
                return 65535;
            }

            return port;
        }

        private void SelectComboBoxValue(ComboBox comboBox, string value, string fallback)
        {
            if (comboBox.Items.Contains(value))
            {
                comboBox.SelectedItem = value;
                return;
            }

            if (comboBox.Items.Contains(fallback))
            {
                comboBox.SelectedItem = fallback;
                return;
            }

            if (comboBox.Items.Count > 0)
            {
                comboBox.SelectedIndex = 0;
            }
        }

        private string GetSettingsFilePath()
        {
            return AppPaths.SettingsFilePath;
        }
    }
}
