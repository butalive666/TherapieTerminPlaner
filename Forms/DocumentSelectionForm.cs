using System.ComponentModel;

namespace TherapieTerminPlaner
{
    internal sealed class DocumentSelectionForm : TaskWorkFormBase
    {
        private const long UnavailableSize = -1;
        private readonly DataGridView _files = new()
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = SystemColors.Window,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders
        };
        private readonly Label _empty = new()
        {
            Dock = DockStyle.Fill, Text = "Keine Dateien ausgewählt", TextAlign = ContentAlignment.MiddleCenter
        };
        private readonly List<DocumentFile> _selection;
        private readonly NumericUpDown _days = new() { Minimum = 0, Maximum = 365, Width = 72 };
        private readonly CheckBox _calendarExport = new() { Text = "Kalenderexport mit Checkliste", Dock = DockStyle.Fill };

        internal IReadOnlyList<DocumentFile> Files => _selection;
        internal int Days => (int)_days.Value;
        internal bool ExportCalendar => _calendarExport.Checked;

        private DocumentSelectionForm(string title, Color accent, IEnumerable<DocumentFile> files, bool allowRemoval = true) : base(title)
        {
            MinimumSize = Size.Empty;
            MaximizeBox = false;
            MinimizeBox = false;
            _selection = files.ToList();
            _files.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Dateiname", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 75, SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle = new DataGridViewCellStyle { WrapMode = DataGridViewTriState.True }
            });
            _files.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Größe", Width = 79, SortMode = DataGridViewColumnSortMode.NotSortable
            });
            if (allowRemoval)
            {
                _files.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Width = 85 });
                _files.CellContentClick += (_, e) =>
                {
                    if (e.RowIndex >= 0 && e.ColumnIndex == 2 && _files.Rows[e.RowIndex].Tag is DocumentFile file)
                    {
                        _selection.Remove(file);
                        RefreshFiles();
                    }
                };
            }
            Panel fileArea = new();
            fileArea.Controls.Add(_files);
            fileArea.Controls.Add(_empty);
            FileCard = CreateTaskCard(allowRemoval ? "Ausgewählte Dateien" : "Empfangene Dateien", accent, fileArea, emphasized: true);
            RefreshFiles();
        }

        private Control FileCard { get; }

        internal DocumentSelectionForm(Color accent, IEnumerable<string> paths, AppSettings settings)
            : this(accent, paths.Select(ReadSelectedFile), settings)
        {
        }

        internal DocumentSelectionForm(Color accent, IEnumerable<DocumentFile> files, AppSettings settings)
            : this("Unterlagen zusammenstellen", accent, files)
        {
            EnableOpeningFiles(receivedFiles: false);
            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Button add = new()
            {
                Text = "Datei/en hinzufügen", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, TaskSectionGap),
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 12f, FontStyle.Bold)
            };
            add.Click += (_, _) => AddFiles(settings);
            layout.Controls.Add(add, 0, 0);
            layout.Controls.Add(FileCard, 0, 1);
            ContentPanel.Controls.Add(layout);

            Button done = new() { Text = "Dateien ausgewählt", AutoSize = true, DialogResult = DialogResult.OK };
            BottomActionPanel.Controls[0].Visible = false;
            AddBottomActionButton(done);
            AcceptButton = done;
        }

        internal DocumentSelectionForm(Color accent, string practiceName, IEnumerable<string> paths)
            : this("Dateien der Praxis", accent, paths.Select(ReadSelectedFile), allowRemoval: false)
        {
            HeaderLabel.Text = practiceName;
            HeaderLabel.AutoEllipsis = true;
            _empty.Text = "Keine empfangenen Dateien gespeichert";
            EnableOpeningFiles(receivedFiles: true);
            ContentPanel.Controls.Add(FileCard);
            CancelButton = (Button)BottomActionPanel.Controls[0];
        }

        internal DocumentSelectionForm(Color accent, IEnumerable<DocumentFile> files, string address, int days, bool exportCalendar)
            : this("Per Post senden", accent, files)
        {
            _days.Value = days;
            _calendarExport.Checked = exportCalendar;
            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 284));
            FileCard.Margin = new Padding(0, 0, 0, TaskSectionGap);
            layout.Controls.Add(FileCard, 0, 0);

            TableLayoutPanel reminder = new() { ColumnCount = 1, RowCount = 5 };
            reminder.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            reminder.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            reminder.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            reminder.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            reminder.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            TextBox addressBox = new()
            {
                Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
                Text = address, AccessibleName = "Empfängeradresse"
            };
            reminder.Controls.Add(addressBox, 0, 0);
            FlowLayoutPanel leadTime = new() { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            leadTime.Controls.Add(new Label { Text = "Vorlauf (Kalendertage)", AutoSize = true, Margin = new Padding(0, 7, 8, 0) });
            leadTime.Controls.Add(_days);
            reminder.Controls.Add(leadTime, 0, 1);
            Label date = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            void ShowDate() => date.Text = $"Postversand prüfen am {DateTime.Today.AddDays(Days):dd.MM.yyyy}";
            _days.ValueChanged += (_, _) => ShowDate();
            ShowDate();
            reminder.Controls.Add(date, 0, 2);
            reminder.Controls.Add(_calendarExport, 0, 3);
            Button confirm = new()
            {
                Text = "Postalisch versendet", Dock = DockStyle.Fill, DialogResult = DialogResult.OK
            };
            reminder.Controls.Add(confirm, 0, 4);
            layout.Controls.Add(CreateTaskCard("Empfängeradresse und Erinnerung", accent, reminder), 0, 1);
            ContentPanel.Controls.Add(layout);
            CancelButton = (Button)BottomActionPanel.Controls[0];
        }

        private void AddFiles(AppSettings settings)
        {
            using OpenFileDialog dialog = new()
            {
                Title = "Unterlagen auswählen",
                Filter = "Alle Dateien (*.*)|*.*",
                Multiselect = true,
                CheckFileExists = true,
                RestoreDirectory = true,
                InitialDirectory = Directory.Exists(settings.Workflow.DefaultAttachmentFolderPath)
                    ? settings.Workflow.DefaultAttachmentFolderPath : ""
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            long limit = DocumentDispatchMail.SizeLimitBytes(settings.Mail);
            List<string> oversized = new();
            List<string> unreadable = new();
            foreach (string path in dialog.FileNames)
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
                    unreadable.Add($"{Path.GetFileName(path)} – {error.Message}");
                }
            }
            RefreshFiles();
            if (oversized.Count > 0)
            {
                MessageBox.Show(this, $"Diese Dateien überschreiten bereits einzeln die eingestellte Mailgröße von {DocumentDispatchMail.SizeLimitMb(settings.Mail)} MB.\n\n" +
                    string.Join("\n", oversized),
                    "Dateien zu groß für den Mailversand", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            if (unreadable.Count > 0)
            {
                MessageBox.Show(this, string.Join("\n", unreadable), "Dateien nicht verfügbar",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

        private void EnableOpeningFiles(bool receivedFiles)
        {
            _files.AccessibleDescription = "Datei per Doppelklick in der Windows-Standardanwendung öffnen.";
            _files.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex is 0 or 1 && _files.Rows[e.RowIndex].Tag is DocumentFile file)
                {
                    OpenSelectedFile(file, receivedFiles);
                }
            };
        }

        private void OpenSelectedFile(DocumentFile file, bool receivedFile)
        {
            try
            {
                if (!File.Exists(file.Path))
                {
                    throw new FileNotFoundException("Die Datei ist am ursprünglichen Speicherort nicht mehr verfügbar.", file.Path);
                }

                if (receivedFile) AttachmentPolicy.OpenAllowedFile(file.Path);
                else AttachmentPolicy.OpenWithDefaultApplication(file.Path);
            }
            catch (Exception error) when (error is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                MessageBox.Show(this, $"„{file.Name}“ konnte nicht geöffnet werden.\n\n{error.Message}",
                    "Datei öffnen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RefreshFiles()
        {
            _files.Rows.Clear();
            foreach (DocumentFile file in _selection)
            {
                string size = file.Bytes == UnavailableSize ? "–" :
                    file.Bytes >= 1_000_000 ? $"{file.Bytes / 1_000_000m:0.##} MB" :
                    file.Bytes >= 1000 ? $"{file.Bytes / 1000m:0.##} kB" : $"{file.Bytes} B";
                int row = _files.Rows.Add(file.Name, size);
                if (_files.Columns.Count > 2) _files.Rows[row].Cells[2].Value = "Entfernen";
                _files.Rows[row].Tag = file;
                _files.Rows[row].Cells[0].ToolTipText = file.Path;
                _files.Rows[row].Cells[1].ToolTipText = file.Bytes == UnavailableSize ? "Dateigröße nicht verfügbar" : $"{file.Bytes:N0} Byte";
            }
            _empty.Visible = _selection.Count == 0;
            _files.Visible = _selection.Count > 0;
        }
    }
}
