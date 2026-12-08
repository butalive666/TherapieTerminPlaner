using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace TherapieTerminPlaner
{
    /// <summary>
    /// Debug- und Protokollfenster der 116117-Suche (Ersatz für ElevenSixteenBrowserSearchForm).
    /// Der eigentliche Browser läuft als eigenes Fenster über Playwright.
    /// </summary>
    internal sealed class ElevenSixteenBrowserSearchWindow : Window
    {
        private readonly ElevenSixteenBrowserSession _session;
        private readonly bool _allowManualControls;
        private readonly TextBox _log = new()
        {
            IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Consolas, Menlo, DejaVu Sans Mono, monospace"), FontSize = 12
        };
        private readonly Button _autoFill = new() { Content = "Automatik starten", HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly Button _readPage = new() { Content = "Treffer aus Seite lesen", HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly Button _savePage = new() { Content = "Seite zur Analyse speichern", HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly ProgressBar _progress = new() { Minimum = 0, Maximum = 100, Height = 8, IsIndeterminate = false };
        private readonly TextBlock _progressText = Ui.Text("Bereit", foreground: Ui.GrayText, wrap: false, ellipsis: true);
        private readonly Button _useResults = new() { Content = "Treffer übernehmen", Width = 170, IsEnabled = false };
        private TaskCompletionSource<DialogResult> _completion = new();
        private bool _busy;

        public List<SearchResultCandidate> Candidates => _session.Candidates;
        public ElevenSixteenBrowserSession Session => _session;

        public ElevenSixteenBrowserSearchWindow(OnlineSearchRequest request, bool showBrowser, bool allowManualControls)
        {
            _session = new ElevenSixteenBrowserSession(request, showBrowser);
            _allowManualControls = allowManualControls;
            Title = "116117-Suche";
            Width = 760;
            Height = 820;
            MinWidth = 680;
            MinHeight = 620;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            _session.LogAdded += QueueLogLine;
            _session.StatusChanged += _ => Dispatcher.UIThread.Post(() => _useResults.IsEnabled = _session.CollectedCount > 0 && allowManualControls);
            _session.ProgressChanged += (percent, text) => Dispatcher.UIThread.Post(() => SetProgress(percent, text));
            _savePage.Click += async (_, _) =>
            {
                string? file = await _session.SavePageAsync();
                if (file != null) Dialogs.OpenWithSystem(Path.GetDirectoryName(file)!);
            };

            _autoFill.Click += async (_, _) => await RunGuardedAsync(_session.RunAutomationAsync);
            _readPage.Click += async (_, _) => await RunGuardedAsync(_session.ReadVisiblePageAsync);
            _useResults.Click += async (_, _) =>
            {
                List<SearchResultCandidate> candidates = await _session.FinishWithCollectedCandidatesAsync();
                _completion.TrySetResult(candidates.Count > 0 ? DialogResult.Ok : DialogResult.Cancel);
            };

            Grid actions = Ui.Grid("24,Auto,Auto", "48*,52*");
            actions.Add(Ui.Text("116117-Suche", bold: true), 0, 0, columnSpan: 2);
            actions.Add(_autoFill, 1, 0).Margin = new Thickness(0, 4, 6, 0);
            actions.Add(_readPage, 1, 1).Margin = new Thickness(0, 4, 0, 0);
            actions.Add(_savePage, 2, 1).Margin = new Thickness(0, 6, 0, 0);

            StackPanel take = new() { Spacing = 4, Margin = new Thickness(0, 8, 0, 0) };
            take.Children.Add(Ui.Text("Übernahme", bold: true));
            take.Children.Add(_useResults);

            StackPanel top = new() { Spacing = 8 };
            top.Children.Add(Ui.Text(_session.RequestDescription));
            top.Children.Add(new Border { BorderBrush = Ui.BorderGray, BorderThickness = new Thickness(1), Padding = new Thickness(8), Child = actions });
            top.Children.Add(take);
            top.IsVisible = allowManualControls;

            Button cancel = new() { Content = "Abbrechen", Width = 120, HorizontalAlignment = HorizontalAlignment.Right };
            cancel.Click += (_, _) =>
            {
                _session.AppendLog("Status: 116117-Schritt wurde abgebrochen.");
                _completion.TrySetResult(DialogResult.Cancel);
                Close();
            };

            StackPanel progressPanel = new() { Spacing = 4, Margin = new Thickness(0, 10, 0, 0) };
            progressPanel.Children.Add(_progress);
            progressPanel.Children.Add(_progressText);

            Grid root = Ui.Grid("Auto,Auto,*,54");
            root.Margin = new Thickness(10);
            root.Add(top);
            root.Add(progressPanel, 1);
            root.Add(_log, 2).Margin = new Thickness(0, 10, 0, 0);
            cancel.Margin = new Thickness(0, 8, 0, 0);
            root.Add(cancel, 3);
            Content = root;

            Opened += async (_, _) =>
            {
                if (!allowManualControls) return;
                await RunGuardedAsync(_session.StartAsync);
            };
            Closed += async (_, _) =>
            {
                _completion.TrySetResult(DialogResult.Cancel);
                await _session.DisposeAsync();
            };
            SetButtonsEnabled(allowManualControls);
        }

        // Protokollzeilen werden gesammelt und gebündelt angezeigt. Bei 50 Treffern kommen sonst
        // Hunderte Einzelaktualisierungen, die das Fenster spürbar ausbremsen.
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _pendingLog = new();
        private readonly System.Text.StringBuilder _logBuffer = new();
        private int _logFlushQueued;
        private const int MaxLogCharacters = 400_000;

        private void QueueLogLine(string line)
        {
            _pendingLog.Enqueue(line);
            if (Interlocked.Exchange(ref _logFlushQueued, 1) == 0)
                Dispatcher.UIThread.Post(FlushLog, DispatcherPriority.Background);
        }

        private void FlushLog()
        {
            Interlocked.Exchange(ref _logFlushQueued, 0);
            while (_pendingLog.TryDequeue(out string? line)) _logBuffer.AppendLine(line);
            if (_logBuffer.Length > MaxLogCharacters) _logBuffer.Remove(0, _logBuffer.Length - MaxLogCharacters);
            _log.Text = _logBuffer.ToString();
            _log.CaretIndex = _log.Text.Length;
        }

        public void ResetCompletion() => _completion = new TaskCompletionSource<DialogResult>();
        public Task<DialogResult> WaitForCompletionAsync() => _completion.Task;
        public void AppendExternalLog(string message) => _session.AppendLog(message);

        public void ClearLog()
        {
            _session.ClearLog();
            Dispatcher.UIThread.Post(() => { _logBuffer.Clear(); _log.Text = ""; });
        }

        public Task StartAutomationAsync() => RunGuardedAsync(_session.RunAutomationAsync);

        public async Task<List<SearchResultCandidate>> RunFullAutomaticSearchAsync(CancellationToken token)
        {
            SetButtonsEnabled(false);
            try
            {
                List<SearchResultCandidate> result = await _session.RunFullAutomaticSearchAsync(token);
                _completion.TrySetResult(result.Count > 0 ? DialogResult.Ok : DialogResult.Cancel);
                return result;
            }
            finally
            {
                SetButtonsEnabled(_allowManualControls);
            }
        }

        private void SetProgress(double? percent, string text)
        {
            _progress.IsIndeterminate = percent == null;
            if (percent != null) _progress.Value = percent.Value;
            _progressText.Text = text;
        }

        private async Task RunGuardedAsync(Func<Task> action)
        {
            if (_busy) return;
            _busy = true;
            SetButtonsEnabled(false);
            SetProgress(null, "Läuft …");
            try
            {
                await action();
            }
            catch (Exception error)
            {
                _session.AppendLog("Fehler: " + error.Message);
            }
            finally
            {
                if (_progress.IsIndeterminate) SetProgress(100, "Fertig");
                _busy = false;
                SetButtonsEnabled(_allowManualControls);
                _useResults.IsEnabled = _allowManualControls && _session.CollectedCount > 0;
            }
        }

        private void SetButtonsEnabled(bool enabled)
        {
            _autoFill.IsEnabled = enabled && _allowManualControls;
            _readPage.IsEnabled = enabled && _allowManualControls;
            _savePage.IsEnabled = enabled && _allowManualControls;
        }
    }
}
