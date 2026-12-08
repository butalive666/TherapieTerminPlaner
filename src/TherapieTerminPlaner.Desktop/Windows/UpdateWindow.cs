using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;

namespace TherapieTerminPlaner
{
    internal sealed class UpdateWindow : TaskWorkWindowBase
    {
        private static readonly Version InstalledVersion = Version.Parse(typeof(UpdateWindow).Assembly.GetName().Version!.ToString(3));
        private readonly Func<ReleaseUpdater> _createUpdater;
        private readonly Func<UpdateTarget> _getTarget;
        private readonly Func<bool> _canExit;
        private readonly Action<UpdateTarget, string> _openPackage;
        private readonly CancellationTokenSource _lifetime = new();
        private readonly TextBox _notes = Ui.MultiLineBox(readOnly: true);
        private readonly TextBlock _status = Ui.Text(foreground: Ui.GrayText);
        private readonly ProgressBar _progress = new() { Maximum = 100, IsVisible = false };
        private readonly Button _install = Ui.Button("Update installieren", 165);
        private readonly Button _openFolder = Ui.Button("Ordner öffnen", 125);
        private ReleaseUpdater? _updater;
        private AppRelease? _release;
        private string? _downloadedPath;
        private bool _busy;
        private bool _closed;

        internal UpdateWindow(Func<bool> canExit, Func<ReleaseUpdater>? createUpdater = null,
            Func<UpdateTarget>? getTarget = null, Action<UpdateTarget, string>? openPackage = null)
            : base("Programmupdates")
        {
            _canExit = canExit;
            _createUpdater = createUpdater ?? (() => ReleaseUpdater.FromConfiguration(typeof(UpdateWindow).Assembly));
            _getTarget = getTarget ?? UpdateTarget.Current;
            _openPackage = openPackage ?? OpenPackage;
            Width = 780;
            Height = 535;
            MinWidth = 490;
            MinHeight = 365;
            HeaderLabel.Text = $"Installierte Version {InstalledVersion}";
            AutomationProperties.SetName(_notes, "Versionshinweise");

            Grid layout = Ui.Grid("*,Auto,Auto");
            layout.Add(CreateTaskCard("Versionshinweise", Ui.Rgb(79, 119, 196), _notes));
            _status.Margin = new Thickness(0, 8, 0, 0);
            layout.Add(_status, 1);
            _progress.Margin = new Thickness(0, 8, 0, 0);
            layout.Add(_progress, 2);
            ContentPanel.Children.Add(layout);

            _install.IsVisible = false;
            _install.Classes.Add("accent");
            _openFolder.IsVisible = false;
            AddBottomActionButton(_openFolder);
            AddBottomActionButton(_install);
            CloseButton.IsCancel = true;
            _install.Click += async (_, _) => await InstallAsync();
            _openFolder.Click += (_, _) => OpenDownloadFolder();
            Opened += async (_, _) => await CheckAsync();
            Closed += (_, _) =>
            {
                _closed = true;
                _lifetime.Cancel();
                _lifetime.Dispose();
            };
        }

        private async Task CheckAsync()
        {
            _status.Text = "Suche nach Updates …";
            using CancellationTokenSource request = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            request.CancelAfter(TimeSpan.FromSeconds(45));
            try
            {
                UpdateTarget target = _getTarget();
                _updater = _createUpdater();
                UpdateCheckResult result = await _updater.CheckAsync(InstalledVersion, target, request.Token);
                if (_closed) return;

                if (result.LatestVersion == null)
                {
                    _status.Text = "Für v2 ist noch kein reguläres GitHub-Release verfügbar.";
                    return;
                }
                if (result.LatestVersion <= InstalledVersion)
                {
                    _status.Text = "Die installierte Version ist aktuell.";
                    return;
                }

                HeaderLabel.Text = $"Installiert {InstalledVersion} · Verfügbar {result.LatestVersion}";
                if (result.Release is not { } release)
                {
                    _status.Text = $"Für diese Installation fehlt das Paket {target.FileName(result.LatestVersion)}.";
                    return;
                }

                _release = release;
                _notes.Text = string.IsNullOrWhiteSpace(release.Notes) ? "Für diese Version sind keine Hinweise hinterlegt." : release.Notes.Trim();
                _status.Text = $"{release.FileName}\n{Instructions(release.Target.Kind)}";
                _install.IsVisible = true;
                CloseButton.Content = "Später";
            }
            catch (Exception error) when (IsUpdateError(error))
            {
                if (!_closed) _status.Text = error is OperationCanceledException
                    ? "Die Update-Suche hat zu lange gedauert. Versuche es erneut."
                    : $"Updates konnten nicht geprüft werden.\n{error.Message}";
            }
        }

        private async Task InstallAsync()
        {
            if (_busy || _closed || _updater == null || _release is not { } release) return;
            bool restartsApp = release.Target.Kind == UpdatePackageKind.WindowsSetup;
            if (restartsApp && !_canExit())
            {
                _status.Text = "Ein Mailvorgang oder eine Datenänderung läuft noch. Versuche es danach erneut.";
                return;
            }

            _busy = true;
            _install.IsEnabled = false;
            CloseButton.Content = "Abbrechen";
            using CancellationTokenSource request = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            request.CancelAfter(TimeSpan.FromMinutes(15));
            try
            {
                if (_downloadedPath == null)
                {
                    _progress.Value = 0;
                    _progress.IsVisible = true;
                    _status.Text = $"{release.FileName} wird heruntergeladen und geprüft …";
                    Progress<int> progress = new(percent =>
                    {
                        if (!_closed && _busy) _progress.Value = percent;
                    });
                    _downloadedPath = await _updater.DownloadAsync(release, progress, request.Token);
                }
                else
                {
                    string savedPath = _downloadedPath;
                    _downloadedPath = null;
                    _openFolder.IsVisible = false;
                    await ReleaseUpdater.VerifyDownloadedPackageAsync(release, savedPath, request.Token);
                    _downloadedPath = savedPath;
                }
                if (_closed) return;

                _openFolder.IsVisible = true;
                if (restartsApp && !_canExit())
                {
                    _status.Text = "Das Paket wurde geprüft. Starte die Installation nach Abschluss der laufenden Vorgänge.";
                    return;
                }

                _openPackage(release.Target, _downloadedPath);
                if (_closed) return;
                _status.Text = $"Paket heruntergeladen und geprüft.\n{Instructions(release.Target.Kind)}";
                _install.IsVisible = false;
            }
            catch (Exception error) when (IsUpdateError(error))
            {
                if (!_closed) _status.Text = error is OperationCanceledException
                    ? "Der Download hat zu lange gedauert. Du kannst es erneut versuchen."
                    : $"Das Update konnte nicht vorbereitet werden.\n{error.Message}";
            }
            finally
            {
                _busy = false;
                if (!_closed)
                {
                    _install.IsEnabled = true;
                    _progress.IsVisible = false;
                    CloseButton.Content = _downloadedPath == null ? "Später" : "Schließen";
                }
            }
        }

        private void OpenDownloadFolder()
        {
            if (_downloadedPath == null) return;
            try
            {
                Dialogs.OpenWithSystem(Path.GetDirectoryName(_downloadedPath)!);
            }
            catch (Exception error) when (IsUpdateError(error))
            {
                _status.Text = $"Download gespeichert unter {_downloadedPath}\n{error.Message}";
            }
        }

        private static void OpenPackage(UpdateTarget target, string path)
        {
            if (target.Kind == UpdatePackageKind.WindowsSetup)
            {
                using Process installer = Process.Start(WindowsSetupStartInfo(target, path))
                    ?? throw new IOException("Das Windows-Setup konnte nicht gestartet werden.");
                App.ExitApplication();
                return;
            }

            if (target.Kind is UpdatePackageKind.LinuxArchive or UpdatePackageKind.LinuxAppImage)
            {
                if (target.Kind == UpdatePackageKind.LinuxAppImage && OperatingSystem.IsLinux())
                    File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                Dialogs.OpenWithSystem(Path.GetDirectoryName(path)!);
                return;
            }

            Dialogs.OpenWithSystem(path);
        }

        internal static ProcessStartInfo WindowsSetupStartInfo(UpdateTarget target, string path)
        {
            var start = new ProcessStartInfo
            {
                FileName = path,
                WorkingDirectory = Path.GetDirectoryName(path)!,
                UseShellExecute = true
            };
            start.ArgumentList.Add(target.AllUsers ? "/ALLUSERS" : "/CURRENTUSER");
            return start;
        }

        private static string Instructions(UpdatePackageKind kind) => kind switch
        {
            UpdatePackageKind.WindowsSetup => "Der Planer wird beendet und das Windows-Setup übernimmt die Installation.",
            UpdatePackageKind.WindowsPortable => "Entpacke das ZIP vollständig in einen Ordner und starte den Planer dort.",
            UpdatePackageKind.MacAppleSilicon or UpdatePackageKind.MacIntel =>
                "Beende den Planer und ziehe die App aus der geöffneten DMG in deinen Programme-Ordner.",
            UpdatePackageKind.LinuxDeb => "Installiere das geöffnete Paket mit der Paketverwaltung deines Systems.",
            UpdatePackageKind.LinuxAppImage => "Öffne das heruntergeladene AppImage aus dem Downloadordner.",
            UpdatePackageKind.LinuxArchive => "Entpacke das vollständige Archiv und starte den Planer aus dem neuen Ordner.",
            _ => ""
        };

        private static bool IsUpdateError(Exception error) =>
            error is HttpRequestException or IOException or InvalidDataException or InvalidOperationException or UnauthorizedAccessException or
                JsonException or OperationCanceledException or NotSupportedException or Win32Exception;
    }
}
