using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MimeKit;

namespace TherapieTerminPlaner
{
    /// <summary>Avalonia-Port von MainForm: Werkzeugleiste, Arbeitsbereich-Tabs, Kalender, Mail-Automatik.</summary>
    internal sealed class MainWindow : Window
    {
        private readonly MailWorkflowService _workflow = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly PracticeTaskStore _taskStore = new();

        private readonly TabControl _workspace = new();
        private readonly ObservableCollection<TabItem> _tabs = new();
        private readonly MonthCalendarView _calendar = new();
        private readonly DashboardOverviewView _dashboard = new();
        private readonly TaskDashboardView _taskDashboard = new();
        private readonly Button _mailDebugButton;

        private readonly TabItem _dashboardPage;
        private readonly TabItem _tasksPage;
        private readonly TabItem _inboxPage;
        private readonly TabItem _outboxPage;
        private readonly MailInboxView _inbox;
        private readonly SentMailView _sentView = new();
        private readonly TabControl _outboxTabs = new();
        private readonly TabItem _sentPage;

        private readonly ObservableCollection<MailActionItem> _mailActions = new();
        private readonly DataGrid _mailActionsGrid = Ui.DataGrid(readOnly: false);
        private readonly Button _sendDueMails = new() { Content = "Markierte Mails senden", Width = 190, Height = 30 };
        private readonly Button _refreshMailActions = new() { Content = "Aktualisieren", Width = 115, Height = 30 };
        private readonly ProgressBar _sendProgress = new() { Minimum = 0, Maximum = 1, Height = 18 };
        private readonly TextBlock _sendStatus = Ui.Text("", wrap: false, ellipsis: true);

        private readonly DispatcherTimer _mailPollTimer = new();
        private readonly DispatcherTimer _outboxTimer = new() { Interval = TimeSpan.FromSeconds(60) };
        private readonly DispatcherTimer _callbackTimer = new() { Interval = TimeSpan.FromMinutes(1) };
        private readonly CancellationTokenSource _lifetime = new();
        private bool _automaticMailCheckRunning;
        private bool _closed;
        private MailDebugWindow? _mailDebugWindow;

        public MainWindow()
        {
            Title = AppInfo.Name;
            Width = 1600;
            Height = 960;
            MinWidth = 1100;
            MinHeight = 700;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            // --- Werkzeugleiste: drei Menüs statt vieler Einzelknöpfe ---
            _mailDebugButton = ToolButton("Mail-Debug");
            _mailDebugButton.IsVisible = false;
            _mailDebugButton.Click += (_, _) => ShowMailDebugWindow();

            Button planning = MenuButton("Therapie Planung",
                ("Online-Suche", async () => await OpenOnlineSearchAsync()),
                ("Rohdaten", () => { OpenRawDataTab(); return Task.CompletedTask; }),
                ("Posteingang", () => { ShowMailTab(_inboxPage!); return Task.CompletedTask; }),
                ("Postausgang", () => { ShowMailTab(_outboxPage!); return Task.CompletedTask; }));
            Button settingsMenu = MenuButton("Einstellungen",
                ("Einstellungen", () => { OpenSettingsTab(); return Task.CompletedTask; }),
                ("Nach Updates suchen", async () => await new UpdateWindow(CanRestartForUpdate).ShowDialog(this)),
                ("Version & Historie", async () => await new VersionHistoryWindow().ShowDialog(this)));
            Button helpMenu = MenuButton("Hilfe",
                ("Hilfe zum aktuellen Bereich (F1)", () => { HelpNavigation.Open(this, CurrentHelpTopic); return Task.CompletedTask; }),
                ("Feedback & Kontakt", async () => await new FeedbackContactWindow().ShowDialog(this)),
                ("Disclaimer", async () => await new DisclaimerWindow().ShowDialog(this)),
                ("Über", async () => await new AboutWindow().ShowDialog(this)));

            WrapPanel toolbar = new() { Orientation = Orientation.Horizontal };
            toolbar.Children.AddRange([planning, settingsMenu, helpMenu, _mailDebugButton]);

            Button themeToggle = ToolButton(Ui.IsDark ? "☀" : "☾");
            themeToggle.MinWidth = 40;
            themeToggle.FontSize = 16;
            ToolTip.SetTip(themeToggle, "Zwischen hellem und dunklem Design wechseln");
            themeToggle.Click += (_, _) =>
            {
                string mode = Ui.IsDark ? "Hell" : "Dunkel";
                App.ApplyTheme(mode);
                try
                {
                    AppSettingsStore store = new(AppPaths.SettingsFilePath);
                    AppSettings current = store.Load();
                    current.ThemeMode = mode;
                    store.Save(current);
                }
                catch (Exception error)
                {
                    MailDiagnostics.Failure(MailDebugArea.Versand, "Design-Einstellung konnte nicht gespeichert werden", error);
                }
            };
            App.ThemeChanged += () =>
            {
                themeToggle.Content = Ui.IsDark ? "☀" : "☾";
                RefreshTaskViews();
            };

            // --- Feste Tabs ---
            _dashboardPage = CreateTab("Dashboard", "Dashboard", new Border { Padding = new Thickness(12), Child = _dashboard }, closable: false);
            _tasksPage = CreateTab("Aufgaben", "Aufgaben", _taskDashboard, closable: false);
            _dashboard.TaskWorkChanged += (_, _) =>
            {
                _workflow.ReloadPractices();
                RefreshTaskViews();
                RefreshMailActions();
            };
            _taskDashboard.TasksChanged += (_, _) => RefreshTaskViews();
            _taskDashboard.TaskOpened += _dashboard.OpenTaskAsync;

            _inbox = new MailInboxView(ImportPracticeRepliesAsync, PrepareInboxReplyAsync);
            _inboxPage = CreateTab("Posteingang", "Posteingang", _inbox, closable: true);
            _sentPage = new TabItem { Header = "Gesendet", Content = _sentView };
            _outboxPage = CreateTab("Postausgang", "Postausgang", CreateOutboxContent(), closable: true);

            _tabs.Add(_dashboardPage);
            _tabs.Add(_tasksPage);
            _workspace.ItemsSource = _tabs;
            _workspace.SelectedIndex = 0;
            _workspace.SelectionChanged += async (_, e) =>
            {
                if (e.Source != _workspace) return;
                if (_workspace.SelectedItem == _inboxPage) await _inbox.EnsureLoadedAsync();
            };

            // --- Arbeitsbereich oben, Kalender unten (Splitter) ---
            Grid split = Ui.Grid("*,8,260", "*");
            split.RowDefinitions[0].MinHeight = 220;
            split.RowDefinitions[2].MinHeight = 160;
            split.Add(_workspace);
            split.Add(new GridSplitter { ResizeDirection = GridResizeDirection.Rows, Background = Brushes.Transparent }, 1);
            _calendar.TaskRequested += async task => await _dashboard.OpenTaskAsync(task);
            split.Add(_calendar, 2);

            Border toolbarBar = new()
            {
                Background = Ui.HeaderBarBrush, BorderBrush = Ui.BorderGray, BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(8, 3), Child = toolbar
            };
            Grid root = Ui.Grid("Auto,Auto,*");
            root.Add(toolbarBar, 1);
            root.Add(new Border { Padding = new Thickness(10), Child = split }, 2);
            Content = root;
            if (WindowChrome.UseCustomChrome)
            {
                WindowChrome.Apply(this, headerRight: themeToggle);
            }
            else
            {
                // Linux verwendet die Systemtitelleiste.
                Grid header = Ui.Grid("Auto", "Auto,*,Auto");
                Image logo = new() { Source = WindowChrome.Logo, Width = 24, Height = 24, Margin = new Thickness(4, 0, 10, 0) };
                header.Add(logo);
                header.Add(Ui.Text(AppInfo.Name, bold: true), 0, 1);
                header.Add(themeToggle, 0, 2);
                root.Add(new Border { Background = Ui.HeaderBarBrush, Padding = new Thickness(8, 4), Child = header });
            }

            // --- Daten und Automatik ---
            ApplyMailDebugSettings(LoadAppSettings().ShowMailDebugWindow, openWindow: false);
            _workflow.ReloadPractices();
            _workflow.EnsureInitialTasksForAllPractices();
            RefreshTaskViews();
            RefreshMailActions();

            _mailPollTimer.Tick += async (_, _) => await CheckMailAutomaticallyAsync();
            _outboxTimer.Tick += async (_, _) => await SendQueuedMailsAutomaticallyAsync();
            _callbackTimer.Tick += (_, _) =>
            {
                if (IsEnabled && !_workflow.IsResetting) _dashboard.RefreshExpiredCallbacks();
            };
            Opened += async (_, _) =>
            {
                FitToWorkArea();
                await ShowFirstStartGuideAsync();
                ShowMailDebugWindow();
                ConfigureMailPolling();
                _outboxTimer.Start();
                _callbackTimer.Start();
                _ = SendQueuedMailsAutomaticallyAsync();
                if (LoadAppSettings().Workflow?.CheckMailOnStartup == true) await CheckMailAutomaticallyAsync();
            };
            Closing += async (_, e) =>
            {
                if (_workflow.IsSendingOutbox || _workflow.IsResetting)
                {
                    e.Cancel = true;
                    return;
                }
                if (App.IsExiting || e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown) return;
                e.Cancel = true;
                await AskCloseBehaviorAsync();
            };
            Closed += (_, _) =>
            {
                _closed = true;
                _callbackTimer.Stop();
                _mailPollTimer.Stop();
                _outboxTimer.Stop();
                _lifetime.Cancel();
                _inbox.Shutdown();
                MailDiagnostics.SetEnabled(false);
            };
        }

        internal HelpTopic CurrentHelpTopic => (_workspace.SelectedItem as TabItem)?.Name switch
        {
            "Rohdaten" => HelpTopic.Practices,
            "Posteingang" => HelpTopic.Inbox,
            "Postausgang" => HelpTopic.Outbox,
            "Einstellungen" => ((_workspace.SelectedItem as TabItem)?.Content as SettingsView)?.CurrentHelpTopic ?? HelpTopic.MailSettings,
            _ => HelpTopic.Overview
        };

        private static Button ToolButton(string text)
        {
            Button button = new() { Content = text };
            button.Classes.Add("toolbar");
            return button;
        }

        /// <summary>Knopf in der Werkzeugleiste, der beim Klick ein Menü mit Unterpunkten öffnet.</summary>
        private static Button MenuButton(string text, params (string Label, Func<Task> Action)[] items)
        {
            Button button = ToolButton(text + "  ▾");
            MenuFlyout flyout = new() { Placement = PlacementMode.BottomEdgeAlignedLeft };
            foreach ((string label, Func<Task> action) in items)
            {
                MenuItem item = new() { Header = label };
                item.Click += async (_, _) => await action();
                flyout.Items.Add(item);
            }
            button.Flyout = flyout;
            return button;
        }

        private void FitToWorkArea()
        {
            Avalonia.Platform.Screen? screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (screen == null) return;
            double w = screen.WorkingArea.Width / screen.Scaling, h = screen.WorkingArea.Height / screen.Scaling;
            MinWidth = Math.Min(MinWidth, w);
            MinHeight = Math.Min(MinHeight, h);
            Width = Math.Min(Width, w);
            Height = Math.Min(Height, h);
        }

        // ------------------------------------------------------------ Tabs

        private TabItem CreateTab(string key, string title, Control content, bool closable)
        {
            TabItem page = new() { Name = key, Content = content };
            if (!closable)
            {
                page.Header = title;
                return page;
            }

            Button close = new()
            {
                Content = "×", Padding = new Thickness(4, 0), Margin = new Thickness(8, 0, 0, 0),
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = Ui.GrayText, VerticalAlignment = VerticalAlignment.Center, FontSize = 14
            };
            ToolTip.SetTip(close, "Tab schließen");
            close.Click += (_, _) => CloseTab(page);
            StackPanel header = new() { Orientation = Orientation.Horizontal };
            header.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
            header.Children.Add(close);
            page.Header = header;
            return page;
        }

        private void CloseTab(TabItem page)
        {
            bool wasSelected = _workspace.SelectedItem == page;
            _tabs.Remove(page);
            if (wasSelected) _workspace.SelectedIndex = Math.Max(0, _tabs.Count - 1);
        }

        private TabItem OpenOrSelectTab(string key, string title, Func<Control> createContent)
        {
            TabItem? existing = _tabs.FirstOrDefault(tab => string.Equals(tab.Name, key, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                _workspace.SelectedItem = existing;
                return existing;
            }

            TabItem page = CreateTab(key, title, createContent(), closable: true);
            _tabs.Add(page);
            _workspace.SelectedItem = page;
            return page;
        }

        private void ShowMailTab(TabItem page)
        {
            if (!_tabs.Contains(page)) _tabs.Add(page);
            _workspace.SelectedItem = page;
            if (page == _outboxPage) RefreshMailActions();
        }

        private RawDataView OpenRawDataTab()
        {
            TabItem page = OpenOrSelectTab("Rohdaten", "Rohdaten", () =>
            {
                RawDataView view = new();
                view.DataChanged += (_, _) =>
                {
                    _workflow.ReloadPractices();
                    _workflow.EnsureInitialTasksForAllPractices();
                    RefreshTaskViews();
                };
                view.MailQueued += RefreshMailActions;
                return view;
            });
            RawDataView rawData = (RawDataView)page.Content!;
            rawData.LoadData();
            return rawData;
        }

        private void OpenSettingsTab()
        {
            TabItem? page = null;
            page = OpenOrSelectTab("Einstellungen", "Einstellungen", () =>
            {
                SettingsView view = new() { ResetLocalDataAsync = ResetLocalDataAsync };
                view.Closed += (_, saved) =>
                {
                    if (saved)
                    {
                        ApplyMailDebugSettings(LoadAppSettings().ShowMailDebugWindow, openWindow: true);
                        _inbox.ResetMailbox();
                        ConfigureMailPolling();
                        _workflow.OutboxRetryAfter = DateTime.MinValue;
                        _ = SendQueuedMailsAutomaticallyAsync();
                    }
                    if (page != null) CloseTab(page);
                };
                return view;
            });
        }

        // ------------------------------------------------------------ Online-Suche

        private async Task OpenOnlineSearchAsync()
        {
            AppSettings settings = new AppSettingsStore().Load();
            OnlineSearchWindow window = new(settings);
            if (await window.ShowDialog<DialogResult>(this) != DialogResult.Ok) return;

            List<PracticeEntry> imported = window.SelectedCandidates.Select(PracticeRules.ConvertSearchCandidateToPractice).ToList();
            ImportBatchResult result = _practiceDataStore.AddOrMergePractices(imported);
            _workflow.ReloadPractices();
            int createdTasks = _workflow.EnsureInitialTasksForAllPractices();
            foreach (RawDataView rawData in _tabs.Select(tab => tab.Content).OfType<RawDataView>()) rawData.LoadData();
            RefreshTaskViews();

            await Dialogs.ShowAsync(this,
                $"Online-Suche übernommen.\n\nNeu: {result.Added}\nZusammengeführt: {result.Merged}\nÜbersprungen: {result.Skipped}\nNeue Aufgaben: {createdTasks}",
                "Online-Suche");
            OpenRawDataTab();
        }

        // ------------------------------------------------------------ Aufgaben und Kalender

        private void RefreshTaskViews()
        {
            _dashboard.LoadData();
            _taskDashboard.LoadTasks();
            _calendar.SetTasks(_taskStore.LoadOpenTasks());
        }

        // ------------------------------------------------------------ Hilfe

        private async Task ShowFirstStartGuideAsync()
        {
            AppSettingsStore store = new();
            if (store.Load().FirstStartHelpAcknowledged) return;
            FirstStartHelpWindow guide = new(() =>
            {
                AppSettings settings = store.Load();
                settings.FirstStartHelpAcknowledged = true;
                store.Save(settings);
            });
            await guide.ShowDialog<DialogResult>(this);
        }

        // ------------------------------------------------------------ Mail-Debug

        private void ApplyMailDebugSettings(bool enabled, bool openWindow)
        {
            bool changed = enabled != MailDiagnostics.IsEnabled;
            MailDiagnostics.SetEnabled(enabled);
            _mailDebugButton.IsVisible = enabled;
            _taskDashboard.ShowClearListButton(enabled);
            if (!enabled) _mailDebugWindow?.Close();
            else if (changed && openWindow) ShowMailDebugWindow();
        }

        private void ShowMailDebugWindow()
        {
            if (!MailDiagnostics.IsEnabled) return;
            if (_mailDebugWindow != null)
            {
                if (_mailDebugWindow.WindowState == WindowState.Minimized) _mailDebugWindow.WindowState = WindowState.Normal;
                _mailDebugWindow.Activate();
                return;
            }

            _mailDebugWindow = new MailDebugWindow();
            _mailDebugWindow.Closed += (_, _) => _mailDebugWindow = null;
            _mailDebugWindow.Show(this);
        }

        // ------------------------------------------------------------ Posteingang

        private static AppSettings LoadAppSettings() => new AppSettingsStore().Load();

        private bool CanRestartForUpdate() =>
            !_closed && !_automaticMailCheckRunning && !_workflow.IsResetting && !_workflow.IsSendingOutbox &&
            _workflow.ReplyImportLock.CurrentCount > 0;


        private bool _closeDialogOpen;

        /// <summary>Fragt beim Klick auf X, ob das Programm im Hintergrund weiterlaufen oder beendet werden soll.</summary>
        private async Task AskCloseBehaviorAsync()
        {
            if (_closeDialogOpen) return;
            string behavior = "Fragen";
            try { behavior = LoadAppSettings().CloseBehavior; } catch { }
            if (behavior == "Hintergrund") { App.HideToTray(this); return; }
            if (behavior == "Beenden") { App.ExitApplication(); return; }

            _closeDialogOpen = true;
            try
            {
                (string choice, bool remember) = await CloseChoiceDialog.ShowAsync(this);
                if (choice == "Abbrechen") return;
                if (remember)
                {
                    try
                    {
                        AppSettingsStore store = new(AppPaths.SettingsFilePath);
                        AppSettings current = store.Load();
                        current.CloseBehavior = choice;
                        store.Save(current);
                    }
                    catch (Exception error)
                    {
                        MailDiagnostics.Failure(MailDebugArea.Versand, "Schließen-Einstellung konnte nicht gespeichert werden", error);
                    }
                }
                if (choice == "Hintergrund") App.HideToTray(this);
                else App.ExitApplication();
            }
            finally
            {
                _closeDialogOpen = false;
            }
        }

        private async Task<int> ImportPracticeRepliesAsync(MailSettings settings, string password, CancellationToken token)
        {
            int analyzed = await _workflow.ImportPracticeRepliesAsync(settings, password, token);
            if (analyzed > 0)
            {
                RefreshTaskViews();
                RefreshMailActions();
            }
            return analyzed;
        }

        private async Task PrepareInboxReplyAsync(MimeMessage message)
        {
            try
            {
                var (practice, source, recipient) = _workflow.PrepareInboxReply(message);
                if (recipient == null)
                {
                    await Dialogs.ShowAsync(this, "In der Nachricht ist keine Antwortadresse enthalten.", "Posteingang");
                    return;
                }

                MailReplyDraftWindow window = new(practice, source, recipient.Address);
                if (await window.ShowDialog<bool>(this))
                {
                    if (practice == null)
                    {
                        window.DraftEntry.PracticeName = string.IsNullOrWhiteSpace(recipient.Name) ? recipient.Address : recipient.Name;
                    }
                    _workflow.AppendHistory(window.DraftEntry);
                    RefreshMailActions();
                    _ = SendQueuedMailsAutomaticallyAsync();
                }
            }
            catch (Exception error)
            {
                await Dialogs.ShowAsync(this, error.Message, "Antwort konnte nicht vorbereitet werden", DialogIcon.Warning);
            }
        }

        private void ConfigureMailPolling()
        {
            _mailPollTimer.Stop();
            int minutes = Math.Clamp(LoadAppSettings().Workflow?.MailCheckIntervalMinutes ?? 0, 0, 1440);
            if (minutes > 0)
            {
                _mailPollTimer.Interval = TimeSpan.FromMinutes(minutes);
                _mailPollTimer.Start();
            }
        }

        private async Task CheckMailAutomaticallyAsync()
        {
            if (_workflow.IsResetting || _automaticMailCheckRunning || _closed) return;
            _automaticMailCheckRunning = true;
            try
            {
                await CheckMailAsync(showNoNewMessage: false);
            }
            finally
            {
                _automaticMailCheckRunning = false;
            }
        }

        private async Task CheckMailAsync(bool showNoNewMessage)
        {
            CancellationToken token = _lifetime.Token;
            try
            {
                MailSettings settings = LoadAppSettings().Mail;
                string password = MailService.GetConfiguredImapPassword(settings);
                int analyzed = await ImportPracticeRepliesAsync(settings, password, token);
                token.ThrowIfCancellationRequested();
                if (_workflow.IsResetting) return;
                if (analyzed > 0 && _workspace.SelectedItem == _inboxPage) await _inbox.RefreshAfterAutomaticCheckAsync();
                if (showNoNewMessage)
                {
                    await Dialogs.ShowAsync(this, analyzed > 0 ? $"{analyzed} neue Nachricht(en) ausgewertet." : "Keine neuen Nachrichten.", "Mailabruf");
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception error)
            {
                if (token.IsCancellationRequested) return;
                MailDiagnostics.Failure(MailDebugArea.Empfang, "Mailabruf oder Auswertung fehlgeschlagen", error);
                _inbox.ShowAutomaticCheckError(error.Message);
                if (showNoNewMessage) await Dialogs.ShowAsync(this, error.Message, "Mailabruf fehlgeschlagen", DialogIcon.Warning);
            }
        }

        // ------------------------------------------------------------ Postausgang

        private Control CreateOutboxContent()
        {
            _mailActionsGrid.ItemsSource = _mailActions;
            _mailActionsGrid.SelectionMode = DataGridSelectionMode.Extended;
            _mailActionsGrid.Columns.Add(new DataGridCheckBoxColumn
            {
                Header = "Senden", Width = new DataGridLength(70),
                Binding = new Binding(nameof(MailActionItem.ShouldSend)) { Mode = BindingMode.TwoWay }
            });
            _mailActionsGrid.Columns.Add(Ui.Column("Aktion", nameof(MailActionItem.Aktion), 160));
            _mailActionsGrid.Columns.Add(Ui.Column("Praxis", nameof(MailActionItem.PraxisName), 220));
            _mailActionsGrid.Columns.Add(Ui.Column("Ort", nameof(MailActionItem.Ort), 120));
            _mailActionsGrid.Columns.Add(Ui.Column("E-Mail", nameof(MailActionItem.Email), 220));
            _mailActionsGrid.Columns.Add(Ui.Column("Status", nameof(MailActionItem.Status), 120));
            _mailActionsGrid.Columns.Add(Ui.Column("Mailart", nameof(MailActionItem.Mailart), 190));
            _mailActionsGrid.Columns.Add(Ui.Column("Betreff", nameof(MailActionItem.SubjectOverride), 360));
            _mailActionsGrid.Columns.Add(Ui.Column("Vorgemerkt", nameof(MailActionItem.FaelligSeit), 100));
            _mailActionsGrid.Columns.Add(Ui.Column("Versandhinweis", nameof(MailActionItem.Grund), 260));
            foreach (DataGridColumn column in _mailActionsGrid.Columns.Skip(1)) column.IsReadOnly = true;

            _refreshMailActions.Click += (_, _) => RefreshMailActions();
            _sendDueMails.Click += async (_, _) => await SendDueMailsAsync();

            Grid queue = Ui.Grid("38,*,24,26");
            queue.Margin = new Thickness(12);
            queue.Add(Ui.Row(8, _refreshMailActions, _sendDueMails));
            queue.Add(_mailActionsGrid, 1);
            queue.Add(_sendProgress, 2).Margin = new Thickness(0, 4, 0, 0);
            queue.Add(_sendStatus, 3);

            _outboxTabs.ItemsSource = new[] { new TabItem { Header = "Warteschlange", Content = queue }, _sentPage };
            _outboxTabs.SelectedIndex = 0;
            _outboxTabs.SelectionChanged += (_, e) => { if (e.Source == _outboxTabs) RefreshSentMailView(); };
            return _outboxTabs;
        }

        private void RefreshSentMailView()
        {
            if (_workspace.SelectedItem == _outboxPage && _outboxTabs.SelectedItem == _sentPage)
                _sentView.ShowMessages(_workflow.LoadSentMails());
        }

        private void RefreshMailActions()
        {
            _mailActions.Clear();
            try
            {
                foreach (MailActionItem action in _workflow.CreateQueuedReplyMailActions()) _mailActions.Add(action);
            }
            catch (Exception error)
            {
                MailDiagnostics.Failure(MailDebugArea.Versand, "Postausgang konnte nicht gelesen werden", error);
            }

            if (!_workflow.IsSendingOutbox)
            {
                _sendDueMails.IsEnabled = _mailActions.Count > 0;
                int held = _mailActions.Count(action => action.RequiresManualRetry);
                _sendStatus.Text = held > 0 ? $"{_mailActions.Count} im Postausgang, davon {held} zur Prüfung." :
                    $"{_mailActions.Count} Mail(s) im Postausgang.";
            }
            RefreshSentMailView();
        }

        private async Task SendDueMailsAsync()
        {
            if (_workflow.IsSendingOutbox) return;
            _mailActionsGrid.CommitEdit();
            List<MailActionItem> selected = _mailActions.Where(action => action.ShouldSend).ToList();
            if (selected.Count == 0)
            {
                await Dialogs.ShowAsync(this, "Bitte markiere mindestens eine Mail.", "Postausgang");
                return;
            }

            List<MailActionItem> batch = selected.Take(MailWorkflowService.MaxMailsPerSendRun).ToList();
            int remaining = selected.Count - batch.Count;
            string confirmation = $"{batch.Count} markierte Mail(s) senden?";
            if (remaining > 0) confirmation += $"\n\n{remaining} weitere Mail(s) bleiben für den nächsten Durchlauf im Postausgang.";
            if (!await Dialogs.ConfirmAsync(this, confirmation, "Mails senden", defaultNo: true)) return;

            await RunOutboxBatchAsync(batch, interactive: true);
        }

        private async Task SendQueuedMailsAutomaticallyAsync()
        {
            // Beim Versand über das lokale Mailprogramm wird nie automatisch gesendet, weil jede Mail bestätigt werden muss.
            if (LoadAppSettings().Mail.UseLocalMailClient) return;
            while (!_workflow.IsResetting && !_workflow.IsSendingOutbox && !_closed && !_lifetime.IsCancellationRequested &&
                   DateTime.Now >= _workflow.OutboxRetryAfter)
            {
                List<MailActionItem> batch;
                try
                {
                    batch = _workflow.CreateQueuedReplyMailActions().Where(action => !action.RequiresManualRetry)
                        .Take(MailWorkflowService.MaxMailsPerSendRun).ToList();
                }
                catch (Exception error)
                {
                    MailDiagnostics.Failure(MailDebugArea.Versand, "Postausgang konnte nicht gelesen werden", error);
                    return;
                }

                if (batch.Count == 0 || !await RunOutboxBatchAsync(batch, interactive: false)) return;
            }
        }

        private async Task<bool> RunOutboxBatchAsync(IReadOnlyList<MailActionItem> batch, bool interactive)
        {
            if (_workflow.IsResetting || _workflow.IsSendingOutbox || _closed) return false;
            _sendDueMails.IsEnabled = false;
            _refreshMailActions.IsEnabled = false;
            _mailActionsGrid.IsEnabled = false;
            _sendProgress.Maximum = Math.Max(1, batch.Count);
            _sendProgress.Value = 0;
            _sendStatus.Text = $"Bereit zum Versand von {batch.Count} Mail(s).";
            try
            {
                MailSendBatchResult? result = await _workflow.RunOutboxBatchAsync(batch, (done, total, text) =>
                    Dispatcher.UIThread.Post(() =>
                    {
                        _sendProgress.Maximum = Math.Max(1, total);
                        _sendProgress.Value = Math.Clamp(done, 0, Math.Max(1, total));
                        _sendStatus.Text = text;
                    }));
                if (result == null) return false;

                RefreshMailActions();
                bool failed = result.FailureCount > 0 || result.RecordingFailures.Count > 0 || result.StoppedEarly;
                int held = _mailActions.Count(action => action.RequiresManualRetry);
                _sendStatus.Text = $"{result.SuccessCount} gesendet. {_mailActions.Count} im Postausgang." + (held > 0 ? $" {held} zur Prüfung." : "");
                if (interactive)
                {
                    await Dialogs.ShowAsync(this, result.FormatSummary(), "Postausgang", failed ? DialogIcon.Warning : DialogIcon.Information);
                }
                return !failed;
            }
            catch (Exception error)
            {
                _sendStatus.Text = $"Versand wartet. {error.Message}";
                if (interactive) await Dialogs.ShowAsync(this, error.Message, "Postausgang", DialogIcon.Warning);
                return false;
            }
            finally
            {
                _sendDueMails.IsEnabled = _mailActions.Count > 0;
                _refreshMailActions.IsEnabled = true;
                _mailActionsGrid.IsEnabled = true;
            }
        }

        // ------------------------------------------------------------ Lokale Daten zurücksetzen

        private async Task ResetLocalDataAsync()
        {
            _workflow.IsResetting = true;
            _mailPollTimer.Stop();
            _outboxTimer.Stop();
            IsEnabled = false;
            Cursor = new Cursor(StandardCursorType.Wait);
            await _workflow.ReplyImportLock.WaitAsync();
            try
            {
                while (_workflow.IsSendingOutbox) await Task.Delay(100);
                try
                {
                    await Task.Run(LocalDataReset.Reset);
                }
                finally
                {
                    _workflow.LastMailAnalysisResults.Clear();
                    _inbox.ResetMailbox();
                    MailDiagnostics.Clear();
                    _workflow.ReloadPractices();
                    foreach (RawDataView rawData in _tabs.Select(tab => tab.Content).OfType<RawDataView>()) rawData.LoadData();
                    RefreshTaskViews();
                    RefreshMailActions();
                    _sentView.ShowMessages(_workflow.LoadSentMails());
                    _sendProgress.Value = 0;
                    _workflow.OutboxRetryAfter = DateTime.MinValue;
                }
            }
            finally
            {
                _workflow.ReplyImportLock.Release();
                _workflow.IsResetting = false;
                Cursor = Cursor.Default;
                IsEnabled = true;
                ConfigureMailPolling();
                _outboxTimer.Start();
            }
        }
    }
}
