using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace TherapieTerminPlaner
{
    public sealed class App : Application
    {
        internal static string? StartupError { get; set; }

        /// <summary>Wird nach einem Wechsel zwischen hellem und dunklem Modus ausgelöst.</summary>
        internal static event Action? ThemeChanged;

        internal static void ApplyTheme(string mode)
        {
            if (Current is not App app) return;
            app.RequestedThemeVariant = mode switch
            {
                "Hell" => ThemeVariant.Light,
                "Dunkel" => ThemeVariant.Dark,
                _ => ThemeVariant.Default
            };
            app.UpdatePalette();
        }

        internal static bool IsDarkMode => Ui.IsDark;

        /// <summary>True, sobald das Programm wirklich beendet wird (nicht nur in den Hintergrund).</summary>
        internal static bool IsExiting { get; private set; }

        private TrayIcon? _trayIcon;

        /// <summary>Versteckt das Hauptfenster; das Programm läuft mit einem Symbol im Infobereich weiter.</summary>
        internal static void HideToTray(Window window)
        {
            if (Current is not App app) return;
            app.EnsureTrayIcon();
            if (app._trayIcon != null) app._trayIcon.IsVisible = true;
            // Unter Linux gibt es nicht überall einen Infobereich; dort wird nur minimiert, damit das Fenster erreichbar bleibt.
            if (OperatingSystem.IsLinux()) window.WindowState = WindowState.Minimized;
            else window.Hide();
        }

        internal static void ShowFromTray()
        {
            if (Current is not App app || app.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;
            if (desktop.MainWindow is not Window main) return;
            main.Show();
            if (main.WindowState == WindowState.Minimized) main.WindowState = WindowState.Normal;
            main.Activate();
            if (app._trayIcon != null) app._trayIcon.IsVisible = false;
        }

        /// <summary>Beendet das Programm vollständig, auch wenn noch Hintergrundprozesse laufen.</summary>
        internal static void ExitApplication()
        {
            IsExiting = true;
            if (Current is App app)
            {
                if (app._trayIcon != null) app._trayIcon.IsVisible = false;
                if (app.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                {
                    foreach (Window window in desktop.Windows.ToList()) window.Close();
                    desktop.Shutdown();
                    return;
                }
            }
            Environment.Exit(0);
        }

        private void EnsureTrayIcon()
        {
            if (_trayIcon != null) return;
            NativeMenu menu = new();
            NativeMenuItem open = new("TherapieTerminPlaner öffnen");
            open.Click += (_, _) => ShowFromTray();
            NativeMenuItem exit = new("Beenden");
            exit.Click += (_, _) => ExitApplication();
            menu.Items.Add(open);
            menu.Items.Add(new NativeMenuItemSeparator());
            menu.Items.Add(exit);
            _trayIcon = new TrayIcon
            {
                ToolTipText = "TherapieTerminPlaner läuft im Hintergrund",
                Menu = menu,
                IsVisible = false
            };
            try
            {
                using Stream stream = Avalonia.Platform.AssetLoader.Open(new Uri("avares://TherapieTerminPlaner/Assets/icon-256.png"));
                _trayIcon.Icon = new WindowIcon(stream);
            }
            catch
            {
                // Ohne Icon zeigt das System ein Standardsymbol.
            }
            _trayIcon.Clicked += (_, _) => ShowFromTray();
            TrayIcon.SetIcons(this, new TrayIcons { _trayIcon });
        }

        private void UpdatePalette()
        {
            Ui.ApplyPalette(ActualThemeVariant == ThemeVariant.Dark);
            ThemeChanged?.Invoke();
        }

        public override void Initialize()
        {
            string themeMode = "System";
            try
            {
                if (StartupError == null) themeMode = new AppSettingsStore(AppPaths.SettingsFilePath).Load().ThemeMode;
            }
            catch
            {
                // Ohne lesbare Einstellungen gilt die Systemeinstellung.
            }
            ActualThemeVariantChanged += (_, _) => UpdatePalette();
            ApplyTheme(themeMode);
            Styles.Add(new FluentTheme());
            Styles.Add(new StyleInclude(new Uri("avares://TherapieTerminPlaner/"))
            {
                Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml")
            });
            Ui.AddAppStyles(Styles);
            WindowChrome.AddStyles(Styles);
            WindowChrome.Register();
            HelpNavigation.Register();
            LocalMailClient.Register();
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                if (StartupError != null)
                {
                    Window error = Dialogs.CreateMessageWindow(StartupError, "TherapieTerminPlaner", DialogIcon.Error, DialogButtons.Ok);
                    desktop.MainWindow = error;
                }
                else
                {
                    desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                    SplashWindow splash = new();
                    desktop.MainWindow = splash;
                    desktop.ShutdownRequested += (_, _) =>
                    {
                        IsExiting = true;
                        MailDiagnostics.SetEnabled(false);
                    };
                    splash.Opened += async (_, _) =>
                    {
                        await Task.Delay(1400);
                        MainWindow main = new();
                        desktop.MainWindow = main;
                        main.Show();
                        splash.Close();
                    };
                }
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
