using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace TherapieTerminPlaner
{
    /// <summary>
    /// Kleine Bausteine, die die Layout-Muster der WinForms-Version (Karten mit Farbbalken,
    /// TableLayoutPanel, Kacheln) in Avalonia nachbilden.
    /// </summary>
    internal static class Ui
    {
        public const double TaskSectionGap = 10;

        // Farben des Designs. Die Pinsel sind veränderlich und werden beim Wechsel zwischen
        // hellem und dunklem Modus umgefärbt, damit alle Fenster sofort mitwechseln.
        public static readonly SolidColorBrush White = new(Colors.White);          // Kartenfläche
        public static readonly SolidColorBrush WindowBackground = new(Colors.White);
        public static readonly SolidColorBrush TextBrush = new(Colors.Black);
        public static readonly SolidColorBrush GrayText = new(Colors.Gray);
        public static readonly SolidColorBrush BorderGray = new(Colors.LightGray);
        public static readonly SolidColorBrush LightBorder = new(Colors.LightGray);
        public static readonly SolidColorBrush Control = new(Colors.WhiteSmoke);   // Leisten, Flächen
        public static readonly SolidColorBrush AccentBrush = new(Colors.SteelBlue);
        public static readonly SolidColorBrush AccentSoftBrush = new(Colors.AliceBlue);
        public static readonly SolidColorBrush HeaderBarBrush = new(Colors.White);
        public static readonly SolidColorBrush RequiredBrush = new(Color.FromRgb(214, 48, 49));
        public static readonly SolidColorBrush LinkBrush = new(Color.FromRgb(0, 102, 204));

        public static bool IsDark { get; private set; }
        public static Color AccentColor => Color.FromRgb(37, 99, 235);
        public static Color SurfaceColor => IsDark ? Color.FromRgb(36, 39, 46) : Colors.White;
        public static Color EmphasizedSurface => Tint(Color.FromRgb(248, 251, 255));
        public static Color SelectedTile => IsDark ? Color.FromRgb(30, 58, 110) : Color.FromRgb(219, 234, 254);
        public static Color SelectedTileBorder => IsDark ? Color.FromRgb(96, 150, 245) : Color.FromRgb(37, 99, 235);

        /// <summary>Übernimmt die Farben für hell oder dunkel.</summary>
        public static void ApplyPalette(bool dark)
        {
            IsDark = dark;
            White.Color = SurfaceColor;
            WindowBackground.Color = dark ? Color.FromRgb(24, 26, 31) : Color.FromRgb(244, 246, 249);
            TextBrush.Color = dark ? Color.FromRgb(230, 232, 236) : Color.FromRgb(28, 31, 36);
            GrayText.Color = dark ? Color.FromRgb(150, 157, 168) : Color.FromRgb(100, 108, 120);
            BorderGray.Color = dark ? Color.FromRgb(56, 61, 70) : Color.FromRgb(222, 226, 232);
            LightBorder.Color = dark ? Color.FromRgb(62, 67, 77) : Color.FromRgb(214, 219, 226);
            Control.Color = dark ? Color.FromRgb(30, 33, 39) : Color.FromRgb(238, 241, 245);
            AccentBrush.Color = dark ? Color.FromRgb(96, 150, 245) : AccentColor;
            AccentSoftBrush.Color = dark ? Color.FromRgb(30, 45, 75) : Color.FromRgb(232, 240, 254);
            HeaderBarBrush.Color = dark ? Color.FromRgb(30, 33, 39) : Colors.White;
            RequiredBrush.Color = dark ? Color.FromRgb(255, 107, 107) : Color.FromRgb(214, 48, 49);
            LinkBrush.Color = dark ? Color.FromRgb(120, 170, 255) : Color.FromRgb(0, 102, 204);
        }

        /// <summary>
        /// Wandelt eine helle Pastell-Hintergrundfarbe für den dunklen Modus in eine dunkle,
        /// leicht eingefärbte Fläche um. Im hellen Modus bleibt die Farbe unverändert.
        /// </summary>
        public static Color Tint(Color pastel, double strength = 16)
        {
            if (!IsDark) return pastel;
            if ((0.299 * pastel.R + 0.587 * pastel.G + 0.114 * pastel.B) / 255 < 0.5) return pastel;
            Color surface = SurfaceColor;
            int maxInk = Math.Max(255 - pastel.R, Math.Max(255 - pastel.G, 255 - pastel.B));
            double[] hue = { maxInk - (255 - pastel.R), maxInk - (255 - pastel.G), maxInk - (255 - pastel.B) };
            double max = hue.Max();
            if (max <= 0) return surface;
            double k = strength / max;
            byte Ch(byte s, double h) => (byte)Math.Clamp(s + h * k, 0, 255);
            return Color.FromRgb(Ch(surface.R, hue[0]), Ch(surface.G, hue[1]), Ch(surface.B, hue[2]));
        }

        public static IBrush TintBrush(Color pastel, double strength = 16) => new SolidColorBrush(Tint(pastel, strength));

        /// <summary>Blendet den roten Stern einer mit <see cref="RequiredLabel"/> erzeugten Beschriftung ein oder aus.</summary>
        public static void SetRequired(TextBlock label, bool required)
        {
            if (label.Inlines is { Count: 2 } inlines && inlines[1] is Avalonia.Controls.Documents.Run star)
            {
                star.Text = required ? " *" : "";
                ToolTip.SetTip(label, required ? "Pflichtfeld" : null);
            }
        }

        /// <summary>Beschriftung eines Pflichtfelds mit rotem Stern.</summary>
        public static TextBlock RequiredLabel(string text)
        {
            TextBlock block = Text();
            block.Inlines = new Avalonia.Controls.Documents.InlineCollection
            {
                new Avalonia.Controls.Documents.Run(text),
                new Avalonia.Controls.Documents.Run(" *") { Foreground = RequiredBrush, FontWeight = FontWeight.Bold }
            };
            ToolTip.SetTip(block, "Pflichtfeld");
            return block;
        }

        public static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
        public static IBrush Brush(Color color) => new SolidColorBrush(color);

        public static void AddAppStyles(Styles styles)
        {
            styles.Add(new Style(x => x.OfType<Avalonia.Controls.Button>())
            {
                Setters =
                {
                    new Setter(Avalonia.Controls.Button.HorizontalContentAlignmentProperty, HorizontalAlignment.Center),
                    new Setter(Avalonia.Controls.Button.VerticalContentAlignmentProperty, VerticalAlignment.Center),
                    new Setter(Avalonia.Controls.Button.PaddingProperty, new Thickness(10, 4))
                }
            });
            styles.Add(new Style(x => x.OfType<Avalonia.Controls.Button>().Class("tile"))
            {
                Setters =
                {
                    new Setter(Avalonia.Controls.Button.BackgroundProperty, White),
                    new Setter(Avalonia.Controls.Button.BorderBrushProperty, LightBorder),
                    new Setter(Avalonia.Controls.Button.BorderThicknessProperty, new Thickness(1)),
                    new Setter(Avalonia.Controls.Button.CornerRadiusProperty, new CornerRadius(10)),
                    new Setter(Avalonia.Controls.Button.HorizontalAlignmentProperty, HorizontalAlignment.Stretch),
                    new Setter(Avalonia.Controls.Button.VerticalAlignmentProperty, VerticalAlignment.Stretch)
                }
            });
            styles.Add(new Style(x => x.OfType<Avalonia.Controls.Button>().Class("tile").Class("selected"))
            {
                Setters =
                {
                    new Setter(Avalonia.Controls.Button.BackgroundProperty, AccentSoftBrush),
                    new Setter(Avalonia.Controls.Button.BorderBrushProperty, AccentBrush),
                    new Setter(Avalonia.Controls.Button.FontWeightProperty, FontWeight.Bold)
                }
            });
            styles.Add(new Style(x => x.OfType<TextBox>().Class("multi"))
            {
                Setters =
                {
                    new Setter(TextBox.AcceptsReturnProperty, true),
                    new Setter(TextBox.TextWrappingProperty, TextWrapping.Wrap),
                    new Setter(TextBox.VerticalContentAlignmentProperty, VerticalAlignment.Top)
                }
            });
            styles.Add(new Style(x => x.OfType<Avalonia.Controls.DataGrid>())
            {
                Setters =
                {
                    new Setter(Avalonia.Controls.DataGrid.GridLinesVisibilityProperty, DataGridGridLinesVisibility.Horizontal),
                    new Setter(Avalonia.Controls.DataGrid.HorizontalGridLinesBrushProperty, BorderGray),
                    new Setter(Avalonia.Controls.DataGrid.BackgroundProperty, White),
                    new Setter(Avalonia.Controls.DataGrid.CornerRadiusProperty, new CornerRadius(8)),
                    new Setter(Avalonia.Controls.DataGrid.BorderThicknessProperty, new Thickness(1)),
                    new Setter(Avalonia.Controls.DataGrid.BorderBrushProperty, BorderGray),
                    new Setter(Avalonia.Controls.DataGrid.CanUserResizeColumnsProperty, true)
                }
            });
            styles.Add(new Style(x => x.OfType<Window>())
            {
                Setters =
                {
                    new Setter(Window.BackgroundProperty, WindowBackground),
                    new Setter(Window.ForegroundProperty, TextBrush)
                }
            });
            styles.Add(new Style(x => x.OfType<Avalonia.Controls.Button>())
            {
                Setters = { new Setter(Avalonia.Controls.Button.CornerRadiusProperty, new CornerRadius(6)) }
            });
            styles.Add(new Style(x => x.OfType<Avalonia.Controls.Button>().Class("accent"))
            {
                Setters =
                {
                    new Setter(Avalonia.Controls.Button.BackgroundProperty, AccentBrush),
                    new Setter(Avalonia.Controls.Button.ForegroundProperty, Brushes.White)
                }
            });
            styles.Add(new Style(x => x.OfType<Avalonia.Controls.Button>().Class("flat"))
            {
                Setters =
                {
                    new Setter(Avalonia.Controls.Button.BackgroundProperty, Brushes.Transparent),
                    new Setter(Avalonia.Controls.Button.BorderThicknessProperty, new Thickness(0))
                }
            });
            styles.Add(new Style(x => x.OfType<TextBox>())
            {
                Setters = { new Setter(TextBox.CornerRadiusProperty, new CornerRadius(6)) }
            });
            styles.Add(new Style(x => x.OfType<ComboBox>())
            {
                Setters = { new Setter(ComboBox.CornerRadiusProperty, new CornerRadius(6)) }
            });
            styles.Add(new Style(x => x.OfType<TabItem>())
            {
                Setters =
                {
                    new Setter(TabItem.FontSizeProperty, 15.0),
                    new Setter(TabItem.MinHeightProperty, 40.0),
                    new Setter(TabItem.PaddingProperty, new Thickness(14, 0))
                }
            });
            styles.Add(new Style(x => x.OfType<Avalonia.Controls.Border>().Class("calendar-day"))
            {
                Setters = { new Setter(Avalonia.Controls.Border.CornerRadiusProperty, new CornerRadius(6)) }
            });
            styles.Add(new Style(x => x.OfType<Avalonia.Controls.Border>().Class("calendar-day").Class(":pointerover"))
            {
                Setters = { new Setter(Avalonia.Controls.Border.BorderBrushProperty, AccentBrush) }
            });
        }

        public static Avalonia.Controls.Grid Grid(string rows = "*", string columns = "*")
        {
            return new Avalonia.Controls.Grid
            {
                RowDefinitions = new RowDefinitions(rows),
                ColumnDefinitions = new ColumnDefinitions(columns)
            };
        }

        public static T Add<T>(this Avalonia.Controls.Grid grid, T control, int row = 0, int column = 0, int rowSpan = 1, int columnSpan = 1)
            where T : Control
        {
            Avalonia.Controls.Grid.SetRow(control, row);
            Avalonia.Controls.Grid.SetColumn(control, column);
            if (rowSpan > 1) Avalonia.Controls.Grid.SetRowSpan(control, rowSpan);
            if (columnSpan > 1) Avalonia.Controls.Grid.SetColumnSpan(control, columnSpan);
            grid.Children.Add(control);
            return control;
        }

        public static TextBlock Text(string text = "", double size = 0, bool bold = false, IBrush? foreground = null,
            bool wrap = true, bool ellipsis = false)
        {
            TextBlock block = new()
            {
                Text = text,
                TextWrapping = wrap && !ellipsis ? TextWrapping.Wrap : TextWrapping.NoWrap,
                TextTrimming = ellipsis ? TextTrimming.CharacterEllipsis : TextTrimming.None,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (size > 0) block.FontSize = size;
            if (bold) block.FontWeight = FontWeight.Bold;
            if (foreground != null) block.Foreground = foreground;
            return block;
        }

        public static Avalonia.Controls.Button Button(string text, double width = double.NaN, double height = 32, EventHandler<Avalonia.Interactivity.RoutedEventArgs>? click = null)
        {
            Avalonia.Controls.Button button = new() { Content = text, Width = width, Height = height, VerticalAlignment = VerticalAlignment.Center };
            if (click != null) button.Click += click;
            return button;
        }

        public static Avalonia.Controls.Button Tile(string text)
        {
            Avalonia.Controls.Button button = new()
            {
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                Tag = text
            };
            button.Classes.Add("tile");
            return button;
        }

        public static void SetTileSelected(Avalonia.Controls.Button button, bool selected) => button.Classes.Set("selected", selected);

        public static string GetTileText(Avalonia.Controls.Button button) => button.Tag as string ?? button.Content?.ToString() ?? "";

        public static TextBox MultiLineBox(bool readOnly = false)
        {
            TextBox box = new() { IsReadOnly = readOnly };
            box.Classes.Add("multi");
            ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
            return box;
        }

        /// <summary>Entspricht TaskWorkFormBase.CreateTaskCard.</summary>
        public static Control TaskCard(string title, Color accentColor, Control content, bool emphasized = false, Color? surfaceColor = null)
        {
            Avalonia.Controls.Grid body = Grid("40,*");
            body.Margin = new Thickness(14, 0, 14, 14);
            body.Add(Text(title, bold: true, wrap: false, ellipsis: true));
            content.HorizontalAlignment = HorizontalAlignment.Stretch;
            content.VerticalAlignment = VerticalAlignment.Stretch;
            body.Add(content, 1);
            return TaskSurface(accentColor, surfaceColor ?? (emphasized ? Color.FromRgb(248, 251, 255) : Colors.White), body);
        }

        /// <summary>Entspricht TaskWorkFormBase.CreateTaskSurface: Rahmen, Farbbalken links, Inhalt.</summary>
        public static Control TaskSurface(Color accentColor, Color surfaceColor, Control content)
        {
            Avalonia.Controls.Grid shell = Grid("*", "6,*");
            shell.Add(new Avalonia.Controls.Border { Background = Brush(accentColor) });
            shell.Add(content, 0, 1);
            return new Avalonia.Controls.Border
            {
                Background = Brush(Tint(surfaceColor)),
                BorderBrush = BorderGray,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                Child = shell
            };
        }

        public static Control TaskNavigationCard(Avalonia.Controls.Button previous, TextBlock position, Avalonia.Controls.Button random, Avalonia.Controls.Button next, bool wide,
            Color accentColor, Color surfaceColor)
        {
            Avalonia.Controls.Grid layout = Grid("*", $"{(wide ? 120 : 86)},*,{(wide ? 130 : 140)},{(wide ? 120 : 86)}");
            layout.Margin = new Thickness(18, 8);
            foreach (Avalonia.Controls.Button button in new[] { previous, random, next })
            {
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.VerticalAlignment = VerticalAlignment.Stretch;
                button.Height = double.NaN;
            }
            previous.Margin = new Thickness(0, 0, TaskSectionGap, 0);
            random.Margin = new Thickness(0, 0, TaskSectionGap, 0);
            position.HorizontalAlignment = HorizontalAlignment.Center;
            layout.Add(previous);
            layout.Add(position, 0, 1);
            layout.Add(random, 0, 2);
            layout.Add(next, 0, 3);
            Control card = TaskSurface(accentColor, surfaceColor, layout);
            card.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            return card;
        }

        public static void AddTaskTile(Avalonia.Controls.Grid layout, Control tile, int column, int row, int columnSpan = 1)
        {
            const double gap = 8;
            tile.Margin = new Thickness(0, 0, column + columnSpan == layout.ColumnDefinitions.Count ? 0 : gap,
                row + 1 == layout.RowDefinitions.Count ? 0 : gap);
            layout.Add(tile, row, column, 1, columnSpan);
        }

        public static string FormatEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? "-" : value;

        public static Color ReadableTextColor(Color background)
        {
            double luminance = (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) / 255;
            return luminance < 0.55 ? Colors.White : Color.FromRgb(28, 31, 36);
        }

        public static StackPanel Row(double spacing = 8, params Control[] children)
        {
            StackPanel panel = new() { Orientation = Orientation.Horizontal, Spacing = spacing };
            panel.Children.AddRange(children);
            return panel;
        }

        public static Avalonia.Controls.DataGrid DataGrid(bool readOnly = true)
        {
            return new Avalonia.Controls.DataGrid
            {
                IsReadOnly = readOnly,
                AutoGenerateColumns = false,
                SelectionMode = DataGridSelectionMode.Single,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                CanUserReorderColumns = true,
                CanUserSortColumns = true
            };
        }

        public static DataGridTextColumn Column(string header, string binding, double width = double.NaN)
        {
            return new DataGridTextColumn
            {
                Header = header,
                Binding = new Avalonia.Data.Binding(binding),
                Width = double.IsNaN(width) ? DataGridLength.Auto : new DataGridLength(width),
                IsReadOnly = true
            };
        }

        public static DataGridTextColumn FillColumn(string header, string binding, double weight = 1, double minWidth = 60)
        {
            return new DataGridTextColumn
            {
                Header = header,
                Binding = new Avalonia.Data.Binding(binding),
                Width = new DataGridLength(weight, DataGridLengthUnitType.Star),
                MinWidth = minWidth,
                IsReadOnly = true
            };
        }
    }
}
