using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace TherapieTerminPlaner
{
    internal enum DialogIcon { None, Information, Warning, Error, Question }

    internal enum DialogButtons { Ok, YesNo, OkCancel, YesNoCancel }

    internal enum DialogResult { None, Ok, Cancel, Yes, No, Retry }

    /// <summary>Plattformübergreifender Ersatz für MessageBox, Datei- und Ordnerdialoge.</summary>
    internal static class Dialogs
    {
        public static Window? MainWindow =>
            (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

        public static Window? ActiveWindow =>
            (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows
                .LastOrDefault(window => window.IsActive && window.IsVisible) ?? MainWindow;

        public static Window? OwnerOf(Visual? visual) =>
            (visual == null ? null : TopLevel.GetTopLevel(visual) as Window) ?? MainWindow;

        public static Task ShowAsync(Visual? owner, string text, string title, DialogIcon icon = DialogIcon.Information) =>
            ShowAsync(owner, text, title, icon, DialogButtons.Ok);

        public static async Task<DialogResult> ShowAsync(Visual? owner, string text, string title, DialogIcon icon,
            DialogButtons buttons, bool defaultSecond = false)
        {
            Window window = CreateMessageWindow(text, title, icon, buttons, defaultSecond);
            Window? parent = OwnerOf(owner);
            if (parent == null || !parent.IsVisible)
            {
                TaskCompletionSource<DialogResult> completion = new();
                window.Closed += (_, _) => completion.TrySetResult(window.Tag as DialogResult? ?? DialogResult.Cancel);
                window.Show();
                return await completion.Task;
            }

            await window.ShowDialog(parent);
            return window.Tag as DialogResult? ?? (buttons == DialogButtons.Ok ? DialogResult.Ok : DialogResult.Cancel);
        }

        public static async Task<bool> ConfirmAsync(Visual? owner, string text, string title, DialogIcon icon = DialogIcon.Question,
            bool defaultNo = true) =>
            await ShowAsync(owner, text, title, icon, DialogButtons.YesNo, defaultNo) == DialogResult.Yes;

        public static Window CreateMessageWindow(string text, string title, DialogIcon icon, DialogButtons buttons, bool defaultSecond = false)
        {
            Window window = new()
            {
                Title = title,
                SizeToContent = SizeToContent.WidthAndHeight,
                MaxWidth = 720,
                MinWidth = 360,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false
            };

            (string symbol, Color color) = icon switch
            {
                DialogIcon.Information => ("i", Color.FromRgb(48, 112, 190)),
                DialogIcon.Warning => ("!", Color.FromRgb(214, 150, 20)),
                DialogIcon.Error => ("×", Color.FromRgb(196, 43, 28)),
                DialogIcon.Question => ("?", Color.FromRgb(48, 112, 190)),
                _ => ("", Colors.Transparent)
            };

            Grid content = Ui.Grid("*,Auto", "Auto,*");
            content.Margin = new Thickness(20);
            if (icon != DialogIcon.None)
            {
                content.Add(new Border
                {
                    Width = 36,
                    Height = 36,
                    CornerRadius = new CornerRadius(18),
                    Background = new SolidColorBrush(color),
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, 0, 16, 0),
                    Child = new TextBlock
                    {
                        Text = symbol, Foreground = Brushes.White, FontWeight = FontWeight.Bold, FontSize = 20,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    }
                });
            }

            content.Add(new ScrollViewer
            {
                MaxHeight = 520,
                Content = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 600 }
            }, 0, 1);

            StackPanel buttonRow = new()
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };

            (string Text, DialogResult Result)[] definitions = buttons switch
            {
                DialogButtons.YesNo => new[] { ("Ja", DialogResult.Yes), ("Nein", DialogResult.No) },
                DialogButtons.OkCancel => new[] { ("OK", DialogResult.Ok), ("Abbrechen", DialogResult.Cancel) },
                DialogButtons.YesNoCancel => new[] { ("Ja", DialogResult.Yes), ("Nein", DialogResult.No), ("Abbrechen", DialogResult.Cancel) },
                _ => new[] { ("OK", DialogResult.Ok) }
            };

            for (int index = 0; index < definitions.Length; index++)
            {
                (string label, DialogResult result) = definitions[index];
                Button button = new() { Content = label, MinWidth = 90 };
                button.Click += (_, _) =>
                {
                    window.Tag = result;
                    window.Close();
                };
                if (index == (defaultSecond && definitions.Length > 1 ? 1 : 0))
                {
                    button.IsDefault = true;
                    window.Opened += (_, _) => button.Focus();
                }
                buttonRow.Children.Add(button);
            }

            content.Add(buttonRow, 1, 0, 1, 2);
            window.Content = content;
            window.KeyDown += (_, args) =>
            {
                if (args.Key == Key.Escape)
                {
                    window.Tag = buttons is DialogButtons.Ok ? DialogResult.Ok : DialogResult.Cancel;
                    window.Close();
                }
            };
            return window;
        }

        public static async Task<string?> PromptAsync(Visual? owner, string text, string title, string initialValue = "")
        {
            Window window = new()
            {
                Title = title,
                Width = 460,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false
            };
            TextBox input = new() { Text = initialValue };
            string? value = null;
            Button ok = new() { Content = "OK", MinWidth = 90, IsDefault = true };
            Button cancel = new() { Content = "Abbrechen", MinWidth = 90, IsCancel = true };
            ok.Click += (_, _) => { value = input.Text ?? ""; window.Close(); };
            cancel.Click += (_, _) => window.Close();
            StackPanel panel = new() { Margin = new Thickness(20), Spacing = 10 };
            panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(input);
            panel.Children.Add(Ui.Row(8, ok, cancel));
            ((StackPanel)panel.Children[^1]).HorizontalAlignment = HorizontalAlignment.Right;
            window.Content = panel;
            window.Opened += (_, _) => input.Focus();
            Window? parent = OwnerOf(owner);
            if (parent != null) await window.ShowDialog(parent);
            return value;
        }

        public static FilePickerFileType Csv { get; } = new("CSV-Dateien") { Patterns = new[] { "*.csv" } };
        public static FilePickerFileType AllFiles { get; } = new("Alle Dateien") { Patterns = new[] { "*" } };

        public static FilePickerFileType AttachmentFiles { get; } = new("Dokumente und Bilder")
        {
            Patterns = new[]
            {
                "*.pdf", "*.doc", "*.docx", "*.odt", "*.rtf", "*.txt", "*.csv", "*.xls", "*.xlsx", "*.ods", "*.ppt", "*.pptx",
                "*.jpg", "*.jpeg", "*.png", "*.gif", "*.bmp", "*.tif", "*.tiff"
            }
        };

        public static async Task<List<string>> OpenFilesAsync(Visual? owner, string title, bool multiple,
            string? startFolder = null, params FilePickerFileType[] types)
        {
            Window? parent = OwnerOf(owner);
            if (parent == null) return new();
            FilePickerOpenOptions options = new()
            {
                Title = title,
                AllowMultiple = multiple,
                FileTypeFilter = types.Length == 0 ? null : types
            };
            if (!string.IsNullOrWhiteSpace(startFolder) && Directory.Exists(startFolder))
            {
                options.SuggestedStartLocation = await parent.StorageProvider.TryGetFolderFromPathAsync(startFolder);
            }

            IReadOnlyList<IStorageFile> files = await parent.StorageProvider.OpenFilePickerAsync(options);
            return files.Select(file => file.TryGetLocalPath()).Where(path => !string.IsNullOrWhiteSpace(path)).Select(path => path!).ToList();
        }

        public static async Task<string?> SaveFileAsync(Visual? owner, string title, string suggestedName, params FilePickerFileType[] types)
        {
            Window? parent = OwnerOf(owner);
            if (parent == null) return null;
            IStorageFile? file = await parent.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = title,
                SuggestedFileName = suggestedName,
                FileTypeChoices = types.Length == 0 ? null : types,
                ShowOverwritePrompt = true
            });
            return file?.TryGetLocalPath();
        }

        public static async Task<string?> PickFolderAsync(Visual? owner, string title, string? startFolder = null)
        {
            Window? parent = OwnerOf(owner);
            if (parent == null) return null;
            FolderPickerOpenOptions options = new() { Title = title };
            if (!string.IsNullOrWhiteSpace(startFolder) && Directory.Exists(startFolder))
            {
                options.SuggestedStartLocation = await parent.StorageProvider.TryGetFolderFromPathAsync(startFolder);
            }

            IReadOnlyList<IStorageFolder> folders = await parent.StorageProvider.OpenFolderPickerAsync(options);
            return folders.FirstOrDefault()?.TryGetLocalPath();
        }

        /// <summary>Öffnet eine Datei, einen Ordner oder eine Adresse mit dem Standardprogramm des Systems.</summary>
        public static void OpenWithSystem(string target)
        {
            if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true })?.Dispose();
                return;
            }

            string opener = OperatingSystem.IsMacOS() ? "open" : "xdg-open";
            ProcessStartInfo info = new(opener) { UseShellExecute = false };
            info.ArgumentList.Add(target);
            Process.Start(info)?.Dispose();
        }

        public static async Task CopyToClipboardAsync(Visual? owner, string text)
        {
            if (OwnerOf(owner)?.Clipboard is { } clipboard)
            {
                await clipboard.SetTextAsync(text);
            }
        }
    }
}
