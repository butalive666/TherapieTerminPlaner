using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    public sealed class DocumentFileRow
    {
        internal DocumentFileRow(DocumentFile file) => File = file;
        internal DocumentFile File { get; }
        public string Name => File.Name;
        public string Path => File.Path;

        public string Size => File.Bytes == DocumentSelectionWindow.UnavailableSize ? "–" :
            File.Bytes >= 1_000_000 ? $"{File.Bytes / 1_000_000m:0.##} MB" :
            File.Bytes >= 1000 ? $"{File.Bytes / 1000m:0.##} kB" : $"{File.Bytes} B";
    }

    /// <summary>Dateiauswahl für Unterlagen, Ansicht empfangener Dateien und Postversand (DocumentSelectionForm).</summary>
    internal sealed class DocumentSelectionWindow : TaskWorkWindowBase
    {
        internal const long UnavailableSize = -1;
        private readonly DataGrid _files = Ui.DataGrid();
        private readonly TextBlock _empty = new()
        {
            Text = "Keine Dateien ausgewählt", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        private readonly List<DocumentFile> _selection;
        private readonly NumericUpDown _days = new() { Minimum = 0, Maximum = 365, Width = 120, FormatString = "0", Increment = 1 };
        private readonly bool _allowRemoval;
        private bool _receivedFiles;

        internal IReadOnlyList<DocumentFile> Files => _selection;
        internal int Days => (int)(_days.Value ?? 0);
        internal bool ExportCalendar { get; private set; }

        private Control FileCard { get; }

        private DocumentSelectionWindow(string title, Color accent, IEnumerable<DocumentFile> files, bool allowRemoval = true) : base(title)
        {
            MinWidth = 0;
            MinHeight = 0;
            CanResize = true;
            _allowRemoval = allowRemoval;
            _selection = files.ToList();
            _files.CanUserSortColumns = false;
            _files.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Dateiname",
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                MinWidth = 75,
                CellTemplate = new FuncDataTemplate<DocumentFileRow>((row, _) => new TextBlock
                {
                    Text = row?.Name, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 3),
                    [ToolTip.TipProperty] = row?.Path
                })
            });
            _files.Columns.Add(Ui.Column("Größe", nameof(DocumentFileRow.Size), 79));
            if (allowRemoval)
            {
                _files.Columns.Add(new DataGridTemplateColumn
                {
                    Header = "",
                    Width = new DataGridLength(95),
                    CellTemplate = new FuncDataTemplate<DocumentFileRow>((row, _) =>
                    {
                        Button remove = new() { Content = "Entfernen", Margin = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Stretch };
                        remove.Click += (_, _) =>
                        {
                            if (row == null) return;
                            _selection.Remove(row.File);
                            RefreshFiles();
                        };
                        return remove;
                    })
                });
            }

            Panel fileArea = new();
            fileArea.Children.Add(_files);
            fileArea.Children.Add(_empty);
            FileCard = CreateTaskCard(allowRemoval ? "Ausgewählte Dateien" : "Empfangene Dateien", accent, fileArea, emphasized: true);
            _files.DoubleTapped += async (_, _) =>
            {
                if (_files.SelectedItem is DocumentFileRow row) await OpenSelectedFileAsync(row.File, _receivedFiles);
            };
            RefreshFiles();
        }

        /// <summary>Unterlagen zusammenstellen.</summary>
        internal static DocumentSelectionWindow ForComposition(Color accent, IEnumerable<DocumentFile> files, AppSettings settings)
        {
            DocumentSelectionWindow window = new("Unterlagen zusammenstellen", accent, files);
            window._receivedFiles = false;
            Grid layout = Ui.Grid("72,*");
            Button add = new()
            {
                Content = "Datei/en hinzufügen", FontSize = 16, FontWeight = FontWeight.Bold,
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(0, 0, 0, TaskSectionGap)
            };
            add.Click += async (_, _) => await window.AddFilesAsync(settings);
            layout.Add(add);
            layout.Add(window.FileCard, 1);
            window.ContentPanel.Children.Add(layout);

            Button done = new() { Content = "Dateien ausgewählt", IsDefault = true };
            done.Click += (_, _) => window.Close(DialogResult.Ok);
            window.CloseButton.IsVisible = false;
            window.AddBottomActionButton(done);
            return window;
        }

        internal static DocumentSelectionWindow ForComposition(Color accent, IEnumerable<string> paths, AppSettings settings) =>
            ForComposition(accent, paths.Select(ReadSelectedFile), settings);

        /// <summary>Empfangene Dateien einer Praxis.</summary>
        internal static DocumentSelectionWindow ForPracticeFiles(Color accent, string practiceName, IEnumerable<string> paths)
        {
            DocumentSelectionWindow window = new("Dateien der Praxis", accent, paths.Select(ReadSelectedFile), allowRemoval: false);
            window.HeaderLabel.Text = practiceName;
            window._empty.Text = "Keine empfangenen Dateien gespeichert";
            window._receivedFiles = true;
            window.ContentPanel.Children.Add(window.FileCard);
            window.CloseButton.IsCancel = true;
            return window;
        }

        /// <summary>Per Post senden: Empfängeradresse und Vorlauf.</summary>
        internal static DocumentSelectionWindow ForPostal(Color accent, IEnumerable<DocumentFile> files, string address, int days, bool exportCalendar)
        {
            DocumentSelectionWindow window = new("Per Post senden", accent, files);
            window._days.Value = days;
            Grid layout = Ui.Grid("*,287");
            window.FileCard.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            layout.Add(window.FileCard);

            Grid reminder = Ui.Grid("*,34,28,36,47");
            TextBox addressBox = Ui.MultiLineBox(readOnly: true);
            addressBox.Text = address;
            reminder.Add(addressBox);
            StackPanel leadTime = Ui.Row(8, Ui.Text("Vorlauf (Kalendertage)", wrap: false), window._days);
            leadTime.Margin = new Thickness(0, 4, 0, 0);
            reminder.Add(leadTime, 1);
            TextBlock date = Ui.Text(wrap: false);
            void ShowDate() => date.Text = $"Erinnerung am {DateTime.Today.AddDays(window.Days):dd.MM.yyyy}";
            window._days.ValueChanged += (_, _) => ShowDate();
            ShowDate();
            reminder.Add(date, 2);
            CheckBox calendar = new() { Content = "Kalendereintrag und Checkliste per Mail senden", IsChecked = exportCalendar };
            reminder.Add(calendar, 3);
            Button prepare = new()
            {
                Content = "Postversand bestätigen",
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(0, 6, 0, 0)
            };
            prepare.Click += (_, _) =>
            {
                window.ExportCalendar = calendar.IsChecked == true;
                window.Close(DialogResult.Ok);
            };
            reminder.Add(prepare, 4);
            layout.Add(CreateTaskCard("Empfängeradresse und Erinnerung", accent, reminder), 1);
            window.ContentPanel.Children.Add(layout);
            window.CloseButton.IsCancel = true;
            return window;
        }

        private async Task AddFilesAsync(AppSettings settings)
        {
            List<string> paths = await Dialogs.OpenFilesAsync(this, "Unterlagen auswählen", true,
                settings.Workflow.DefaultAttachmentFolderPath, Dialogs.AllFiles);
            if (paths.Count == 0) return;

            long limit = DocumentDispatchMail.SizeLimitBytes(settings.Mail);
            List<string> oversized = new();
            List<string> unreadable = new();
            foreach (string path in paths)
            {
                if (_selection.Any(file => string.Equals(file.Path, path, StringComparison.OrdinalIgnoreCase))) continue;
                try
                {
                    DocumentFile file = DocumentFile.Read(path);
                    _selection.Add(file);
                    if (file.Bytes > limit) oversized.Add(file.Name);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    unreadable.Add($"{System.IO.Path.GetFileName(path)} – {error.Message}");
                }
            }

            RefreshFiles();
            if (oversized.Count > 0)
            {
                await Dialogs.ShowAsync(this,
                    $"Diese Dateien überschreiten bereits einzeln die eingestellte Mailgröße von {DocumentDispatchMail.SizeLimitMb(settings.Mail)} MB.\n\n" +
                    string.Join("\n", oversized), "Dateien zu groß für den Mailversand", DialogIcon.Warning);
            }
            if (unreadable.Count > 0)
            {
                await Dialogs.ShowAsync(this, string.Join("\n", unreadable), "Dateien nicht verfügbar", DialogIcon.Warning);
            }
        }

        private static DocumentFile ReadSelectedFile(string path)
        {
            try
            {
                return DocumentFile.Read(path);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return new DocumentFile(path, UnavailableSize, default);
            }
        }

        private async Task OpenSelectedFileAsync(DocumentFile file, bool receivedFile)
        {
            try
            {
                if (!System.IO.File.Exists(file.Path))
                {
                    throw new FileNotFoundException("Die Datei ist am ursprünglichen Speicherort nicht mehr verfügbar.", file.Path);
                }

                if (receivedFile) AttachmentPolicy.OpenAllowedFile(file.Path);
                else AttachmentPolicy.OpenWithDefaultApplication(file.Path);
            }
            catch (Exception error) when (error is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                await Dialogs.ShowAsync(this, $"„{file.Name}“ konnte nicht geöffnet werden.\n\n{error.Message}", "Datei öffnen", DialogIcon.Warning);
            }
        }

        private void RefreshFiles()
        {
            _files.ItemsSource = _selection.Select(file => new DocumentFileRow(file)).ToList();
            _empty.IsVisible = _selection.Count == 0;
            _files.IsVisible = _selection.Count > 0;
        }
    }
}
