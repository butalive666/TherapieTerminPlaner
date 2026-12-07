using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    /// <summary>Kleiner Ladebildschirm mit Logo beim Programmstart.</summary>
    internal sealed class SplashWindow : Window
    {
        public SplashWindow()
        {
            Title = "TherapieTerminPlaner";
            Width = 420;
            Height = 300;
            CanResize = false;
            SystemDecorations = SystemDecorations.None;
            ExtendClientAreaToDecorationsHint = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };

            Image logo = new() { Source = WindowChrome.Logo, Width = 96, Height = 96, HorizontalAlignment = HorizontalAlignment.Center };
            RenderOptions.SetBitmapInterpolationMode(logo, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);

            StackPanel stack = new() { Spacing = 10, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(logo);
            stack.Children.Add(new TextBlock
            {
                Text = "TherapieTerminPlaner", FontSize = 22, FontWeight = FontWeight.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, Foreground = Ui.TextBrush, Margin = new Thickness(0, 6, 0, 0)
            });
            stack.Children.Add(new TextBlock
            {
                Text = "Therapieplätze finden, Termine im Blick behalten",
                FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Ui.GrayText
            });
            stack.Children.Add(new ProgressBar { IsIndeterminate = true, Width = 180, Height = 4, MinHeight = 4, Margin = new Thickness(0, 14, 0, 0) });

            Content = new Border
            {
                Background = Ui.White,
                BorderBrush = Ui.BorderGray,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Child = stack
            };
        }
    }
}
