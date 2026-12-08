using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    /// <summary>Kleines Infofenster mit Logo, Name, Version und Projektlink.</summary>
    internal sealed class AboutWindow : Window
    {
        public AboutWindow()
        {
            Title = "Über " + AppInfo.Name;
            SizeToContent = SizeToContent.WidthAndHeight;
            CanResize = false;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            StackPanel content = new() { Spacing = 6, Margin = new Thickness(36, 28), MinWidth = 340, HorizontalAlignment = HorizontalAlignment.Center };
            content.Children.Add(new Image { Source = WindowChrome.Logo, Width = 96, Height = 96, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) });
            content.Children.Add(Centered(new TextBlock { Text = AppInfo.Name, FontSize = 22, FontWeight = FontWeight.SemiBold }));
            content.Children.Add(Centered(new TextBlock { Text = "Version " + AppInfo.Version, Foreground = Ui.GrayText }));
            content.Children.Add(Centered(new TextBlock { Text = "Dieses Projekt ist komplett Open-Source.", Margin = new Thickness(0, 14, 0, 0) }));
            content.Children.Add(Centered(new TextBlock { Text = "Made by " + AppInfo.Authors }));

            TextBlock link = new()
            {
                Text = AppInfo.RepositoryUrl,
                Foreground = Ui.LinkBrush,
                TextDecorations = TextDecorations.Underline,
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            link.PointerPressed += (_, _) => Dialogs.OpenWithSystem(AppInfo.RepositoryUrl);
            content.Children.Add(Centered(link));

            Button close = new() { Content = "Schließen", MinWidth = 100, IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };
            close.Click += (_, _) => Close();
            content.Children.Add(close);
            Content = content;
        }

        private static TextBlock Centered(TextBlock block)
        {
            block.HorizontalAlignment = HorizontalAlignment.Center;
            block.TextAlignment = TextAlignment.Center;
            return block;
        }
    }
}
