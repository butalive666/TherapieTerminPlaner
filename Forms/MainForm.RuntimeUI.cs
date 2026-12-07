namespace TherapieTerminPlaner
{
    public partial class MainForm
    {
        private readonly Font _toolbarIconFont = new("Segoe MDL2 Assets", 13, FontStyle.Regular);
        private Button btnRawData = null!;
        private Button btnSettings = null!;
        private Button btnOnlineSearch = null!;
        private Button btnMailDebug = null!;
        private TabControl tabWorkspace = null!;
        private SplitContainer mainSplitContainer = null!;
        private MonthCalendarDashboardControl calendarDashboard = null!;
        private DashboardOverviewControl dashboardOverview = null!;
        private TaskDashboardControl taskDashboard = null!;
        private TabPage _mailInboxPage = null!;
        private TabPage _mailOutboxPage = null!;
        private MailInboxControl _mailInbox = null!;
        private SentMailControl _sentMailView = null!;
        private TabControl _outboxTabs = null!;
        private TabPage _sentMailPage = null!;

        private Button btnCheckMail = null!;
        private Button btnPrepareMail = null!;
        private Button btnDeletePractice = null!;
        private Button btnAddPractice = null!;
        private Button btnImportCsv = null!;
        private Button btnExportCsv = null!;
        private Button btnSaveDetails = null!;
        private Button btnSendDueMails = null!;
        private Button btnRefreshMailActions = null!;
        private Button btnDgvPracticesListClear = null!;
        private DataGridView dgvPractices = null!;
        private DataGridView dgvMailActions = null!;
        private GroupBox q = null!;
        private TextBox txtEmail = null!;
        private TextBox txtName = null!;
        private TextBox txtNotes = null!;
        private TextBox txtWebsite = null!;
        private TextBox txtPhone = null!;
        private Label label5 = null!;
        private Label label4 = null!;
        private Label label3 = null!;
        private Label label2 = null!;
        private Label label1 = null!;
        private Label label6 = null!;
        private ComboBox cmbStatus = null!;
        private Panel panelDetails = null!;
        private OpenFileDialog openCsvDialog = null!;
        private ComboBox cmbHatAntwort = null!;
        private TextBox txtNaechsteAktion = null!;
        private TextBox txtWartezeitOderTermin = null!;
        private TextBox txtLetzteAntwortAm = null!;
        private TextBox txtLetzteAnfrageAm = null!;
        private TextBox txtErsteAnfrageAm = null!;
        private Label label12 = null!;
        private Label label11 = null!;
        private Label label10 = null!;
        private Label label9 = null!;
        private Label label8 = null!;
        private Label label7 = null!;
        private Label label13 = null!;
        private TextBox txtWiedervorlageAm = null!;
        private Label label18 = null!;
        private Label label17 = null!;
        private Label label16 = null!;
        private Label label15 = null!;
        private Label label14 = null!;
        private TextBox txtQuelle = null!;
        private TextBox txtOrt = null!;
        private TextBox txtPLZ = null!;
        private TextBox txtStrasse = null!;
        private TextBox txtTyp = null!;
        private Panel panel1 = null!;
        private TextBox txtSearchFilter = null!;
        private Label label20 = null!;
        private Label label19 = null!;
        private Button btnClearFilter = null!;
        private ComboBox cmbStatusFilter = null!;
        private GroupBox groupBox1 = null!;
        private ProgressBar prgMailSend = null!;
        private Label lblMailSendStatus = null!;

        private void InitializeComponent()
        {
            SuspendLayout();

            Text = "TherapieTerminPlaner";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1280, 760);
            Size = new Size(1600, 960);

            openCsvDialog = new OpenFileDialog();

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(10)
            };

            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            FlowLayoutPanel toolbar = new()
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(0, 6, 0, 0),
                Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold)
            };

            btnRawData = CreateToolbarTile("Rohdaten", 124, "\uE8B7");
            btnOnlineSearch = CreateToolbarTile("Online-Suche", 150, "\uE721");
            btnSettings = CreateToolbarTile("Einstellungen", 153, "\uE713");
            Button inboxButton = CreateToolbarTile("Posteingang", 140, "\uE896");
            Button outboxButton = CreateToolbarTile("Postausgang", 144, "\uE724");
            Button updatesButton = CreateToolbarTile("Nach Updates suchen", 195, "\uE72C");
            updatesButton.Click += async (_, _) => await UpdateCheck.RunAsync(this, LoadAppSettings().UsePrivateUpdateChannel,
                RestartForUpdate, status =>
                {
                    updatesButton.Enabled = status == null;
                    updatesButton.Text = status ?? "Nach Updates suchen";
                });
            Button helpButton = CreateToolbarTile("Hilfe", 99, "\uE897");
            helpButton.AccessibleDescription = "Hilfe zum aktuellen Bereich öffnen (F1)";
            helpButton.Click += (_, _) => HelpNavigation.Open(this, CurrentHelpTopic);
            Button feedbackButton = CreateToolbarTile("Feedback & Kontakt", 183, "\uE715");
            feedbackButton.Click += (_, _) =>
            {
                using FeedbackContactForm dialog = new();
                dialog.ShowDialog(this);
            };
            Button versionsButton = CreateToolbarTile("Version & Historie", 175, "\uE946");
            versionsButton.Click += (_, _) =>
            {
                using VersionHistoryForm dialog = new(LoadAppSettings().UsePrivateUpdateChannel);
                dialog.ShowDialog(this);
            };
            btnMailDebug = CreateToolbarTile("Mail-Debug", 140, "\uEBE8");
            btnMailDebug.Visible = false;
            btnMailDebug.Click += (_, _) => ShowMailDebugWindow();
            inboxButton.Click += (_, _) => ShowMailTab(_mailInboxPage);
            outboxButton.Click += (_, _) => ShowMailTab(_mailOutboxPage);

            toolbar.Controls.AddRange(new Control[]
            {
                btnOnlineSearch,
                btnSettings,
                inboxButton,
                outboxButton,
                btnRawData,
                helpButton,
                feedbackButton,
                updatesButton,
                versionsButton,
                btnMailDebug
            });

            mainSplitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterWidth = 8
            };

            tabWorkspace = new TabControl
            {
                Dock = DockStyle.Fill,
                DrawMode = TabDrawMode.OwnerDrawFixed,
                SizeMode = TabSizeMode.Fixed,
                ItemSize = new Size(148, 38)
            };

            calendarDashboard = new MonthCalendarDashboardControl();

            mainSplitContainer.Panel1.Controls.Add(tabWorkspace);
            mainSplitContainer.Panel2.Controls.Add(calendarDashboard);

            root.Controls.Add(toolbar, 0, 0);
            root.Controls.Add(mainSplitContainer, 0, 1);
            Controls.Add(root);

            CreateLegacyCompatibilityControls();
            CreateDashboardTab();
            CreateTasksTab();
            CreateMailInboxTab();
            CreateMailOutboxTab();
            tabWorkspace.SelectedIndexChanged += async (_, _) =>
            {
                if (tabWorkspace.SelectedTab == _mailInboxPage)
                {
                    await _mailInbox.EnsureLoadedAsync();
                }
            };
            Disposed += (_, _) =>
            {
                _toolbarIconFont.Dispose();
                if (!_mailInboxPage.IsDisposed) _mailInboxPage.Dispose();
                if (!_mailOutboxPage.IsDisposed) _mailOutboxPage.Dispose();
            };

            Load += (_, _) => FitMainWindowToWorkArea();
            Shown += (_, _) => SetInitialMainSplitterDistance();

            ResumeLayout(false);
        }

        private Button CreateToolbarTile(string text, int width, string icon)
        {
            Button tile = new()
            {
                Text = text,
                Width = width,
                Height = 46,
                Margin = new Padding(0, 0, 8, 6),
                Padding = new Padding(40, 0, 5, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                UseVisualStyleBackColor = false,
                UseMnemonic = false,
                Cursor = Cursors.Hand
            };
            tile.FlatAppearance.BorderColor = Color.FromArgb(205, 205, 205);
            tile.FlatAppearance.MouseOverBackColor = Color.FromArgb(239, 245, 253);
            tile.FlatAppearance.MouseDownBackColor = Color.FromArgb(220, 233, 250);
            tile.Paint += (_, e) =>
            {
                using SolidBrush accent = new(tile.Enabled ? Color.FromArgb(79, 119, 196) : SystemColors.GrayText);
                e.Graphics.FillRectangle(accent, 1, 1, 7, tile.ClientSize.Height - 2);
                TextRenderer.DrawText(e.Graphics, icon, _toolbarIconFont, new Rectangle(12, 0, 22, tile.Height),
                    tile.Enabled ? Color.FromArgb(54, 91, 150) : SystemColors.GrayText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
            return tile;
        }

        private void CreateDashboardTab()
        {
            TabPage dashboardPage = new("Dashboard")
            {
                Name = "Dashboard",
                Padding = new Padding(12)
            };

            dashboardOverview = new DashboardOverviewControl();
            dashboardOverview.TaskWorkChanged += (_, _) =>
            {
                LoadPracticesOnStartup();
                RefreshTaskViews();
                RefreshMailActions();
            };
            dashboardPage.Controls.Add(dashboardOverview);
            tabWorkspace.TabPages.Add(dashboardPage);
        }

        private void CreateTasksTab()
        {
            TabPage tasksPage = new("Aufgaben")
            {
                Name = "Aufgaben",
                Padding = new Padding(0)
            };

            taskDashboard = new TaskDashboardControl();
            taskDashboard.TasksChanged += (_, _) => RefreshTaskViews();
            taskDashboard.TaskOpened += OpenPracticeForTask;
            tasksPage.Controls.Add(taskDashboard);
            tabWorkspace.TabPages.Add(tasksPage);
        }

        private void CreateMailInboxTab()
        {
            _mailInboxPage = new TabPage("Posteingang") { Name = "Posteingang" };
            _mailInbox = new MailInboxControl(ImportPracticeRepliesAsync, PrepareInboxReply);
            _mailInboxPage.Controls.Add(_mailInbox);
        }

        private void ShowMailTab(TabPage page)
        {
            if (!tabWorkspace.TabPages.Contains(page))
            {
                tabWorkspace.TabPages.Add(page);
            }

            tabWorkspace.SelectedTab = page;
            if (page == _mailOutboxPage) RefreshMailActions();
        }

        private void CreateMailOutboxTab()
        {
            _mailOutboxPage = new TabPage("Postausgang") { Name = "Postausgang" };
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

            FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, WrapContents = false };
            btnRefreshMailActions.Text = "Aktualisieren";
            btnRefreshMailActions.Size = new Size(115, 30);
            btnRefreshMailActions.Click += btnRefreshMailActions_Click;
            btnSendDueMails.Text = "Markierte Mails senden";
            btnSendDueMails.Size = new Size(170, 30);
            btnSendDueMails.Click += btnSendDueMails_Click;
            buttons.Controls.AddRange(new Control[] { btnRefreshMailActions, btnSendDueMails });

            InitializeMailActionsGrid();
            dgvMailActions.Dock = DockStyle.Fill;
            dgvMailActions.RowHeadersVisible = false;
            dgvMailActions.CurrentCellDirtyStateChanged += dgvMailActions_CurrentCellDirtyStateChanged;
            prgMailSend.Dock = DockStyle.Fill;
            lblMailSendStatus.Dock = DockStyle.Fill;
            lblMailSendStatus.TextAlign = ContentAlignment.MiddleLeft;

            layout.Controls.Add(buttons, 0, 0);
            layout.Controls.Add(dgvMailActions, 0, 1);
            layout.Controls.Add(prgMailSend, 0, 2);
            layout.Controls.Add(lblMailSendStatus, 0, 3);
            TabPage queue = new("Warteschlange");
            queue.Controls.Add(layout);
            _sentMailPage = new TabPage("Gesendet");
            _sentMailView = new SentMailControl();
            _sentMailPage.Controls.Add(_sentMailView);
            _outboxTabs = new TabControl { Dock = DockStyle.Fill };
            _outboxTabs.TabPages.AddRange([queue, _sentMailPage]);
            _outboxTabs.SelectedIndexChanged += (_, _) => RefreshSentMailView();
            _mailOutboxPage.Controls.Add(_outboxTabs);
        }

        private void RefreshSentMailView()
        {
            if (tabWorkspace.SelectedTab == _mailOutboxPage && _outboxTabs.SelectedTab == _sentMailPage)
                _sentMailView.ShowMessages(_mailHistoryStore.LoadSentMails());
        }

        private void FitMainWindowToWorkArea()
        {
            Size available = Screen.FromControl(this).WorkingArea.Size;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, available.Width), Math.Min(MinimumSize.Height, available.Height));
            Size = new Size(Math.Min(Width, available.Width), Math.Min(Height, available.Height));
        }

        private void SetInitialMainSplitterDistance()
        {
            if (mainSplitContainer.Height <= 0)
            {
                return;
            }

            int target = Math.Max(360, mainSplitContainer.Height - 260);
            int min = 220;
            int max = Math.Max(min, mainSplitContainer.Height - 160);

            try
            {
                mainSplitContainer.SplitterDistance = Math.Clamp(target, min, max);
                int missingHeight = dashboardOverview.MissingSummaryHeight;
                if (missingHeight > 0)
                {
                    mainSplitContainer.SplitterDistance = Math.Min(mainSplitContainer.SplitterDistance + missingHeight, max);
                }
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void CreateLegacyCompatibilityControls()
        {
            btnCheckMail = new Button();
            btnPrepareMail = new Button();
            btnDeletePractice = new Button();
            btnAddPractice = new Button();
            btnImportCsv = new Button();
            btnExportCsv = new Button();
            btnSaveDetails = new Button();
            btnSendDueMails = new Button();
            btnRefreshMailActions = new Button();
            btnDgvPracticesListClear = new Button();
            dgvPractices = new DataGridView();
            dgvMailActions = new DataGridView();
            q = new GroupBox();
            txtEmail = new TextBox();
            txtName = new TextBox();
            txtNotes = new TextBox();
            txtWebsite = new TextBox();
            txtPhone = new TextBox();
            label5 = new Label();
            label4 = new Label();
            label3 = new Label();
            label2 = new Label();
            label1 = new Label();
            label6 = new Label();
            cmbStatus = new ComboBox();
            panelDetails = new Panel();
            cmbHatAntwort = new ComboBox();
            txtNaechsteAktion = new TextBox();
            txtWartezeitOderTermin = new TextBox();
            txtLetzteAntwortAm = new TextBox();
            txtLetzteAnfrageAm = new TextBox();
            txtErsteAnfrageAm = new TextBox();
            label12 = new Label();
            label11 = new Label();
            label10 = new Label();
            label9 = new Label();
            label8 = new Label();
            label7 = new Label();
            label13 = new Label();
            txtWiedervorlageAm = new TextBox();
            label18 = new Label();
            label17 = new Label();
            label16 = new Label();
            label15 = new Label();
            label14 = new Label();
            txtQuelle = new TextBox();
            txtOrt = new TextBox();
            txtPLZ = new TextBox();
            txtStrasse = new TextBox();
            txtTyp = new TextBox();
            panel1 = new Panel();
            txtSearchFilter = new TextBox();
            label20 = new Label();
            label19 = new Label();
            btnClearFilter = new Button();
            cmbStatusFilter = new ComboBox();
            groupBox1 = new GroupBox();
            prgMailSend = new ProgressBar();
            lblMailSendStatus = new Label();
        }
    }
}
