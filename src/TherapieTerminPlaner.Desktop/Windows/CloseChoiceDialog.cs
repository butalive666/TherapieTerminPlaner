using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    /// <summary>Abfrage beim Schließen: im Hintergrund weiterlaufen oder komplett beenden.</summary>
    internal static class CloseChoiceDialog
    {
        /// <returns>"Hintergrund", "Beenden" oder "Abbrechen" und ob die Auswahl gemerkt werden soll.</returns>
        public static async Task<(string Choice, bool Remember)> ShowAsync(Window owner)
        {
            string choice = "Abbrechen";
            Window window = new()
            {
                Title = "Programm schließen",
                SizeToContent = SizeToContent.WidthAndHeight,
                CanResize = false,
                MinWidth = 420,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false
            };

            CheckBox remember = new() { Content = "Auswahl merken (änderbar unter Einstellungen → Darstellung)" };
            Button background = new() { Content = "Im Hintergrund weiterlaufen", MinWidth = 120, IsDefault = true, Classes = { "accent" } };
            Button exit = new() { Content = "Beenden", MinWidth = 90 };
            Button cancel = new() { Content = "Abbrechen", MinWidth = 90, IsCancel = true };
            background.Click += (_, _) => { choice = "Hintergrund"; window.Close(); };
            exit.Click += (_, _) => { choice = "Beenden"; window.Close(); };
            cancel.Click += (_, _) => window.Close();
            window.KeyDown += (_, e) => { if (e.Key == Key.Escape) window.Close(); };

            StackPanel buttons = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(background);
            buttons.Children.Add(exit);
            buttons.Children.Add(cancel);

            StackPanel content = new() { Spacing = 14, Margin = new Thickness(22), MaxWidth = 560 };
            content.Children.Add(new TextBlock { Text = "Soll TherapieTerminPlaner im Hintergrund weiterlaufen oder komplett beendet werden?", FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap });
            content.Children.Add(new TextBlock
            {
                Text = OperatingSystem.IsLinux()
                    ? "Im Hintergrund wird das Fenster minimiert, Mailabruf und Postausgang laufen weiter."
                    : "Im Hintergrund laufen Mailabruf und Postausgang weiter. Über das Symbol im Infobereich der Taskleiste öffnest du das Programm wieder oder beendest es.",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Ui.GrayText
            });
            content.Children.Add(remember);
            content.Children.Add(buttons);
            window.Content = content;
            window.Opened += (_, _) => background.Focus();

            await window.ShowDialog(owner);
            return (choice, remember.IsChecked == true && choice != "Abbrechen");
        }
    }
}
