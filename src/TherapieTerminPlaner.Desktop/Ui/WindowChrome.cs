using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;

namespace TherapieTerminPlaner
{
    /// <summary>
    /// Eigene Kopfleiste statt der Standard-Titelleiste des Betriebssystems.
    /// Windows: komplett eigene Leiste mit eigenen Fensterknöpfen.
    /// macOS: eigene Leiste, die nativen Ampel-Knöpfe bleiben links erhalten.
    /// Linux: Viele Fenstermanager unterstützen das nicht, dort bleibt die Systemleiste.
    /// </summary>
    internal static class WindowChrome
    {
        public const double HeaderHeight = 46;

        private static readonly AttachedProperty<bool> AppliedProperty =
            AvaloniaProperty.RegisterAttached<Window, bool>("ChromeApplied", typeof(WindowChrome));

        private static Bitmap? _logo;

        public static bool UseCustomChrome => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ||
            Environment.GetEnvironmentVariable("TTP_CUSTOM_CHROME") == "1";

        public static Bitmap Logo => _logo ??= new Bitmap(AssetLoader.Open(new Uri("avares://TherapieTerminPlaner/Assets/icon-256.png")));

        public static void AddStyles(Styles styles)
        {
            styles.Add(new Style(x => x.OfType<Window>())
            {
                Setters = { new Setter(Window.IconProperty, new WindowIcon(AssetLoader.Open(new Uri("avares://TherapieTerminPlaner/Assets/icon-256.png")))) }
            });
            if (UseCustomChrome)
            {
                styles.Add(new Style(x => x.OfType<Window>())
                {
                    Setters =
                    {
                        new Setter(Window.ExtendClientAreaToDecorationsHintProperty, true),
                        new Setter(Window.ExtendClientAreaChromeHintsProperty,
                            OperatingSystem.IsWindows() ? ExtendClientAreaChromeHints.NoChrome : ExtendClientAreaChromeHints.PreferSystemChrome),
                        new Setter(Window.ExtendClientAreaTitleBarHeightHintProperty, HeaderHeight)
                    }
                });
            }

            styles.Add(new Style(x => x.OfType<Button>().Class("chrome"))
            {
                Setters =
                {
                    new Setter(Button.BackgroundProperty, Brushes.Transparent),
                    new Setter(Button.BorderThicknessProperty, new Thickness(0)),
                    new Setter(Button.CornerRadiusProperty, new CornerRadius(0)),
                    new Setter(Button.WidthProperty, 46.0),
                    new Setter(Button.VerticalAlignmentProperty, VerticalAlignment.Stretch),
                    new Setter(Button.FontFamilyProperty, new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets")),
                    new Setter(Button.FontSizeProperty, 10.0)
                }
            });
            styles.Add(new Style(x => x.OfType<Button>().Class("chrome-close").Class(":pointerover").Template().OfType<ContentPresenter>())
            {
                Setters =
                {
                    new Setter(ContentPresenter.BackgroundProperty, new SolidColorBrush(Color.FromRgb(232, 17, 35))),
                    new Setter(ContentPresenter.ForegroundProperty, Brushes.White)
                }
            });
            styles.Add(new Style(x => x.OfType<Button>().Class("toolbar"))
            {
                Setters =
                {
                    new Setter(Button.BackgroundProperty, Brushes.Transparent),
                    new Setter(Button.BorderThicknessProperty, new Thickness(0)),
                    new Setter(Button.PaddingProperty, new Thickness(12, 6)),
                    new Setter(Button.HeightProperty, 34.0),
                    new Setter(Button.VerticalAlignmentProperty, VerticalAlignment.Center)
                }
            });
        }

        /// <summary>Für alle Fenster, die keine eigene Kopfleiste setzen.</summary>
        public static void Register()
        {
            Control.LoadedEvent.AddClassHandler<Window>((window, _) => Apply(window));
        }

        /// <summary>Setzt die Kopfleiste. Optional mit eigenem Inhalt (z. B. der Werkzeugleiste des Hauptfensters).</summary>
        public static void Apply(Window window, Control? headerContent = null, Control? headerRight = null)
        {
            if (window.GetValue(AppliedProperty)) return;
            window.SetValue(AppliedProperty, true);
            if (!UseCustomChrome || window.SystemDecorations == SystemDecorations.None) return;

            Control? content = window.Content as Control;
            window.Content = null;
            Grid root = Ui.Grid($"{HeaderHeight},*");
            root.Add(BuildHeader(window, headerContent, headerRight));
            if (content != null) root.Add(content, 1);
            window.Content = root;
        }

        private static Control BuildHeader(Window window, Control? headerContent, Control? headerRight)
        {
            bool isMac = OperatingSystem.IsMacOS();
            Grid bar = Ui.Grid("*", $"{(isMac ? 78 : 14)},Auto,Auto,*,Auto,Auto");

            Image logo = new() { Source = Logo, Width = 22, Height = 22, Margin = new Thickness(0, 0, 10, 0) };
            RenderOptions.SetBitmapInterpolationMode(logo, BitmapInterpolationMode.HighQuality);
            bar.Add(logo, 0, 1);

            TextBlock title = new()
            {
                FontWeight = FontWeight.SemiBold, FontSize = 13, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 18, 0)
            };
            title.Bind(TextBlock.TextProperty, window.GetObservable(Window.TitleProperty));
            bar.Add(title, 0, 2);

            if (headerContent != null) bar.Add(headerContent, 0, 3);
            if (headerRight != null) bar.Add(headerRight, 0, 4);

            if (OperatingSystem.IsWindows())
            {
                StackPanel buttons = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
                bool isDialog = window.Owner != null || !window.CanResize;
                if (!isDialog)
                {
                    Button minimize = ChromeButton("", "Minimieren", () => window.WindowState = WindowState.Minimized);
                    Button maximize = ChromeButton("", "Maximieren", () => ToggleMaximize(window));
                    window.GetObservable(Window.WindowStateProperty).Subscribe(new ActionObserver<WindowState>(state =>
                    {
                        maximize.Content = state == WindowState.Maximized ? "" : "";
                        ToolTip.SetTip(maximize, state == WindowState.Maximized ? "Wiederherstellen" : "Maximieren");
                    }));
                    buttons.Children.Add(minimize);
                    buttons.Children.Add(maximize);
                }
                Button close = ChromeButton("", "Schließen", window.Close);
                close.Classes.Add("chrome-close");
                buttons.Children.Add(close);
                bar.Add(buttons, 0, 5);
            }

            Border header = new()
            {
                Background = Ui.HeaderBarBrush,
                BorderBrush = Ui.BorderGray,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Child = bar
            };
            header.PointerPressed += (_, args) =>
            {
                if (args.Source is Visual source && IsInsideButtonOrInput(source, header)) return;
                if (!args.GetCurrentPoint(header).Properties.IsLeftButtonPressed) return;
                if (args.ClickCount == 2 && window.CanResize)
                {
                    ToggleMaximize(window);
                    return;
                }
                window.BeginMoveDrag(args);
            };
            return header;
        }

        private static bool IsInsideButtonOrInput(Visual source, Visual stop)
        {
            for (Visual? current = source; current != null && current != stop; current = current.GetVisualParent())
            {
                if (current is Button or TextBox or ComboBox or ToggleButton) return true;
            }
            return false;
        }

        private static void ToggleMaximize(Window window) =>
            window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

        private static Button ChromeButton(string glyph, string tip, Action action)
        {
            Button button = new() { Content = glyph };
            button.Classes.Add("chrome");
            ToolTip.SetTip(button, tip);
            button.Click += (_, _) => action();
            return button;
        }

        private sealed class ActionObserver<T> : IObserver<T>
        {
            private readonly Action<T> _onNext;
            public ActionObserver(Action<T> onNext) => _onNext = onNext;
            public void OnCompleted() { }
            public void OnError(Exception error) { }
            public void OnNext(T value) => _onNext(value);
        }
    }
}
