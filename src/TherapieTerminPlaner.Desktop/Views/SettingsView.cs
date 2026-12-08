using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MailKit;

namespace TherapieTerminPlaner
{
    /// <summary>Avalonia-Port von SettingsForm (Einstellungen als Arbeitsbereich-Tab).</summary>
    internal sealed class SettingsView : UserControl
    {
        private const string TemplateFirstContactKey = "FirstContact";
        private const string TemplateWaitingListFollowUpKey = "WaitingListFollowUp";
        private const string TemplateNoResponseFollowUpKey = "NoResponseFollowUp";
        private const string TemplateAppointmentConfirmationKey = "AppointmentConfirmation";

        private static readonly string[] Bundeslaender =
        {
            "", "Baden-Württemberg", "Bayern", "Berlin", "Brandenburg", "Bremen", "Hamburg", "Hessen",
            "Mecklenburg-Vorpommern", "Niedersachsen", "Nordrhein-Westfalen", "Westfalen-Lippe", "Rheinland-Pfalz", "Saarland",
            "Sachsen", "Sachsen-Anhalt", "Schleswig-Holstein", "Thüringen"
        };

        private readonly TabControl _tabs = new();
        private readonly TabItem _tabMail = new() { Header = "Mail" };
        private readonly TabItem _tabFlow = new() { Header = "Ablauf" };
        private readonly TabItem _tabTemplates = new() { Header = "Mailvorlagen" };
        private readonly TabItem _tabDebug = new() { Header = "Debug" };

        private AppSettings _settings = new();
        private bool _isLoading;
        private string _currentTemplateKey = TemplateFirstContactKey;

        // Mail
        private readonly ComboBox _provider = new() { ItemsSource = ProviderNames, HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly TextBox _displayName = new();
        private readonly TextBox _email = new();
        private readonly TextBox _userName = new();
        private readonly TextBox _password = new() { PasswordChar = '●' };
        private readonly CheckBox _showPassword = new() { Content = "anzeigen" };
        private readonly TextBox _calendarRecipient = new();
        private readonly NumericUpDown _sizeLimit = new() { Minimum = 1, Maximum = 100, Increment = 1, FormatString = "0" };
        private readonly TextBox _imapHost = new();
        private readonly NumericUpDown _imapPort = Port();
        private readonly CheckBox _imapSsl = new() { Content = "SSL/TLS verwenden" };
        private readonly TextBox _smtpHost = new();
        private readonly NumericUpDown _smtpPort = Port();
        private readonly CheckBox _smtpTls = new() { Content = "STARTTLS/SSL verwenden" };
        private readonly Button _testButton = Ui.Button("Verbindung testen", 160);
        private readonly ComboBox _sendMode = new()
        {
            ItemsSource = new[] { "Eigenes Postfach (IMAP/SMTP)", "Lokales Mailprogramm (Outlook, Thunderbird, Apple Mail …)" },
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        private readonly TextBlock _sendModeHint = Ui.Text(foreground: Ui.GrayText);
        private readonly Dictionary<Control, TextBlock> _requiredLabels = new();
        private Control? _smtpGroup;

        // Darstellung
        private readonly ComboBox _closeBehavior = new() { ItemsSource = new[] { "Jedes Mal fragen", "Im Hintergrund weiterlaufen", "Programm beenden" }, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly ComboBox _themeMode = new() { ItemsSource = new[] { "System", "Hell", "Dunkel" }, Width = 200, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TabItem _tabAppearance = new() { Header = "Darstellung" };

        private bool UsesLocalMailClient => _sendMode.SelectedIndex == 1;

        // Ablauf
        private readonly NumericUpDown _noResponseDays = Days();
        private readonly NumericUpDown _waitingListDays = Days();
        private readonly NumericUpDown _callbackWaitDays = Days();
        private readonly NumericUpDown _pauseFirstContactDays = Days();
        private readonly NumericUpDown _pauseFollowUpDays = Days();
        private readonly NumericUpDown _phoneRetryDays = Days();
        private readonly Slider _mailDelay = new() { Minimum = 1, Maximum = 120, TickFrequency = 1, IsSnapToTickEnabled = true };
        private readonly TextBlock _mailDelayLabel = Ui.Text("10 Sekunden");
        private readonly CheckBox _checkOnStartup = new() { Content = "Beim Start neue Mails abrufen und auswerten" };
        private readonly NumericUpDown _checkInterval = new() { Minimum = 0, Maximum = 1440, Increment = 1, FormatString = "0" };
        private readonly TextBox _attachmentFolder = new();
        private readonly ComboBox _bundesland = new() { ItemsSource = Bundeslaender, HorizontalAlignment = HorizontalAlignment.Stretch };

        // Vorlagen
        private readonly RadioButton _rdoFirstContact = Radio("Erstkontaktmail");
        private readonly RadioButton _rdoWaitingList = Radio("Nachfrage wegen Warteliste");
        private readonly RadioButton _rdoNoResponse = Radio("Nachfrage bei keiner Antwort");
        private readonly RadioButton _rdoAppointment = Radio("Terminbestätigung");
        private readonly TextBox _templateSubject = new();
        private readonly TextBox _templateBody = Ui.MultiLineBox();

        // Debug
        private readonly CheckBox _showSearchDebug = new() { Content = "Debugfenster für Online-Suche anzeigen" };
        private readonly CheckBox _debug116117 = new() { Content = "116117.de-Suche manuell/debuggen" };
        private readonly CheckBox _debugOsm = new() { Content = "OpenStreetMap-Suche manuell/debuggen" };
        private readonly CheckBox _debugWeb = new() { Content = "Internetsuche manuell/debuggen" };
        private readonly CheckBox _debugKv = new() { Content = "KV-Register-Suche manuell/debuggen" };
        private readonly CheckBox _debugClinics = new() { Content = "Kliniken/Ambulanzen/MVZ manuell/debuggen" };
        private readonly CheckBox _showMailDebug = new() { Content = "Debugfenster für Mail und Aufgaben anzeigen" };
        private readonly CheckBox _editSearchTerms = new() { Content = "Suchbegriffe bearbeiten" };
        private readonly CheckBox _editSpecialty = new() { Content = "Fachrichtung bearbeiten" };
        private readonly CheckBox _enableOsm = new() { Content = "OpenStreetMap / Overpass freigeben" };
        private readonly CheckBox _enableWeb = new() { Content = "Internetsuche freigeben" };
        private readonly CheckBox _enableKv = new() { Content = "KV-Register freigeben" };
        private readonly CheckBox _enableClinics = new() { Content = "Kliniken / Ambulanzen / MVZ freigeben" };

        /// <summary>Wird ausgelöst, wenn gespeichert (true) oder abgebrochen (false) wurde.</summary>
        public event EventHandler<bool>? Closed;

        public MailSettings CurrentMailSettings => _settings.Mail;
        public WorkflowSettings CurrentWorkflowSettings => _settings.Workflow;
        public MailTemplateSettings CurrentMailTemplateSettings => _settings.Templates;

        internal HelpTopic CurrentHelpTopic => ((_tabs.SelectedItem as TabItem)?.Header as string) switch
        {
            "Debug" => HelpTopic.Data,
            "Darstellung" => HelpTopic.Design,
            "Mailvorlagen" => HelpTopic.Templates,
            "Ablauf" => HelpTopic.WorkflowSettings,
            _ => HelpTopic.MailSettings
        };

        internal Func<Task>? ResetLocalDataAsync { get; set; }

        public SettingsView()
        {
            BuildUi();
            WireEvents();
            _settings = new AppSettingsStore(AppPaths.SettingsFilePath).Load();
            LoadSettingsIntoForm();
        }

        private static NumericUpDown Port() => new() { Minimum = 1, Maximum = 65535, Increment = 1, FormatString = "0", Width = 130, HorizontalAlignment = HorizontalAlignment.Left };
        private static NumericUpDown Days() => new() { Minimum = 1, Maximum = 365, Increment = 1, FormatString = "0", Width = 130, HorizontalAlignment = HorizontalAlignment.Left };
        private static RadioButton Radio(string text) => new() { Content = text, GroupName = "template", Margin = new Thickness(0, 0, 22, 0) };

        private static TextBlock Label(string text) => Ui.Text(text);

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, TextBlock> LabelForTable = new();
        private static readonly LabelLookup LabelFor = new();

        private sealed class LabelLookup
        {
            public TextBlock? this[Control control]
            {
                get => LabelForTable.TryGetValue(control, out TextBlock? label) ? label : null;
                set { if (value != null) LabelForTable.AddOrUpdate(control, value); }
            }
        }

        private void UpdateRequiredMarkers()
        {
            bool server = !UsesLocalMailClient;
            void Mark(Control control, bool required)
            {
                TextBlock? label = LabelFor[control];
                if (label != null) Ui.SetRequired(label, required);
            }
            Mark(_email, server);
            Mark(_userName, server);
            Mark(_password, server);
            Mark(_imapHost, server);
            Mark(_smtpHost, server);
            Mark(_imapPort, server);
            Mark(_smtpPort, server);
            if (_smtpGroup != null) _smtpGroup.IsVisible = server;
            _sendModeHint.Text = server
                ? "Mails werden direkt über dein Postfach versendet. Antworten werden per IMAP abgerufen."
                : "Jede Mail wird nach deiner Bestätigung in deinem Mailprogramm geöffnet und dort von dir abgeschickt. " +
                  "Automatischer Versand ist dabei aus. Antworten werden nur abgerufen, wenn IMAP ausgefüllt ist.";
        }

        private static Grid Form(params (string Label, Control Control)[] rows)
        {
            Grid grid = Ui.Grid(string.Join(",", rows.Select(_ => "Auto")), "260,*");
            grid.RowSpacing = 8;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].Label.Length > 0)
                {
                    TextBlock label = grid.Add(Ui.RequiredLabel(rows[i].Label), i, 0);
                    Ui.SetRequired(label, false);
                    LabelFor[rows[i].Control] = label;
                }
                grid.Add(rows[i].Control, i, rows[i].Label.Length > 0 ? 1 : 0, columnSpan: rows[i].Label.Length > 0 ? 1 : 2);
            }
            return grid;
        }

        private static Control Group(string title, Control content)
        {
            StackPanel panel = new() { Margin = new Thickness(0, 10, 0, 0) };
            panel.Children.Add(Ui.Text(title, bold: true));
            panel.Children.Add(new Border
            {
                BorderBrush = Ui.BorderGray, BorderThickness = new Thickness(1), Padding = new Thickness(12),
                Margin = new Thickness(0, 4, 0, 0), Child = content
            });
            return panel;
        }

        private static ScrollViewer Scroll(Control content) => new()
        {
            Content = new Border { Padding = new Thickness(16), Child = content },
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };

        private void BuildUi()
        {
            // --- Mail ---
            Grid passwordRow = Ui.Grid("Auto,Auto", "*,Auto");
            passwordRow.Add(_password);
            passwordRow.Add(_showPassword, 0, 1).Margin = new Thickness(8, 0, 0, 0);
            TextBlock passwordHint = Ui.Text(OperatingSystem.IsWindows()
                    ? "🔒 Das Passwort wird verschlüsselt gespeichert (Windows-Datenschutz, nur für dein Benutzerkonto lesbar)."
                    : "🔒 Das Passwort wird verschlüsselt gespeichert (AES-256, Schlüssel im Schlüsselbund des Systems).",
                foreground: Ui.GrayText);
            passwordHint.FontSize = 12;
            passwordHint.Margin = new Thickness(0, 4, 0, 0);
            passwordRow.Add(passwordHint, 1, 0, columnSpan: 2);

            Grid imap = Form(("Server", _imapHost), ("Port", _imapPort), ("", _imapSsl));
            Grid smtp = Form(("Server", _smtpHost), ("Port", _smtpPort), ("", _smtpTls));
            imap.ColumnDefinitions[0].Width = new GridLength(80);
            smtp.ColumnDefinitions[0].Width = new GridLength(80);

            StackPanel mail = new() { Spacing = 4 };
            mail.Children.Add(Ui.Text("Felder mit * sind Pflichtfelder.", foreground: Ui.GrayText));
            Grid sendMode = Form(("Versand über", _sendMode));
            mail.Children.Add(sendMode);
            _sendModeHint.Margin = new Thickness(260, 0, 0, 6);
            mail.Children.Add(_sendModeHint);
            mail.Children.Add(Form(
                ("Anbieter", _provider), ("Anzeigename", _displayName), ("E-Mail-Adresse", _email),
                ("Benutzername", _userName), ("Passwort", passwordRow),
                ("Kalenderexport an", _calendarRecipient), ("Mailgröße (MB)", _sizeLimit)));
            LabelFor[_password] = LabelFor[passwordRow];
            mail.Children.Add(Group("IMAP (Antworten abrufen)", imap));
            _smtpGroup = Group("SMTP (Mails senden)", smtp);
            mail.Children.Add(_smtpGroup);
            _testButton.HorizontalAlignment = HorizontalAlignment.Left;
            _testButton.Margin = new Thickness(0, 12, 0, 0);
            mail.Children.Add(_testButton);
            _tabMail.Content = Scroll(mail);

            // --- Ablauf ---
            Grid delay = Ui.Grid("Auto", "*,110");
            delay.Add(_mailDelay);
            delay.Add(_mailDelayLabel, 0, 1).Margin = new Thickness(10, 0, 0, 0);
            Grid folder = Ui.Grid("Auto", "*,Auto");
            folder.Add(_attachmentFolder);
            Button browse = Ui.Button("...", 40);
            browse.Click += async (_, _) => await BrowseAttachmentFolderAsync();
            folder.Add(browse, 0, 1).Margin = new Thickness(6, 0, 0, 0);

            _tabFlow.Content = Scroll(Form(
                ("Nachfrage ohne Antwort nach Tagen", _noResponseDays),
                ("Warteliste nachfragen nach Tagen", _waitingListDays),
                ("Auf Rückruf warten (Tage)", _callbackWaitDays),
                ("Abgewählte Erstkontakt-Mails pausieren", _pauseFirstContactDays),
                ("Abgewählte Nachfass-Mails pausieren", _pauseFollowUpDays),
                ("Telefonisch erneut versuchen nach Tagen", _phoneRetryDays),
                ("Verzögerung zwischen Mails", delay),
                ("", _checkOnStartup),
                ("Mailabruf alle Minuten (0 = aus)", _checkInterval),
                ("Standardordner für Anhänge", folder),
                ("Bundesland für KV-Suche", _bundesland)));
            _checkInterval.Width = 130;
            _checkInterval.HorizontalAlignment = HorizontalAlignment.Left;

            // --- Mailvorlagen ---
            WrapPanel types = new();
            foreach (RadioButton radio in new[] { _rdoFirstContact, _rdoWaitingList, _rdoNoResponse, _rdoAppointment })
                types.Children.Add(radio);

            WrapPanel placeholders = new() { Orientation = Orientation.Vertical };
            string[] placeholderTexts =
            {
                MailTemplateService.OwnNamePlaceholder, "{PraxisName}", "{Typ}", "{Ort}", "{PLZ}", "{Email}",
                "{ErsteAnfrageAm}", "{LetzteAnfrageAm}", "{LetzteAntwortAm}", "{WartezeitOderTermin}",
                "{Wartezeit}", "{Termin}", "{NaechsteAktion}", "{WiedervorlageAm}"
            };
            foreach (string placeholder in placeholderTexts)
            {
                Button link = new()
                {
                    Content = placeholder, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Foreground = Ui.LinkBrush, Padding = new Thickness(2), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand)
                };
                link.Click += (_, _) => InsertTemplatePlaceholderAtCursor(placeholder);
                placeholders.Children.Add(link);
            }

            Grid templates = Ui.Grid("Auto,Auto,Auto,Auto,*", "*,190");
            templates.RowSpacing = 6;
            templates.Add(Group("Mailart", types), 0, 0, columnSpan: 2);
            templates.Add(Label("Betreff"), 1, 0);
            templates.Add(_templateSubject, 2, 0);
            templates.Add(Label("Mailtext"), 3, 0);
            _templateBody.MinHeight = 260;
            templates.Add(_templateBody, 4, 0);
            Control placeholderGroup = Group("Platzhalter", new ScrollViewer { Content = placeholders });
            placeholderGroup.Margin = new Thickness(10, 0, 0, 0);
            templates.Add(placeholderGroup, 1, 1, rowSpan: 4);
            _tabTemplates.Content = new Border { Padding = new Thickness(16), Child = templates };

            // --- Debug ---
            StackPanel sources = new() { Spacing = 4, Margin = new Thickness(20, 0, 0, 0) };
            foreach (CheckBox box in new[] { _debug116117, _debugOsm, _debugWeb, _debugKv, _debugClinics })
                sources.Children.Add(box);
            StackPanel searchDebug = new() { Spacing = 6 };
            searchDebug.Children.Add(_showSearchDebug);
            searchDebug.Children.Add(Ui.Text("Suchquellen im Debugmodus", bold: true));
            searchDebug.Children.Add(sources);
            searchDebug.Children.Add(Ui.Text(
                "Wenn eine Suchquelle im Debugmodus aktiv ist, wird das Debugfenster automatisch eingeschaltet. " +
                "Wird das Debugfenster ausgeschaltet, werden auch die Quellen-Debugmodi deaktiviert.",
                foreground: Ui.GrayText, wrap: true));

            StackPanel online = new() { Spacing = 4 };
            foreach (CheckBox box in new[] { _editSearchTerms, _editSpecialty, _enableWeb, _enableClinics })
                online.Children.Add(box);

            Button reset = Ui.Button("Lokale Arbeitsdaten zurücksetzen", 260);
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            reset.Click += async (_, _) => await ConfirmLocalDataResetAsync();

            Button sourceCheck = Ui.Button("Suchquellen prüfen", 260);
            sourceCheck.HorizontalAlignment = HorizontalAlignment.Left;
            TextBlock sourceCheckStatus = Ui.Text("Prüft Nominatim, Overpass, 116117 und die Arztsuchen aller KVs von diesem Computer aus.", wrap: true);
            sourceCheck.Click += async (_, _) =>
            {
                sourceCheck.IsEnabled = false;
                try
                {
                    (string report, string logFile) = await SearchSourceCheck.RunAsync(message => sourceCheckStatus.Text = message);
                    sourceCheckStatus.Text = "Ergebnis gespeichert: " + logFile;
                    await Dialogs.ShowAsync(this, report, "Suchquellen prüfen");
                }
                catch (Exception error)
                {
                    sourceCheckStatus.Text = "Test abgebrochen: " + error.Message;
                }
                finally
                {
                    sourceCheck.IsEnabled = true;
                }
            };
            StackPanel sourceCheckPanel = new() { Spacing = 6 };
            sourceCheckPanel.Children.Add(sourceCheck);
            sourceCheckPanel.Children.Add(sourceCheckStatus);

            StackPanel debug = new() { Spacing = 4 };
            debug.Children.Add(Group("Online-Suche", online));
            debug.Children.Add(Group("Debug Online-Suche", searchDebug));
            debug.Children.Add(Group("Suchquellen-Test", sourceCheckPanel));
            debug.Children.Add(Group("Mail", _showMailDebug));
            debug.Children.Add(Group("Daten", reset));
            _tabDebug.Content = Scroll(debug);

            StackPanel appearance = new() { Spacing = 8 };
            appearance.Children.Add(Form(("Farbschema", _themeMode)));
            appearance.Children.Add(Form(("Beim Schließen (X)", _closeBehavior)));
            appearance.Children.Add(Ui.Text("Im Hintergrund bleibt ein Symbol im Infobereich der Taskleiste. Darüber öffnest du das Programm wieder oder beendest es.", wrap: true));
            appearance.Children.Add(Ui.Text("„System“ folgt automatisch der Einstellung deines Betriebssystems. " +
                "Die Änderung wird sofort angezeigt.", foreground: Ui.GrayText));
            _tabAppearance.Content = Scroll(appearance);

            _tabs.ItemsSource = new[] { _tabMail, _tabFlow, _tabTemplates, _tabAppearance, _tabDebug };
            _tabs.SelectedIndex = 0;

            // --- Buttons ---
            Button save = Ui.Button("Speichern", 120, 34);
            Button cancel = Ui.Button("Abbrechen", 120, 34);
            save.Click += async (_, _) => await SaveAsync();
            cancel.Click += (_, _) => Closed?.Invoke(this, false);
            StackPanel buttons = Ui.Row(10, save, cancel);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(16, 12);

            Grid root = Ui.Grid("*,Auto");
            root.Add(_tabs);
            root.Add(new Border { BorderBrush = Ui.BorderGray, BorderThickness = new Thickness(0, 1, 0, 0), Child = buttons }, 1);
            Content = root;
        }

        private void WireEvents()
        {
            _provider.SelectionChanged += (_, _) => { if (!_isLoading) ApplyProviderDefaults(); };
            _sendMode.SelectionChanged += (_, _) => UpdateRequiredMarkers();
            _themeMode.SelectionChanged += (_, _) =>
            {
                if (!_isLoading && _themeMode.SelectedItem is string mode) App.ApplyTheme(mode);
            };
            _showPassword.IsCheckedChanged += (_, _) => _password.PasswordChar = _showPassword.IsChecked == true ? '\0' : '●';
            _testButton.Click += async (_, _) => await TestMailSettingsAsync();
            _mailDelay.PropertyChanged += (_, e) => { if (e.Property == RangeBaseValueProperty) UpdateMailDelayLabel(); };

            _showSearchDebug.IsCheckedChanged += (_, _) =>
            {
                if (_isLoading || _showSearchDebug.IsChecked == true) return;
                foreach (CheckBox box in new[] { _debug116117, _debugOsm, _debugWeb, _debugKv, _debugClinics })
                    box.IsChecked = false;
            };
            foreach (CheckBox box in new[] { _debug116117, _debugOsm, _debugWeb, _debugKv, _debugClinics })
            {
                box.IsCheckedChanged += (sender, _) =>
                {
                    if (!_isLoading && sender is CheckBox { IsChecked: true }) _showSearchDebug.IsChecked = true;
                };
            }
            foreach (RadioButton radio in new[] { _rdoFirstContact, _rdoWaitingList, _rdoNoResponse, _rdoAppointment })
                radio.IsCheckedChanged += (_, _) => TemplateMailTypeChanged();
        }

        private static readonly AvaloniaProperty RangeBaseValueProperty = Avalonia.Controls.Primitives.RangeBase.ValueProperty;

        private void LoadSettingsIntoForm()
        {
            _isLoading = true;
            MailSettings mail = _settings.Mail;
            _settings.Templates ??= new MailTemplateSettings();
            EnsureMailTemplateDefaults(_settings.Templates);

            _sendMode.SelectedIndex = mail.UseLocalMailClient ? 1 : 0;
            _themeMode.SelectedItem = _settings.ThemeMode is "Hell" or "Dunkel" ? _settings.ThemeMode : "System";
            _closeBehavior.SelectedIndex = _settings.CloseBehavior switch { "Hintergrund" => 1, "Beenden" => 2, _ => 0 };
            UpdateRequiredMarkers();
            _provider.SelectedItem = ProviderNames.Contains(mail.Provider) ? mail.Provider : "GMX";
            _displayName.Text = mail.DisplayName;
            _email.Text = mail.EmailAddress;
            _calendarRecipient.Text = mail.CalendarExportRecipient;
            _sizeLimit.Value = DocumentDispatchMail.SizeLimitMb(mail);
            _userName.Text = mail.UserName;
            _password.Text = PasswordProtector.Unprotect(mail.EncryptedPassword);
            _imapHost.Text = mail.ImapHost;
            _imapPort.Value = Math.Clamp(mail.ImapPort, 1, 65535);
            _imapSsl.IsChecked = mail.ImapUseSsl;
            _smtpHost.Text = mail.SmtpHost;
            _smtpPort.Value = Math.Clamp(mail.SmtpPort, 1, 65535);
            _smtpTls.IsChecked = mail.SmtpUseStartTls;
            _mailDelay.Value = Math.Clamp(mail.DelayBetweenMailsSeconds, 1, 120);
            UpdateMailDelayLabel();

            WorkflowSettings workflow = _settings.Workflow;
            _noResponseDays.Value = Math.Clamp(workflow.NoResponseFollowUpDays, 1, 365);
            _waitingListDays.Value = Math.Clamp(workflow.WaitingListFollowUpDays, 1, 365);
            _callbackWaitDays.Value = Math.Clamp(workflow.CallbackWaitDays, 1, 365);
            _pauseFirstContactDays.Value = Math.Clamp(workflow.PauseUncheckedFirstContactMailDays, 1, 365);
            _pauseFollowUpDays.Value = Math.Clamp(workflow.PauseUncheckedMailFollowUpDays, 1, 365);
            _phoneRetryDays.Value = Math.Clamp(workflow.PhoneRetryDays, 1, 365);
            _checkOnStartup.IsChecked = workflow.CheckMailOnStartup;
            _checkInterval.Value = Math.Clamp(workflow.MailCheckIntervalMinutes, 0, 1440);
            _attachmentFolder.Text = workflow.DefaultAttachmentFolderPath;

            OnlineSearchSettings search = _settings.OnlineSearch;
            _bundesland.SelectedItem = Bundeslaender.Contains(search.Bundesland) ? search.Bundesland : "";
            _editSearchTerms.IsChecked = search.EditSearchTerms;
            _editSpecialty.IsChecked = search.EditSpecialty;
            _enableOsm.IsChecked = search.EnableOpenStreetMap;
            _enableWeb.IsChecked = search.EnableWebSearch;
            _enableKv.IsChecked = search.EnableKvRegister;
            _enableClinics.IsChecked = search.EnableClinicSources;
            _showSearchDebug.IsChecked = search.ShowDebugPanel;
            _showMailDebug.IsChecked = _settings.ShowMailDebugWindow;
            _debug116117.IsChecked = search.DebugElevenSixteenSearch;
            _debugOsm.IsChecked = search.DebugOpenStreetMapSearch;
            _debugWeb.IsChecked = search.DebugWebSearch;
            _debugKv.IsChecked = search.DebugKvRegisterSearch;
            _debugClinics.IsChecked = search.DebugClinicSourcesSearch;

            _currentTemplateKey = TemplateFirstContactKey;
            _rdoFirstContact.IsChecked = true;
            LoadMailTemplateIntoEditor(_currentTemplateKey);
            _isLoading = false;

            if (string.IsNullOrWhiteSpace(_imapHost.Text) && string.IsNullOrWhiteSpace(_smtpHost.Text))
                ApplyProviderDefaults();
        }

        private void SaveFormIntoSettings()
        {
            SaveCurrentMailTemplateEditor();
            MailSettings mail = _settings.Mail;
            mail.Provider = _provider.SelectedItem as string ?? "Benutzerdefiniert";
            mail.UseLocalMailClient = UsesLocalMailClient;
            _settings.ThemeMode = _themeMode.SelectedItem as string ?? "System";
            _settings.CloseBehavior = _closeBehavior.SelectedIndex switch { 1 => "Hintergrund", 2 => "Beenden", _ => "Fragen" };
            mail.DisplayName = Trim(_displayName);
            mail.EmailAddress = Trim(_email);
            mail.CalendarExportRecipient = Trim(_calendarRecipient);
            mail.MessageSizeLimitMb = (int)(_sizeLimit.Value ?? 1);
            mail.UserName = Trim(_userName);
            mail.EncryptedPassword = PasswordProtector.Protect(_password.Text ?? "");
            mail.ImapHost = Trim(_imapHost);
            mail.ImapPort = (int)(_imapPort.Value ?? 993);
            mail.ImapUseSsl = _imapSsl.IsChecked == true;
            mail.SmtpHost = Trim(_smtpHost);
            mail.SmtpPort = (int)(_smtpPort.Value ?? 587);
            mail.SmtpUseStartTls = _smtpTls.IsChecked == true;
            mail.DelayBetweenMailsSeconds = (int)_mailDelay.Value;

            WorkflowSettings workflow = _settings.Workflow;
            workflow.NoResponseFollowUpDays = (int)(_noResponseDays.Value ?? 1);
            workflow.WaitingListFollowUpDays = (int)(_waitingListDays.Value ?? 1);
            workflow.CallbackWaitDays = (int)(_callbackWaitDays.Value ?? 14);
            workflow.PauseUncheckedFirstContactMailDays = (int)(_pauseFirstContactDays.Value ?? 1);
            workflow.PauseUncheckedMailFollowUpDays = (int)(_pauseFollowUpDays.Value ?? 1);
            workflow.PhoneRetryDays = (int)(_phoneRetryDays.Value ?? 1);
            workflow.CheckMailOnStartup = _checkOnStartup.IsChecked == true;
            workflow.MailCheckIntervalMinutes = (int)(_checkInterval.Value ?? 0);
            workflow.DefaultAttachmentFolderPath = Trim(_attachmentFolder);

            OnlineSearchSettings search = _settings.OnlineSearch;
            search.Bundesland = _bundesland.SelectedItem as string ?? "";
            search.EditSearchTerms = _editSearchTerms.IsChecked == true;
            search.EditSpecialty = _editSpecialty.IsChecked == true;
            search.EnableOpenStreetMap = _enableOsm.IsChecked == true;
            search.EnableWebSearch = _enableWeb.IsChecked == true;
            search.EnableKvRegister = _enableKv.IsChecked == true;
            search.EnableClinicSources = _enableClinics.IsChecked == true;
            search.ShowDebugPanel = _showSearchDebug.IsChecked == true;
            _settings.ShowMailDebugWindow = _showMailDebug.IsChecked == true;
            search.DebugElevenSixteenSearch = _debug116117.IsChecked == true;
            search.DebugOpenStreetMapSearch = _debugOsm.IsChecked == true;
            search.DebugWebSearch = _debugWeb.IsChecked == true;
            search.DebugKvRegisterSearch = _debugKv.IsChecked == true;
            search.DebugClinicSourcesSearch = _debugClinics.IsChecked == true;
        }

        private static string Trim(TextBox box) => (box.Text ?? "").Trim();

        private void UpdateMailDelayLabel() => _mailDelayLabel.Text = $"{(int)_mailDelay.Value} Sekunden";

        /// <summary>Serverdaten bekannter Anbieter (IMAP mit SSL auf 993, SMTP mit STARTTLS auf 587).</summary>
        private static readonly Dictionary<string, (string Imap, string Smtp)> KnownProviders = new()
        {
            ["GMX"] = ("imap.gmx.net", "mail.gmx.net"),
            ["WEB.DE"] = ("imap.web.de", "smtp.web.de"),
            ["T-Online"] = ("secureimap.t-online.de", "securesmtp.t-online.de"),
            ["Gmail"] = ("imap.gmail.com", "smtp.gmail.com"),
            ["Posteo"] = ("posteo.de", "posteo.de"),
            ["Strato"] = ("imap.strato.de", "smtp.strato.de")
        };

        private static readonly string[] ProviderNames = KnownProviders.Keys.Append("Benutzerdefiniert").ToArray();

        private void ApplyProviderDefaults()
        {
            if (_provider.SelectedItem is not string name || !KnownProviders.TryGetValue(name, out var servers)) return;
            _imapHost.Text = servers.Imap;
            _imapPort.Value = 993;
            _imapSsl.IsChecked = true;
            _smtpHost.Text = servers.Smtp;
            _smtpPort.Value = 587;
            _smtpTls.IsChecked = true;
            if (string.IsNullOrWhiteSpace(_userName.Text)) _userName.Text = Trim(_email);
        }

        private string GetSelectedTemplateKey() =>
            _rdoWaitingList.IsChecked == true ? TemplateWaitingListFollowUpKey :
            _rdoNoResponse.IsChecked == true ? TemplateNoResponseFollowUpKey :
            _rdoAppointment.IsChecked == true ? TemplateAppointmentConfirmationKey :
            TemplateFirstContactKey;

        private void TemplateMailTypeChanged()
        {
            if (_isLoading) return;
            string selected = GetSelectedTemplateKey();
            if (selected == _currentTemplateKey) return;
            SaveCurrentMailTemplateEditor();
            _currentTemplateKey = selected;
            LoadMailTemplateIntoEditor(selected);
        }

        private void LoadMailTemplateIntoEditor(string key)
        {
            MailTemplateSettings t = _settings.Templates ??= new MailTemplateSettings();
            EnsureMailTemplateDefaults(t);
            (_templateSubject.Text, _templateBody.Text) = key switch
            {
                TemplateWaitingListFollowUpKey => (t.WaitingListFollowUpSubject, t.WaitingListFollowUpBody),
                TemplateNoResponseFollowUpKey => (t.NoResponseFollowUpSubject, t.NoResponseFollowUpBody),
                TemplateAppointmentConfirmationKey => (t.AppointmentConfirmationSubject, t.AppointmentConfirmationBody),
                _ => (t.FirstContactSubject, t.FirstContactBody)
            };
        }

        private void SaveCurrentMailTemplateEditor()
        {
            MailTemplateSettings t = _settings.Templates ??= new MailTemplateSettings();
            string subject = Trim(_templateSubject);
            string body = _templateBody.Text ?? "";
            switch (_currentTemplateKey)
            {
                case TemplateWaitingListFollowUpKey: t.WaitingListFollowUpSubject = subject; t.WaitingListFollowUpBody = body; break;
                case TemplateNoResponseFollowUpKey: t.NoResponseFollowUpSubject = subject; t.NoResponseFollowUpBody = body; break;
                case TemplateAppointmentConfirmationKey: t.AppointmentConfirmationSubject = subject; t.AppointmentConfirmationBody = body; break;
                default: t.FirstContactSubject = subject; t.FirstContactBody = body; break;
            }
        }

        private static void EnsureMailTemplateDefaults(MailTemplateSettings t)
        {
            MailTemplateSettings d = new();
            if (string.IsNullOrWhiteSpace(t.FirstContactSubject)) t.FirstContactSubject = d.FirstContactSubject;
            if (string.IsNullOrWhiteSpace(t.FirstContactBody)) t.FirstContactBody = d.FirstContactBody;
            if (string.IsNullOrWhiteSpace(t.WaitingListFollowUpSubject)) t.WaitingListFollowUpSubject = d.WaitingListFollowUpSubject;
            if (string.IsNullOrWhiteSpace(t.WaitingListFollowUpBody)) t.WaitingListFollowUpBody = d.WaitingListFollowUpBody;
            if (string.IsNullOrWhiteSpace(t.NoResponseFollowUpSubject)) t.NoResponseFollowUpSubject = d.NoResponseFollowUpSubject;
            if (string.IsNullOrWhiteSpace(t.NoResponseFollowUpBody)) t.NoResponseFollowUpBody = d.NoResponseFollowUpBody;
            if (string.IsNullOrWhiteSpace(t.AppointmentConfirmationSubject)) t.AppointmentConfirmationSubject = d.AppointmentConfirmationSubject;
            if (string.IsNullOrWhiteSpace(t.AppointmentConfirmationBody)) t.AppointmentConfirmationBody = d.AppointmentConfirmationBody;
        }

        private void InsertTemplatePlaceholderAtCursor(string placeholder)
        {
            string text = _templateBody.Text ?? "";
            int start = Math.Clamp(_templateBody.CaretIndex, 0, text.Length);
            _templateBody.Text = text.Insert(start, placeholder);
            _templateBody.CaretIndex = start + placeholder.Length;
            _templateBody.Focus();
        }

        private async Task BrowseAttachmentFolderAsync()
        {
            string current = Trim(_attachmentFolder);
            string? folder = await Dialogs.PickFolderAsync(this, "Standardordner für Anhänge auswählen",
                Directory.Exists(current) ? current : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            if (!string.IsNullOrWhiteSpace(folder)) _attachmentFolder.Text = folder;
        }

        /// <summary>Mail ist noch gar nicht eingerichtet (dann darf trotzdem gespeichert werden).</summary>
        private bool IsMailUnconfigured =>
            string.IsNullOrWhiteSpace(_email.Text) && string.IsNullOrWhiteSpace(_userName.Text) && string.IsNullOrWhiteSpace(_password.Text);

        private async Task<bool> ValidateMailSettingsAsync()
        {
            string email = Trim(_email);
            if (email.Length > 0 && !System.Net.Mail.MailAddress.TryCreate(email, out _))
            {
                _tabs.SelectedItem = _tabMail;
                await Dialogs.ShowAsync(this, "Bitte gib eine gültige E-Mail-Adresse ein.", "E-Mail-Adresse ungültig");
                _email.Focus();
                return false;
            }
            if (UsesLocalMailClient) return true;

            (TextBox Box, string Text, string Title)[] checks =
            {
                (_email, "Bitte gib eine E-Mail-Adresse ein.", "E-Mail-Adresse fehlt"),
                (_userName, "Bitte gib einen Benutzernamen ein.", "Benutzername fehlt"),
                (_password, "Bitte gib ein Passwort oder App-Passwort ein.", "Passwort fehlt"),
                (_imapHost, "Bitte gib einen IMAP-Server ein.", "IMAP-Server fehlt"),
                (_smtpHost, "Bitte gib einen SMTP-Server ein.", "SMTP-Server fehlt")
            };
            foreach (var check in checks)
            {
                if (!string.IsNullOrWhiteSpace(check.Box.Text)) continue;
                _tabs.SelectedItem = _tabMail;
                await Dialogs.ShowAsync(this, check.Text, check.Title);
                check.Box.Focus();
                return false;
            }
            return true;
        }

        private async Task SaveAsync()
        {
            bool mailUnconfigured = IsMailUnconfigured;
            if (!mailUnconfigured && !await ValidateMailSettingsAsync()) return;

            string calendarRecipient = Trim(_calendarRecipient);
            if (calendarRecipient.Length > 0 && !System.Net.Mail.MailAddress.TryCreate(calendarRecipient, out _))
            {
                _tabs.SelectedItem = _tabMail;
                await Dialogs.ShowAsync(this, "Bitte gib für den Kalenderexport eine gültige E-Mail-Adresse ein.",
                    "Kalenderexport", DialogIcon.Warning);
                _calendarRecipient.Focus();
                return;
            }

            SaveFormIntoSettings();
            new AppSettingsStore(AppPaths.SettingsFilePath).Save(_settings);
            await Dialogs.ShowAsync(this, mailUnconfigured && !UsesLocalMailClient
                ? "Die Einstellungen wurden gespeichert.\n\nHinweis: Das Mailpostfach ist noch nicht eingerichtet. Mailabruf und Versand " +
                  "funktionieren erst, wenn du unter „Mail“ die Pflichtfelder (*) ausfüllst oder das lokale Mailprogramm wählst."
                : "Die Einstellungen wurden gespeichert.", "Einstellungen gespeichert");
            Closed?.Invoke(this, true);
        }

        private async Task TestMailSettingsAsync()
        {
            if (UsesLocalMailClient)
            {
                await Dialogs.ShowAsync(this, "Beim Versand über das lokale Mailprogramm gibt es keine Verbindung zu testen. " +
                    "Die erste Mail wird nach deiner Bestätigung direkt in deinem Mailprogramm geöffnet.", "Verbindung testen");
                return;
            }
            if (!await ValidateMailSettingsAsync()) return;

            _testButton.IsEnabled = false;
            _testButton.Content = "Teste...";
            try
            {
                string password = _password.Text ?? "";
                MailSettings smtp = new()
                {
                    EmailAddress = Trim(_email), DisplayName = Trim(_displayName), UserName = Trim(_userName),
                    SmtpHost = Trim(_smtpHost), SmtpPort = (int)(_smtpPort.Value ?? 587), SmtpUseStartTls = _smtpTls.IsChecked == true
                };
                await new MailService().SendMessageAsync(smtp, password, smtp.DisplayName, smtp.EmailAddress,
                    "Therapie Planner - SMTP-Testmail", "Dies ist eine automatische Testmail von Therapie Planner.");

                MailSettings imap = new()
                {
                    UserName = Trim(_userName), ImapHost = Trim(_imapHost),
                    ImapPort = (int)(_imapPort.Value ?? 993), ImapUseSsl = _imapSsl.IsChecked == true
                };
                int count;
                using (var client = await new MailService().OpenInboxAsync(imap, password, FolderAccess.ReadOnly))
                {
                    count = client.Inbox.Count;
                    await client.DisconnectAsync(true);
                }

                await Dialogs.ShowAsync(this,
                    "Verbindungstest erfolgreich.\n\nSMTP: Testmail wurde gesendet.\nIMAP: Posteingang konnte geöffnet werden.\n" +
                    $"Nachrichten im Posteingang: {count}", "Mailverbindung erfolgreich");
            }
            catch (Exception ex)
            {
                await Dialogs.ShowAsync(this,
                    "Der Verbindungstest ist fehlgeschlagen.\n\n" + ex.Message +
                    "\n\nHinweise:\n- Prüfe E-Mail-Adresse und Passwort/App-Passwort.\n" +
                    "- Prüfe, ob IMAP/POP3 im Postfach aktiviert ist.\n- Prüfe Server, Ports und SSL/TLS-Einstellungen.",
                    "Verbindungstest fehlgeschlagen", DialogIcon.Error);
            }
            finally
            {
                _testButton.IsEnabled = true;
                _testButton.Content = "Verbindung testen";
            }
        }

        private async Task ConfirmLocalDataResetAsync()
        {
            if (ResetLocalDataAsync is not { } reset) return;
            if (!await Dialogs.ConfirmAsync(this,
                    "Alle lokalen Aufgaben, Praxis- und Rohdaten, Mailverläufe, Entwürfe im Postausgang, " +
                    "empfangenen Dateien und Praxisordner werden dauerhaft gelöscht.\n\n" +
                    "Deine gespeicherten Einstellungen und Mailvorlagen bleiben erhalten. Die Mails im Serverpostfach bleiben vorhanden.\n\n" +
                    "Lokale Arbeitsdaten jetzt zurücksetzen?",
                    "Lokale Arbeitsdaten zurücksetzen", DialogIcon.Warning, defaultNo: true)) return;
            try
            {
                await reset();
                await Dialogs.ShowAsync(this, "Die lokalen Arbeitsdaten wurden zurückgesetzt.", "Datenreset");
            }
            catch (Exception error)
            {
                await Dialogs.ShowAsync(this, "Der Datenreset konnte nicht vollständig abgeschlossen werden.\n\n" + error.Message,
                    "Datenreset", DialogIcon.Error);
            }
        }
    }
}
