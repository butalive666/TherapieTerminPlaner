using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace TherapieTerminPlaner
{
    /// <summary>Rohdaten: Praxisliste mit Filter, CSV-Import/-Export und Bearbeiten (RawDataControl).</summary>
    internal sealed class RawDataView : UserControl
    {
        private readonly PracticeDataStore _store = new();
        private List<PracticeEntry> _allPractices = new();
        private List<PracticeEntry> _visiblePractices = new();
        private readonly TextBox txtFilter = new() { Width = 320 };
        private readonly ComboBox cmbStatusFilter = new() { Width = 160 };
        private readonly ComboBox cmbSourceFilter = new() { Width = 190 };
        private readonly CheckBox chkReverseSort = new() { Content = "Sortierung umkehren" };
        private readonly DataGrid dgvPractices = Ui.DataGrid();
        private readonly TextBlock lblStatus = Ui.Text(wrap: false, ellipsis: true);
        private bool _rebuilding;

        public event EventHandler? DataChanged;
        internal event Action? MailQueued;

        public RawDataView()
        {
            Grid root = Ui.Grid("78,*,28");
            root.Margin = new Thickness(10);

            StackPanel filters = Ui.Row(6,
                Ui.Text("Filter", wrap: false), txtFilter,
                Ui.Text("Status", wrap: false), cmbStatusFilter,
                Ui.Text("Quelle", wrap: false), cmbSourceFilter,
                chkReverseSort);
            txtFilter.Margin = cmbStatusFilter.Margin = cmbSourceFilter.Margin = new Thickness(0, 0, 8, 0);
            txtFilter.TextChanged += (_, _) => ApplyFilter();
            cmbStatusFilter.SelectionChanged += (_, _) => ApplyFilter();
            cmbSourceFilter.SelectionChanged += (_, _) => ApplyFilter();
            chkReverseSort.IsCheckedChanged += (_, _) => ApplyFilter();

            StackPanel buttons = Ui.Row(8,
                Ui.Button("Praxis anlegen", 120, 30, async (_, _) => await AddAsync()),
                Ui.Button("CSV importieren", 125, 30, async (_, _) => await ImportAsync()),
                Ui.Button("CSV exportieren", 125, 30, async (_, _) => await ExportAsync()),
                Ui.Button("Löschen", 90, 30, async (_, _) => await DeleteAsync()),
                Ui.Button("Alle löschen", 105, 30, async (_, _) => await ClearAllAsync()),
                Ui.Button("Aktualisieren", 110, 30, (_, _) => LoadData()));

            Grid toolbar = Ui.Grid("38,38");
            toolbar.Add(new ScrollViewer { Content = filters, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled });
            toolbar.Add(new ScrollViewer { Content = buttons, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }, 1);
            root.Add(toolbar);

            dgvPractices.Columns.Add(Ui.Column("Name", nameof(PracticeEntry.Name), 220));
            dgvPractices.Columns.Add(Ui.Column("Fachrichtung", nameof(PracticeEntry.Typ), 180));
            dgvPractices.Columns.Add(Ui.Column("E-Mail", nameof(PracticeEntry.Email), 180));
            dgvPractices.Columns.Add(Ui.Column("Telefon", nameof(PracticeEntry.Telefon), 150));
            dgvPractices.Columns.Add(Ui.Column("Website", nameof(PracticeEntry.Website), 180));
            dgvPractices.Columns.Add(Ui.Column("Straße", nameof(PracticeEntry.Strasse), 180));
            dgvPractices.Columns.Add(Ui.Column("PLZ", nameof(PracticeEntry.PLZ), 70));
            dgvPractices.Columns.Add(Ui.Column("Ort", nameof(PracticeEntry.Ort), 130));
            dgvPractices.Columns.Add(Ui.Column("Öffnungszeiten", nameof(PracticeEntry.OpeningHours), 170));
            dgvPractices.Columns.Add(Ui.Column("Quelle", nameof(PracticeEntry.Quelle), 180));
            dgvPractices.Columns.Add(Ui.Column("Status", nameof(PracticeEntry.Status), 100));
            dgvPractices.Columns.Add(Ui.Column("Qualität", nameof(PracticeEntry.QualityScore), 70));
            dgvPractices.Columns.Add(Ui.Column("Notizen", nameof(PracticeEntry.Notizen), 260));
            dgvPractices.DoubleTapped += async (_, args) =>
            {
                if (args.Source is Visual visual && visual.FindAncestorOfType<DataGridRow>(includeSelf: true) != null)
                    await EditSelectedPracticeAsync();
            };
            dgvPractices.KeyDown += async (_, args) =>
            {
                if (args.Key != Key.Enter) return;
                args.Handled = true;
                await EditSelectedPracticeAsync();
            };
            root.Add(dgvPractices, 1);
            root.Add(lblStatus, 2);
            Content = root;
            LoadData();
        }

        public void LoadData()
        {
            _allPractices = _store.LoadPractices();
            RebuildFilterValues();
            ApplyFilter();
        }

        private void RebuildFilterValues()
        {
            _rebuilding = true;
            string selectedStatus = cmbStatusFilter.SelectedItem?.ToString() ?? "Alle";
            string selectedSource = cmbSourceFilter.SelectedItem?.ToString() ?? "Alle";

            List<string> statuses = new() { "Alle" };
            statuses.AddRange(_allPractices.Select(practice => practice.Status).Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value));
            List<string> sources = new() { "Alle" };
            sources.AddRange(_allPractices.SelectMany(practice => SplitSources(practice.Quelle)).Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(value => value));

            cmbStatusFilter.ItemsSource = statuses;
            cmbSourceFilter.ItemsSource = sources;
            cmbStatusFilter.SelectedItem = statuses.FirstOrDefault(value => string.Equals(value, selectedStatus, StringComparison.OrdinalIgnoreCase)) ?? "Alle";
            cmbSourceFilter.SelectedItem = sources.FirstOrDefault(value => string.Equals(value, selectedSource, StringComparison.OrdinalIgnoreCase)) ?? "Alle";
            _rebuilding = false;
        }

        private static IEnumerable<string> SplitSources(string source) =>
            (source ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        private void ApplyFilter()
        {
            if (_rebuilding) return;
            string filterText = (txtFilter.Text ?? "").Trim();
            string status = cmbStatusFilter.SelectedItem?.ToString() ?? "Alle";
            string source = cmbSourceFilter.SelectedItem?.ToString() ?? "Alle";

            IEnumerable<PracticeEntry> query = _allPractices
                .Where(practice => MatchesTextFilter(practice, filterText))
                .Where(practice => status == "Alle" || string.Equals(practice.Status, status, StringComparison.OrdinalIgnoreCase))
                .Where(practice => source == "Alle" || SplitSources(practice.Quelle).Contains(source, StringComparer.OrdinalIgnoreCase));

            query = chkReverseSort.IsChecked == true
                ? query.OrderBy(practice => practice.Name).ThenBy(practice => practice.Ort)
                : query.OrderByDescending(practice => practice.QualityScore).ThenBy(practice => practice.Name).ThenBy(practice => practice.Ort);

            _visiblePractices = query.ToList();
            dgvPractices.ItemsSource = _visiblePractices;
            lblStatus.Text = $"{_visiblePractices.Count} von {_allPractices.Count} Rohdaten angezeigt.";
        }

        private static bool MatchesTextFilter(PracticeEntry practice, string filterText)
        {
            if (string.IsNullOrWhiteSpace(filterText)) return true;
            return new[]
            {
                practice.Name, practice.Typ, practice.Email, practice.Telefon, practice.Website, practice.OpeningHours,
                practice.Strasse, practice.PLZ, practice.Ort, practice.Quelle, practice.Status, practice.Notizen
            }.Any(value => (value ?? "").Contains(filterText, StringComparison.OrdinalIgnoreCase));
        }

        private async Task AddAsync()
        {
            PracticeEntry practice = new() { Name = "Neue Praxis", Status = "Neu", HatAntwort = "Nein", Quelle = "Manuell" };
            if (await new PracticeEditWindow(practice).ShowDialog<bool>(Dialogs.OwnerOf(this)!) != true) return;
            ImportBatchResult result = _store.AddOrMergePractices(new[] { practice });
            LoadData();
            DataChanged?.Invoke(this, EventArgs.Empty);
            await Dialogs.ShowAsync(this, $"Praxis gespeichert.\n\nNeu: {result.Added}\nZusammengeführt: {result.Merged}", "Rohdaten");
        }

        private async Task EditSelectedPracticeAsync()
        {
            if (dgvPractices.SelectedItem is not PracticeEntry selected || Dialogs.OwnerOf(this) is not { } owner) return;
            PracticeEntry? practice = _store.LoadPractices().FirstOrDefault(entry => entry.Id == selected.Id);
            if (practice == null)
            {
                LoadData();
                return;
            }

            var details = new PracticeEditWindow(practice, window =>
            {
                PracticeEntry latest = _store.LoadPractices().FirstOrDefault(entry => entry.Id == practice.Id)
                    ?? throw new InvalidOperationException("Die Praxis wurde inzwischen gelöscht.");
                window.ApplyChangesTo(latest);
                _store.SavePractices([latest]);
            });
            details.MailQueued += () => MailQueued?.Invoke();
            if (!await details.ShowDialog<bool>(owner)) return;
            LoadData();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        private async Task DeleteAsync()
        {
            if (dgvPractices.SelectedItem is not PracticeEntry practice)
            {
                await Dialogs.ShowAsync(this, "Bitte wähle zuerst einen Rohdatensatz aus.", "Rohdaten");
                return;
            }

            if (!await Dialogs.ConfirmAsync(this, $"Soll dieser Rohdatensatz wirklich gelöscht werden?\n\n{practice.Name}",
                    "Rohdatensatz löschen", DialogIcon.Warning, defaultNo: false))
            {
                return;
            }

            _store.DeletePractice(practice);
            LoadData();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        private async Task ClearAllAsync()
        {
            if (!await Dialogs.ConfirmAsync(this,
                    "Sollen wirklich alle Rohdaten gelöscht werden?\n\nDamit werden auch die dazugehörigen Aufgaben aus der Datenbank entfernt. Das ist zum Debuggen gedacht und kann nicht rückgängig gemacht werden.",
                    "Alle Rohdaten löschen", DialogIcon.Warning, defaultNo: false))
            {
                return;
            }

            int count = _store.LoadPractices().Count;
            _store.ClearAllPractices();
            LoadData();
            DataChanged?.Invoke(this, EventArgs.Empty);
            await Dialogs.ShowAsync(this, $"{count} Rohdatensatz/-sätze wurden gelöscht.", "Rohdaten gelöscht");
        }

        private async Task ImportAsync()
        {
            List<string> files = await Dialogs.OpenFilesAsync(this, "Rohdaten aus CSV importieren", false, null, Dialogs.Csv, Dialogs.AllFiles);
            if (files.Count == 0) return;
            try
            {
                List<PracticeEntry> imported = PracticeCsv.Read(files[0]);
                ImportBatchResult result = _store.AddOrMergePractices(imported);
                LoadData();
                DataChanged?.Invoke(this, EventArgs.Empty);
                await Dialogs.ShowAsync(this,
                    "CSV-Import abgeschlossen.\n\n" +
                    $"Neu hinzugefügt: {result.Added}\n" +
                    $"Dubletten ergänzt: {result.Merged}\n" +
                    $"Übersprungen: {result.Skipped}", "CSV-Import");
            }
            catch (Exception ex)
            {
                await Dialogs.ShowAsync(this, "Die CSV-Datei konnte nicht importiert werden.\n\n" + ex.Message, "CSV-Import", DialogIcon.Error);
            }
        }

        private async Task ExportAsync()
        {
            string? path = await Dialogs.SaveFileAsync(this, "Rohdaten als CSV exportieren", "therapie_termin_planer_rohdaten.csv", Dialogs.Csv);
            if (path == null) return;
            try
            {
                PracticeCsv.Write(path, _visiblePractices);
                await Dialogs.ShowAsync(this, "CSV-Export abgeschlossen.", "CSV-Export");
            }
            catch (Exception ex)
            {
                await Dialogs.ShowAsync(this, "Die CSV-Datei konnte nicht exportiert werden.\n\n" + ex.Message, "CSV-Export", DialogIcon.Error);
            }
        }
    }
}
