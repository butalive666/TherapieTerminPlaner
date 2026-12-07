using System.ComponentModel;
using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace TherapieTerminPlaner
{
    public class RawDataControl : UserControl
    {
        private readonly PracticeDataStore _store = new();
        private readonly BindingList<PracticeEntry> _visiblePractices = new();
        private List<PracticeEntry> _allPractices = new();

        private TextBox txtFilter = null!;
        private ComboBox cmbStatusFilter = null!;
        private ComboBox cmbSourceFilter = null!;
        private CheckBox chkReverseSort = null!;
        private DataGridView dgvPractices = null!;
        private Label lblStatus = null!;

        public event EventHandler? DataChanged;

        public RawDataControl()
        {
            InitializeComponent();
            InitializeGrid();
            LoadData();
        }

        public void LoadData()
        {
            _allPractices = _store.LoadPractices();
            RebuildFilterValues();
            ApplyFilter();
        }

        private void InitializeComponent()
        {
            Dock = DockStyle.Fill;

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(10)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));

            root.Controls.Add(BuildToolbar(), 0, 0);

            dgvPractices = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoGenerateColumns = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = SystemColors.Window
            };

            dgvPractices.CellMouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left && e.ColumnIndex >= 0 && e.RowIndex >= 0)
                    OpenPracticeDetails(dgvPractices.Rows[e.RowIndex]);
            };
            dgvPractices.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                OpenPracticeDetails(dgvPractices.CurrentRow);
            };
            root.Controls.Add(dgvPractices, 0, 1);

            lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            root.Controls.Add(lblStatus, 0, 2);
            Controls.Add(root);
        }

        private Control BuildToolbar()
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

            FlowLayoutPanel filters = new()
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                AutoScroll = true
            };

            filters.Controls.Add(new Label
            {
                Text = "Filter",
                AutoSize = true,
                Margin = new Padding(0, 8, 6, 0)
            });

            txtFilter = new TextBox { Width = 320, Margin = new Padding(0, 4, 14, 0) };
            txtFilter.TextChanged += (_, _) => ApplyFilter();
            filters.Controls.Add(txtFilter);

            filters.Controls.Add(new Label
            {
                Text = "Status",
                AutoSize = true,
                Margin = new Padding(0, 8, 6, 0)
            });

            cmbStatusFilter = new ComboBox
            {
                Width = 160,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 4, 14, 0)
            };
            cmbStatusFilter.SelectedIndexChanged += (_, _) => ApplyFilter();
            filters.Controls.Add(cmbStatusFilter);

            filters.Controls.Add(new Label
            {
                Text = "Quelle",
                AutoSize = true,
                Margin = new Padding(0, 8, 6, 0)
            });

            cmbSourceFilter = new ComboBox
            {
                Width = 190,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 4, 14, 0)
            };
            cmbSourceFilter.SelectedIndexChanged += (_, _) => ApplyFilter();
            filters.Controls.Add(cmbSourceFilter);

            chkReverseSort = new CheckBox
            {
                Text = "Sortierung umkehren",
                AutoSize = true,
                Margin = new Padding(0, 7, 0, 0)
            };
            chkReverseSort.CheckedChanged += (_, _) => ApplyFilter();
            filters.Controls.Add(chkReverseSort);

            FlowLayoutPanel buttons = new()
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                AutoScroll = true
            };

            Button btnAdd = CreateButton("Praxis anlegen", 120);
            Button btnImport = CreateButton("CSV importieren", 125);
            Button btnExport = CreateButton("CSV exportieren", 125);
            Button btnDelete = CreateButton("Löschen", 90);
            Button btnClearAll = CreateButton("Alle löschen", 105);
            Button btnRefresh = CreateButton("Aktualisieren", 110);

            btnAdd.Click += btnAdd_Click;
            btnImport.Click += btnImport_Click;
            btnExport.Click += btnExport_Click;
            btnDelete.Click += btnDelete_Click;
            btnClearAll.Click += btnClearAll_Click;
            btnRefresh.Click += (_, _) => LoadData();

            buttons.Controls.AddRange(new Control[]
            {
                btnAdd,
                btnImport,
                btnExport,
                btnDelete,
                btnClearAll,
                btnRefresh
            });

            layout.Controls.Add(filters, 0, 0);
            layout.Controls.Add(buttons, 0, 1);
            return layout;
        }

        private static Button CreateButton(string text, int width)
        {
            return new Button
            {
                Text = text,
                Width = width,
                Height = 29,
                Margin = new Padding(0, 2, 8, 0)
            };
        }

        private void InitializeGrid()
        {
            dgvPractices.Columns.Clear();
            AddTextColumn(nameof(PracticeEntry.Name), "Name", 220);
            AddTextColumn(nameof(PracticeEntry.Typ), "Fachrichtung", 180);
            AddTextColumn(nameof(PracticeEntry.Email), "E-Mail", 180);
            AddTextColumn(nameof(PracticeEntry.Telefon), "Telefon", 150);
            AddTextColumn(nameof(PracticeEntry.Website), "Website", 180);
            AddTextColumn(nameof(PracticeEntry.Strasse), "Straße", 180);
            AddTextColumn(nameof(PracticeEntry.PLZ), "PLZ", 70);
            AddTextColumn(nameof(PracticeEntry.Ort), "Ort", 130);
            AddTextColumn(nameof(PracticeEntry.OpeningHours), "Öffnungszeiten", 170);
            AddTextColumn(nameof(PracticeEntry.Quelle), "Quelle", 180);
            AddTextColumn(nameof(PracticeEntry.Status), "Status", 100);
            AddTextColumn(nameof(PracticeEntry.QualityScore), "Qualität", 70);
            AddTextColumn(nameof(PracticeEntry.Notizen), "Notizen", 260);

            dgvPractices.DataSource = _visiblePractices;
        }

        private void AddTextColumn(string propertyName, string headerText, int width)
        {
            dgvPractices.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = propertyName,
                HeaderText = headerText,
                Width = width,
                ReadOnly = true
            });
        }

        private void RebuildFilterValues()
        {
            string selectedStatus = cmbStatusFilter.SelectedItem?.ToString() ?? "Alle";
            string selectedSource = cmbSourceFilter.SelectedItem?.ToString() ?? "Alle";

            cmbStatusFilter.Items.Clear();
            cmbStatusFilter.Items.Add("Alle");
            cmbStatusFilter.Items.AddRange(_allPractices
                .Select(practice => practice.Status)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value)
                .Cast<object>()
                .ToArray());

            cmbSourceFilter.Items.Clear();
            cmbSourceFilter.Items.Add("Alle");
            cmbSourceFilter.Items.AddRange(_allPractices
                .SelectMany(practice => SplitSources(practice.Quelle))
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value)
                .Cast<object>()
                .ToArray());

            SelectComboBoxValue(cmbStatusFilter, selectedStatus);
            SelectComboBoxValue(cmbSourceFilter, selectedSource);
        }

        private static IEnumerable<string> SplitSources(string source)
        {
            return (source ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        private static void SelectComboBoxValue(ComboBox comboBox, string value)
        {
            foreach (object item in comboBox.Items)
            {
                if (string.Equals(item.ToString(), value, StringComparison.OrdinalIgnoreCase))
                {
                    comboBox.SelectedItem = item;
                    return;
                }
            }

            if (comboBox.Items.Count > 0)
            {
                comboBox.SelectedIndex = 0;
            }
        }

        private void ApplyFilter()
        {
            if (txtFilter == null || cmbStatusFilter == null || cmbSourceFilter == null)
            {
                return;
            }

            string filterText = txtFilter.Text.Trim();
            string status = cmbStatusFilter.SelectedItem?.ToString() ?? "Alle";
            string source = cmbSourceFilter.SelectedItem?.ToString() ?? "Alle";

            IEnumerable<PracticeEntry> query = _allPractices
                .Where(practice => MatchesTextFilter(practice, filterText))
                .Where(practice => status == "Alle" || string.Equals(practice.Status, status, StringComparison.OrdinalIgnoreCase))
                .Where(practice => source == "Alle" || SplitSources(practice.Quelle).Contains(source, StringComparer.OrdinalIgnoreCase));

            query = chkReverseSort.Checked
                ? query.OrderBy(practice => practice.Name).ThenBy(practice => practice.Ort)
                : query.OrderByDescending(practice => practice.QualityScore).ThenBy(practice => practice.Name).ThenBy(practice => practice.Ort);

            _visiblePractices.Clear();

            foreach (PracticeEntry practice in query)
            {
                _visiblePractices.Add(practice);
            }

            lblStatus.Text = $"{_visiblePractices.Count} von {_allPractices.Count} Rohdaten angezeigt.";
        }

        private static bool MatchesTextFilter(PracticeEntry practice, string filterText)
        {
            if (string.IsNullOrWhiteSpace(filterText))
            {
                return true;
            }

            return Contains(practice.Name, filterText) ||
                Contains(practice.Typ, filterText) ||
                Contains(practice.Email, filterText) ||
                Contains(practice.Telefon, filterText) ||
                Contains(practice.Website, filterText) ||
                Contains(practice.OpeningHours, filterText) ||
                Contains(practice.Strasse, filterText) ||
                Contains(practice.PLZ, filterText) ||
                Contains(practice.Ort, filterText) ||
                Contains(practice.Quelle, filterText) ||
                Contains(practice.Status, filterText) ||
                Contains(practice.Notizen, filterText);
        }

        private static bool Contains(string source, string value)
        {
            return (source ?? "").Contains(value, StringComparison.OrdinalIgnoreCase);
        }

        private PracticeEntry? GetSelectedPractice()
        {
            return dgvPractices.CurrentRow?.DataBoundItem as PracticeEntry;
        }

        private void btnAdd_Click(object? sender, EventArgs e)
        {
            PracticeEntry practice = new()
            {
                Name = "Neue Praxis",
                Status = "Neu",
                HatAntwort = "Nein",
                Quelle = "Manuell"
            };

            using PracticeEditForm form = new(practice);

            if (form.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            ImportBatchResult result = _store.AddOrMergePractices(new[] { practice });
            LoadData();
            DataChanged?.Invoke(this, EventArgs.Empty);
            MessageBox.Show($"Praxis gespeichert.\n\nNeu: {result.Added}\nZusammengeführt: {result.Merged}", "Rohdaten", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OpenPracticeDetails(DataGridViewRow? row)
        {
            if (row?.DataBoundItem is not PracticeEntry selected ||
                _store.LoadPractices().FirstOrDefault(candidate => candidate.Id == selected.Id) is not { } practice)
            {
                return;
            }

            using PracticeDetailsForm form = new(practice);

            if (form.ShowDialog(FindForm() ?? (IWin32Window)this) != DialogResult.OK)
            {
                return;
            }

            _store.SavePractices(new[] { practice });
            LoadData();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        private void btnDelete_Click(object? sender, EventArgs e)
        {
            PracticeEntry? practice = GetSelectedPractice();

            if (practice == null)
            {
                MessageBox.Show("Bitte wähle zuerst einen Rohdatensatz aus.", "Rohdaten", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult result = MessageBox.Show(
                $"Soll dieser Rohdatensatz wirklich gelöscht werden?\n\n{practice.Name}",
                "Rohdatensatz löschen",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (result != DialogResult.Yes)
            {
                return;
            }

            _store.DeletePractice(practice);
            LoadData();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        private void btnClearAll_Click(object? sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show(
                "Sollen wirklich alle Rohdaten gelöscht werden?\r\n\r\nDamit werden auch die dazugehörigen Aufgaben aus der Datenbank entfernt. Das ist zum Debuggen gedacht und kann nicht rückgängig gemacht werden.",
                "Alle Rohdaten löschen",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (result != DialogResult.Yes)
            {
                return;
            }

            int count = _store.LoadPractices().Count;
            _store.ClearAllPractices();
            LoadData();
            DataChanged?.Invoke(this, EventArgs.Empty);

            MessageBox.Show(
                $"{count} Rohdatensatz/-sätze wurden gelöscht.",
                "Rohdaten gelöscht",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void btnImport_Click(object? sender, EventArgs e)
        {
            using OpenFileDialog dialog = new()
            {
                Filter = "CSV-Dateien (*.csv)|*.csv|Alle Dateien (*.*)|*.*",
                Title = "Rohdaten aus CSV importieren"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                List<PracticeEntry> imported = ReadCsv(dialog.FileName);
                ImportBatchResult result = _store.AddOrMergePractices(imported);
                LoadData();
                DataChanged?.Invoke(this, EventArgs.Empty);

                MessageBox.Show(
                    "CSV-Import abgeschlossen.\n\n" +
                    $"Neu hinzugefügt: {result.Added}\n" +
                    $"Dubletten ergänzt: {result.Merged}\n" +
                    $"Übersprungen: {result.Skipped}",
                    "CSV-Import",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Die CSV-Datei konnte nicht importiert werden.\n\n" + ex.Message, "CSV-Import", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private List<PracticeEntry> ReadCsv(string filePath)
        {
            using TextFieldParser parser = new(filePath, Encoding.UTF8)
            {
                TextFieldType = FieldType.Delimited,
                HasFieldsEnclosedInQuotes = true
            };

            parser.SetDelimiters(";");

            if (parser.EndOfData)
            {
                return new List<PracticeEntry>();
            }

            string[]? headers = parser.ReadFields();

            if (headers == null || headers.Length == 0)
            {
                return new List<PracticeEntry>();
            }

            Dictionary<string, int> headerIndex = BuildCsvHeaderIndex(headers);
            List<PracticeEntry> practices = new();

            while (!parser.EndOfData)
            {
                string[]? fields = parser.ReadFields();

                if (fields == null)
                {
                    continue;
                }

                PracticeEntry practice = CreatePracticeFromCsvRow(fields, headerIndex);

                if (!string.IsNullOrWhiteSpace(practice.Name + practice.Email + practice.Telefon + practice.Website + practice.Strasse + practice.PLZ + practice.Ort))
                {
                    practices.Add(practice);
                }
            }

            return practices;
        }

        private static Dictionary<string, int> BuildCsvHeaderIndex(string[] headers)
        {
            Dictionary<string, int> headerIndex = new(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < headers.Length; i++)
            {
                string normalizedHeader = NormalizeCsvHeader(headers[i]);

                if (!headerIndex.ContainsKey(normalizedHeader))
                {
                    headerIndex.Add(normalizedHeader, i);
                }
            }

            return headerIndex;
        }

        private static PracticeEntry CreatePracticeFromCsvRow(string[] fields, Dictionary<string, int> headerIndex)
        {
            PracticeEntry practice = new()
            {
                Name = GetCsvValue(fields, headerIndex, "Name"),
                Typ = GetCsvValue(fields, headerIndex, "Typ"),
                Email = GetCsvValue(fields, headerIndex, "Email"),
                Telefon = GetCsvValue(fields, headerIndex, "Telefon"),
                Website = GetCsvValue(fields, headerIndex, "Website"),
                OpeningHours = GetCsvValue(fields, headerIndex, "OpeningHours"),
                Strasse = GetCsvValue(fields, headerIndex, "Strasse"),
                PLZ = GetCsvValue(fields, headerIndex, "PLZ"),
                Ort = GetCsvValue(fields, headerIndex, "Ort"),
                Quelle = GetCsvValue(fields, headerIndex, "Quelle"),
                SourceId = GetCsvValue(fields, headerIndex, "SourceId"),
                RawSourceData = GetCsvValue(fields, headerIndex, "RawSourceData"),
                Status = GetCsvValue(fields, headerIndex, "Status"),
                ErsteAnfrageAm = GetCsvValue(fields, headerIndex, "ErsteAnfrageAm"),
                LetzteAnfrageAm = GetCsvValue(fields, headerIndex, "LetzteAnfrageAm"),
                HatAntwort = GetCsvValue(fields, headerIndex, "HatAntwort"),
                LetzteAntwortAm = GetCsvValue(fields, headerIndex, "LetzteAntwortAm"),
                WartezeitOderTermin = GetCsvValue(fields, headerIndex, "WartezeitOderTermin"),
                NaechsteAktion = GetCsvValue(fields, headerIndex, "NaechsteAktion"),
                WiedervorlageAm = GetCsvValue(fields, headerIndex, "WiedervorlageAm"),
                Notizen = GetCsvValue(fields, headerIndex, "Notizen")
            };

            practice.Latitude = ParseNullableDouble(GetCsvValue(fields, headerIndex, "Latitude"));
            practice.Longitude = ParseNullableDouble(GetCsvValue(fields, headerIndex, "Longitude"));
            practice.DistanceKm = ParseNullableDouble(GetCsvValue(fields, headerIndex, "DistanceKm"));
            practice.QualityScore = ParseInt(GetCsvValue(fields, headerIndex, "QualityScore"));

            if (string.IsNullOrWhiteSpace(practice.Status)) practice.Status = "Neu";
            if (string.IsNullOrWhiteSpace(practice.HatAntwort)) practice.HatAntwort = "Nein";
            if (string.IsNullOrWhiteSpace(practice.Quelle)) practice.Quelle = "CSV";

            return practice;
        }

        private static string GetCsvValue(string[] fields, Dictionary<string, int> headerIndex, string columnName)
        {
            string normalizedColumnName = NormalizeCsvHeader(columnName);

            if (!headerIndex.TryGetValue(normalizedColumnName, out int index) || index < 0 || index >= fields.Length)
            {
                return "";
            }

            return fields[index]?.Trim() ?? "";
        }

        private static string NormalizeCsvHeader(string header)
        {
            string value = (header ?? "").Trim().ToLowerInvariant();

            value = value.Replace(" ", "").Replace("_", "").Replace("-", "").Replace(".", "");
            value = value.Replace("emailadresse", "email");
            value = value.Replace("telefonnummer", "telefon");
            value = value.Replace("straße", "strasse");
            value = value.Replace("oeffnungszeiten", "openinghours");
            value = value.Replace("öffnungszeiten", "openinghours");
            value = value.Replace("fachrichtung", "typ");
            value = value.Replace("source", "quelle");
            value = value.Replace("sources", "quelle");

            return value;
        }

        private void btnExport_Click(object? sender, EventArgs e)
        {
            using SaveFileDialog dialog = new()
            {
                Filter = "CSV-Dateien (*.csv)|*.csv|Alle Dateien (*.*)|*.*",
                Title = "Rohdaten als CSV exportieren",
                FileName = "therapie_termin_planer_rohdaten.csv"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                List<string> lines = new()
                {
                    "Name;Typ;Email;Telefon;Website;OpeningHours;Strasse;PLZ;Ort;Quelle;SourceId;Latitude;Longitude;DistanceKm;QualityScore;Status;ErsteAnfrageAm;LetzteAnfrageAm;HatAntwort;LetzteAntwortAm;WartezeitOderTermin;NaechsteAktion;WiedervorlageAm;Notizen"
                };

                foreach (PracticeEntry practice in _visiblePractices)
                {
                    lines.Add(string.Join(";",
                        EscapeCsv(practice.Name),
                        EscapeCsv(practice.Typ),
                        EscapeCsv(practice.Email),
                        EscapeCsv(practice.Telefon),
                        EscapeCsv(practice.Website),
                        EscapeCsv(practice.OpeningHours),
                        EscapeCsv(practice.Strasse),
                        EscapeCsv(practice.PLZ),
                        EscapeCsv(practice.Ort),
                        EscapeCsv(practice.Quelle),
                        EscapeCsv(practice.SourceId),
                        EscapeCsv(FormatDouble(practice.Latitude)),
                        EscapeCsv(FormatDouble(practice.Longitude)),
                        EscapeCsv(FormatDouble(practice.DistanceKm)),
                        EscapeCsv(practice.QualityScore.ToString(CultureInfo.InvariantCulture)),
                        EscapeCsv(practice.Status),
                        EscapeCsv(practice.ErsteAnfrageAm),
                        EscapeCsv(practice.LetzteAnfrageAm),
                        EscapeCsv(practice.HatAntwort),
                        EscapeCsv(practice.LetzteAntwortAm),
                        EscapeCsv(practice.WartezeitOderTermin),
                        EscapeCsv(practice.NaechsteAktion),
                        EscapeCsv(practice.WiedervorlageAm),
                        EscapeCsv(practice.Notizen)));
                }

                File.WriteAllLines(dialog.FileName, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                MessageBox.Show("CSV-Export abgeschlossen.", "CSV-Export", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Die CSV-Datei konnte nicht exportiert werden.\n\n" + ex.Message, "CSV-Export", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string EscapeCsv(string value)
        {
            value ??= "";
            bool mustQuote = value.Contains(';') || value.Contains('"') || value.Contains('\r') || value.Contains('\n');
            value = value.Replace("\"", "\"\"");
            return mustQuote ? "\"" + value + "\"" : value;
        }

        private static double? ParseNullableDouble(string value)
        {
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ||
                double.TryParse(value, NumberStyles.Float, CultureInfo.GetCultureInfo("de-DE"), out parsed)
                ? parsed
                : null;
        }

        private static int ParseInt(string value)
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                ? parsed
                : 0;
        }

        private static string FormatDouble(double? value)
        {
            return value.HasValue ? value.Value.ToString("0.########", CultureInfo.InvariantCulture) : "";
        }
    }
}
