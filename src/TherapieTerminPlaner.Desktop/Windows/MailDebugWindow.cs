using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace TherapieTerminPlaner
{
    /// <summary>Laufendes Mail-Protokoll (MailDebugForm).</summary>
    internal sealed class MailDebugWindow : Window
    {
        private readonly ComboBox _filter = new() { Width = 160 };
        private readonly CheckBox _follow = new() { Content = "Automatisch scrollen", IsChecked = true };
        private readonly Button _copy = new() { Content = "Kopieren" };
        private readonly TextBox _log = new()
        {
            IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap,
            FontFamily = new FontFamily("Consolas, Menlo, DejaVu Sans Mono, monospace")
        };
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(350) };
        private long _revision = -1;
        private MailDebugEntry[] _entries = Array.Empty<MailDebugEntry>();

        public MailDebugWindow()
        {
            Title = "Mail-Debug";
            Width = 1010;
            Height = 520;
            MinWidth = 610;
            MinHeight = 300;
            ShowInTaskbar = false;

            Button clear = new() { Content = "Protokoll leeren" };
            List<object> items = new() { "Alle Ereignisse" };
            items.AddRange(Enum.GetValues<MailDebugArea>().Cast<object>());
            _filter.ItemsSource = items;
            _filter.SelectedIndex = 0;

            Grid layout = Ui.Grid("Auto,*");
            StackPanel toolbar = Ui.Row(8, _filter, _follow, _copy, clear);
            toolbar.Margin = new Thickness(4);
            layout.Add(toolbar);
            layout.Add(_log, 1);
            Content = layout;

            _filter.SelectionChanged += (_, _) => RenderEntries();
            _follow.IsCheckedChanged += (_, _) => { if (_follow.IsChecked == true) ScrollToEnd(); };
            _copy.Click += async (_, _) =>
            {
                if (string.IsNullOrEmpty(_log.Text)) return;
                await Dialogs.CopyToClipboardAsync(this, string.IsNullOrEmpty(_log.SelectedText) ? _log.Text : _log.SelectedText);
            };
            clear.Click += (_, _) =>
            {
                MailDiagnostics.Clear();
                RefreshEntries();
            };
            _timer.Tick += (_, _) => RefreshEntries();
            Opened += (_, _) =>
            {
                RefreshEntries();
                _timer.Start();
            };
            Closed += (_, _) => _timer.Stop();
        }

        private void RefreshEntries()
        {
            if (MailDiagnostics.ReadIfChanged(ref _revision) is { } snapshot)
            {
                _entries = snapshot;
                RenderEntries();
            }
        }

        private void RenderEntries()
        {
            IEnumerable<MailDebugEntry> visible = _filter.SelectedItem is MailDebugArea area
                ? _entries.Where(entry => entry.Area == area)
                : _entries;
            bool hadSelection = !string.IsNullOrEmpty(_log.SelectedText);
            _log.Text = string.Join(Environment.NewLine, visible);
            _copy.IsEnabled = !string.IsNullOrEmpty(_log.Text);
            if (_follow.IsChecked == true && !hadSelection) ScrollToEnd();
        }

        private void ScrollToEnd() => _log.CaretIndex = _log.Text?.Length ?? 0;
    }
}
