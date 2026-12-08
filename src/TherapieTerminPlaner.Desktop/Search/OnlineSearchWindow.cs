using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace TherapieTerminPlaner
{
    /// <summary>Avalonia-Port von OnlineSearchForm (Suche, Trefferliste, Karte, Übernahme).</summary>
    internal sealed class OnlineSearchWindow : Window
    {
        private readonly AppSettings _settings;
        private readonly OnlineSearchService _searchService;
        private readonly GeocodingService _geocodingService = new();
        private readonly DistanceService _distanceService = new();
        private readonly SearchResultMerger _searchResultMerger = new();
        private readonly ObservableCollection<SearchResultCandidate> _results = new();

        private CancellationTokenSource? _searchCancellation;
        private OnlineSearchResult _lastSearchResult = new();
        private ElevenSixteenBrowserSearchWindow? _debugWindow;
        private OnlineSearchProgressWindow? _progressWindow;
        private string? _elevenSixteenError;

        private readonly TextBox txtLocation = new();
        private readonly ComboBox cmbRadius = new() { ItemsSource = new[] { "5 km", "10 km", "25 km", "50 km", "100 km", "bundesweit" }, Width = 125, SelectedItem = "25 km" };
        private readonly TextBox txtSearchText = new() { Text = "ADHS Erwachsene Diagnostik Behandlung" };
        private readonly AutoCompleteBox cmbSpecialty = new() { FilterMode = AutoCompleteFilterMode.None, MinimumPrefixLength = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly ComboBox cmbSpecialtyFixed = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly CheckBox chkElevenSixteen = new() { Content = "116117", IsChecked = true };
        private readonly CheckBox chkOpenStreetMap = new() { Content = "OpenStreetMap / Overpass", IsChecked = true };
        private readonly CheckBox chkWebSearch = new() { Content = "Internetsuche" };
        private readonly CheckBox chkKvRegister = new() { Content = "KV-Register (Assistent)" };
        private readonly CheckBox chkClinicSources = new() { Content = "Kliniken / Ambulanzen / MVZ" };
        private readonly Button btnStartSearch = new() { Content = "Suche starten", Width = 130 };
        private readonly Button btnCancelSearch = new() { Content = "Suche abbrechen", Width = 140, IsEnabled = false };
        private readonly DataGrid dgvResults = Ui.DataGrid(readOnly: false);
        private readonly CandidateMapView _map = new();
        private readonly TextBlock lblStatus = Ui.Text("Bereit.", wrap: false, ellipsis: true);
        private readonly ProgressBar progressBar = new() { Minimum = 0, Maximum = 100, Height = 18 };

        public List<SearchResultCandidate> SelectedCandidates { get; private set; } = new();

        public OnlineSearchWindow(AppSettings settings)
        {
            _settings = settings;
            _searchService = new OnlineSearchService(settings);
            Title = "Online-Suche";
            Width = 1280;
            Height = 820;
            MinWidth = 1000;
            MinHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            Grid root = Ui.Grid("Auto,*,34,46");
            root.Margin = new Thickness(12);
            root.Add(BuildSearchPanel());
            root.Add(BuildResultsPanel(), 1);
            root.Add(BuildStatusPanel(), 2);
            root.Add(BuildButtonPanel(), 3);
            Content = root;

            _map.MarkerClicked += index =>
            {
                if (index >= 0 && index < _results.Count)
                {
                    dgvResults.SelectedItem = _results[index];
                    dgvResults.ScrollIntoView(_results[index], null);
                }
            };
            dgvResults.SelectionChanged += (_, _) =>
            {
                if (dgvResults.SelectedItem is SearchResultCandidate candidate) _map.Select(_results.IndexOf(candidate));
            };
            Closed += async (_, _) =>
            {
                _searchCancellation?.Cancel();
                _progressWindow?.Close();
                await CloseDebugWindowAsync();
            };
        }

        private Control BuildSearchPanel()
        {
            OnlineSearchSettings settings = _settings.OnlineSearch;
            txtLocation.Text = settings.LastSearchLocationText;
            txtSearchText.IsReadOnly = !settings.EditSearchTerms;
            List<string> specialties = GetDefaultSpecialtySearchTerms();
            cmbSpecialty.ItemsSource = specialties;
            cmbSpecialty.Text = specialties[0];
            cmbSpecialtyFixed.ItemsSource = specialties;
            cmbSpecialtyFixed.SelectedIndex = 0;
            chkWebSearch.IsEnabled = settings.EnableWebSearch;
            chkClinicSources.IsEnabled = settings.EnableClinicSources;
            btnStartSearch.Click += async (_, _) => await StartSearchAsync();
            btnCancelSearch.Click += (_, _) => _searchCancellation?.Cancel();

            Grid layout = Ui.Grid("34,40,40,40,30", "110,35*,80,140,110,65*");
            layout.RowSpacing = 4;
            layout.Add(Ui.RequiredLabel("PLZ / Ort"));
            layout.Add(txtLocation, 0, 1);
            layout.Add(Ui.Text("Radius"), 0, 2).Margin = new Thickness(10, 0, 0, 0);
            layout.Add(cmbRadius, 0, 3);
            layout.Add(Ui.Text("Suchbegriffe"), 0, 4).Margin = new Thickness(10, 0, 0, 0);
            layout.Add(txtSearchText, 0, 5);
            layout.Add(Ui.Text("Fachrichtung"), 1, 0);
            layout.Add<Control>(settings.EditSpecialty ? cmbSpecialty : cmbSpecialtyFixed, 1, 1, columnSpan: 5);

            WrapPanel sources = new();
            foreach (CheckBox box in new[] { chkElevenSixteen, chkOpenStreetMap, chkWebSearch, chkKvRegister, chkClinicSources })
            {
                box.Margin = new Thickness(0, 0, 16, 0);
                sources.Children.Add(box);
            }
            layout.Add(Ui.RequiredLabel("Quellen"), 2, 0);
            layout.Add(sources, 2, 1, columnSpan: 5);
            layout.Add(Ui.Row(8, btnStartSearch, btnCancelSearch), 3, 1, columnSpan: 5);
            layout.Add(Ui.Text("Felder mit * sind Pflichtfelder. Quellen ohne konfigurierte Schnittstelle melden eine Warnung und blockieren die Suche nicht.",
                foreground: Ui.GrayText, wrap: false, ellipsis: true), 4, 1, columnSpan: 5);

            StackPanel group = new() { Spacing = 4, Margin = new Thickness(0, 0, 0, 10) };
            group.Children.Add(Ui.Text("Suche", bold: true));
            group.Children.Add(new Border { BorderBrush = Ui.BorderGray, BorderThickness = new Thickness(1), Padding = new Thickness(10), Child = layout });
            return group;
        }

        private Control BuildResultsPanel()
        {
            dgvResults.ItemsSource = _results;
            dgvResults.Columns.Add(new DataGridCheckBoxColumn
            {
                Header = "", Width = new DataGridLength(40),
                Binding = new Binding(nameof(SearchResultCandidate.IsSelected)) { Mode = BindingMode.TwoWay }
            });
            (string Property, string Header, double Width)[] columns =
            {
                (nameof(SearchResultCandidate.Name), "Name", 210),
                (nameof(SearchResultCandidate.Typ), "Typ", 140),
                (nameof(SearchResultCandidate.Ort), "Ort", 120),
                (nameof(SearchResultCandidate.DistanceText), "Entfernung", 95),
                (nameof(SearchResultCandidate.EmailDisplay), "E-Mail", 160),
                (nameof(SearchResultCandidate.Telefon), "Telefon", 120),
                (nameof(SearchResultCandidate.Website), "Website", 170),
                (nameof(SearchResultCandidate.OpeningHours), "Öffnungszeiten", 150),
                (nameof(SearchResultCandidate.SourcesText), "Quellen", 160),
                (nameof(SearchResultCandidate.QualityScore), "Qualität", 70),
                (nameof(SearchResultCandidate.Notes), "Hinweise", 240)
            };
            foreach (var column in columns)
            {
                DataGridTextColumn textColumn = Ui.Column(column.Header, column.Property, column.Width);
                textColumn.IsReadOnly = true;
                dgvResults.Columns.Add(textColumn);
            }

            Grid split = Ui.Grid("*", "*,8,*");
            split.Add(dgvResults);
            split.Add(new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Background = Brushes.Transparent }, 0, 1);
            split.Add(new Border { BorderBrush = Ui.BorderGray, BorderThickness = new Thickness(1), Child = _map }, 0, 2);
            return split;
        }

        private Control BuildStatusPanel()
        {
            Grid panel = Ui.Grid("*", "*,170");
            panel.Add(lblStatus);
            panel.Add(progressBar, 0, 1);
            return panel;
        }

        private Control BuildButtonPanel()
        {
            Button importSelected = new() { Content = "Ausgewählte übernehmen", Width = 215 };
            Button importVisible = new() { Content = "Alle sichtbaren übernehmen", Width = 225 };
            Button close = new() { Content = "Schließen", Width = 105 };
            importSelected.Click += async (_, _) =>
            {
                dgvResults.CommitEdit();
                SelectedCandidates = _results.Where(candidate => candidate.IsSelected).ToList();
                if (SelectedCandidates.Count == 0)
                {
                    await Dialogs.ShowAsync(this, "Bitte wähle mindestens einen Treffer aus.", "Online-Suche");
                    return;
                }
                Close(DialogResult.Ok);
            };
            importVisible.Click += async (_, _) =>
            {
                SelectedCandidates = _results.ToList();
                if (SelectedCandidates.Count == 0)
                {
                    await Dialogs.ShowAsync(this, "Es gibt keine sichtbaren Treffer zum Übernehmen.", "Online-Suche");
                    return;
                }
                Close(DialogResult.Ok);
            };
            close.Click += (_, _) => Close(DialogResult.Cancel);
            StackPanel buttons = Ui.Row(8, importSelected, importVisible, close);
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 8, 0, 0);
            return buttons;
        }

        // ------------------------------------------------------------ Suche

        private async Task StartSearchAsync()
        {
            if (string.IsNullOrWhiteSpace(txtLocation.Text))
            {
                await Dialogs.ShowAsync(this, "Bitte gib eine PLZ oder einen Ort ein.", "Online-Suche");
                txtLocation.Focus();
                return;
            }

            _searchCancellation?.Cancel();
            _searchCancellation = new CancellationTokenSource();
            btnStartSearch.IsEnabled = false;
            btnCancelSearch.IsEnabled = true;
            progressBar.IsIndeterminate = true;
            lblStatus.Text = "Suche läuft...";
            _results.Clear();
            RefreshMap();

            try
            {
                OnlineSearchRequest request = BuildRequest();
                if (!HasAnySelectedSource(request))
                {
                    await Dialogs.ShowAsync(this, "Bitte wähle mindestens eine Suchquelle aus.", "Online-Suche");
                    return;
                }

                SaveLastSearchLocation(request.LocationText);
                await CloseDebugWindowAsync();
                ShowSearchProgress(request);
                AppendDebug("Online-Suche gestartet.");
                AppendDebug($"Ort/PLZ: {request.LocationText}");
                AppendDebug("Radius: " + (request.IsNationwideSearch ? "bundesweit" : $"{request.RadiusKm} km"));
                AppendDebug("Quellen: " + BuildSelectedSourcesText(request));
                AppendDebug("Fachrichtung: " + string.Join(", ", request.SpecialtySearchTerms));

                _elevenSixteenError = null;
                List<SearchResultCandidate> elevenSixteenCandidates = await RunElevenSixteenSearchIfRequestedAsync(request, _searchCancellation.Token);

                List<SearchResultCandidate> kvCandidates = await RunKvRegisterIfRequestedAsync(request);
                elevenSixteenCandidates.AddRange(kvCandidates);

                if (HasRemainingSearchServiceSources(request))
                {
                    MarkRemainingSearchSources(request, "In Arbeit");
                    Progress<string> progress = new(message =>
                    {
                        lblStatus.Text = message;
                        _progressWindow?.SetStatus(message);
                        AppendDebug(message);
                    });
                    _lastSearchResult = await _searchService.SearchAsync(request, progress, _searchCancellation.Token);
                    UpdateProviderProgressFromResult(_lastSearchResult);
                    if (request.Latitude.HasValue) _lastSearchResult.SearchLatitude = request.Latitude;
                    if (request.Longitude.HasValue) _lastSearchResult.SearchLongitude = request.Longitude;
                }
                else
                {
                    _lastSearchResult = new OnlineSearchResult();
                    AppendDebug("Keine weiteren Suchquellen aktiv. Es wird nur die 116117-Suche betrachtet.");
                    MarkRemainingSearchSources(request, "Übersprungen");
                }

                const string mergeStep = "Dublettenprüfung und Infozusammenführung";
                if (elevenSixteenCandidates.Count > 0)
                {
                    _progressWindow?.UpdateStep(mergeStep, "In Arbeit");
                    _progressWindow?.SetStatus("Suchort wird bestimmt …");
                    await EnsureRequestLocationGeocodedAsync(request, _searchCancellation.Token);
                    await PrepareElevenSixteenCandidatesAsync(request, elevenSixteenCandidates, _searchCancellation.Token);
                    int beforeMerge = _lastSearchResult.Candidates.Count + elevenSixteenCandidates.Count;
                    _lastSearchResult.Candidates = _searchResultMerger.Merge(_lastSearchResult.Candidates.Concat(elevenSixteenCandidates));
                    _lastSearchResult.DebugMessages.Add($"116117/KV-Register: {elevenSixteenCandidates.Count} Kandidat(en) übernommen.");
                    _lastSearchResult.DebugMessages.Add($"Nach Zusammenführung inkl. 116117: {beforeMerge} Kandidat(en) -> {_lastSearchResult.Candidates.Count} Treffer.");
                    _lastSearchResult.Warnings.RemoveAll(warning => warning.Contains("keine Suchquelle", StringComparison.OrdinalIgnoreCase));
                }
                _progressWindow?.UpdateStep(mergeStep, "Fertig", _lastSearchResult.Candidates.Count);

                AppendDebug("Suchlauf abgeschlossen.");
                foreach (string message in _lastSearchResult.DebugMessages) AppendDebug(message);
                foreach (string warning in _lastSearchResult.Warnings) AppendDebug("WARNUNG: " + warning);

                foreach (SearchResultCandidate candidate in _lastSearchResult.Candidates) _results.Add(candidate);
                RefreshMap();
                if (_elevenSixteenError != null) _lastSearchResult.Warnings.Insert(0, _elevenSixteenError);
                lblStatus.Text = BuildStatusText(_lastSearchResult);
                _progressWindow?.SetProgress(100);
                CloseSearchProgress();
                if (_lastSearchResult.Candidates.Count == 0 && _lastSearchResult.Warnings.Count > 0 && _elevenSixteenError == null)
                {
                    await Dialogs.ShowAsync(this, "Es wurden keine Treffer gefunden.\n\n" + string.Join("\n", _lastSearchResult.Warnings.Take(6)),
                        "Online-Suche", DialogIcon.Warning);
                }
                if (_elevenSixteenError != null)
                {
                    await Dialogs.ShowAsync(this, _elevenSixteenError + "\n\nDetails stehen im Protokoll unter:\n" + AppPaths.LogsFolderPath,
                        "Online-Suche", DialogIcon.Warning);
                }
            }
            catch (OperationCanceledException)
            {
                lblStatus.Text = "Suche abgebrochen.";
                AppendDebug("Suche abgebrochen.");
                _progressWindow?.UpdateStep("Dublettenprüfung und Infozusammenführung", "Abgebrochen");
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Suche fehlgeschlagen.";
                AppendDebug("Fehler: " + ex.Message);
                _progressWindow?.UpdateStep("Dublettenprüfung und Infozusammenführung", "Fehler", null, ex.Message);
                await Dialogs.ShowAsync(this, "Die Online-Suche ist fehlgeschlagen.\n\n" + ex.Message, "Online-Suche", DialogIcon.Error);
            }
            finally
            {
                CloseSearchProgress();
                btnStartSearch.IsEnabled = true;
                btnCancelSearch.IsEnabled = false;
                progressBar.IsIndeterminate = false;
                progressBar.Value = 0;
            }
        }

        private async Task<List<SearchResultCandidate>> RunElevenSixteenSearchIfRequestedAsync(OnlineSearchRequest request, CancellationToken token)
        {
            if (!request.UseElevenSixteen) return new List<SearchResultCandidate>();

            bool debugMode = _settings.OnlineSearch.ShowDebugPanel && _settings.OnlineSearch.DebugElevenSixteenSearch;
            bool showDebugWindow = _settings.OnlineSearch.ShowDebugPanel;

            _debugWindow = new ElevenSixteenBrowserSearchWindow(request, showBrowser: showDebugWindow, allowManualControls: debugMode);
            _debugWindow.Session.ProgressChanged += (_, text) => Dispatcher.UIThread.Post(() => _progressWindow?.SetStatus("116117: " + text));
            if (showDebugWindow)
            {
                _debugWindow.WindowStartupLocation = WindowStartupLocation.Manual;
                _debugWindow.Position = new PixelPoint(Math.Max(0, Position.X - 640), Position.Y);
                _debugWindow.Show(this);
            }

            AppendDebug(debugMode
                ? "116117: Debugmodus geöffnet. Bitte Treffer manuell prüfen und übernehmen."
                : "116117: Automatik wird gestartet.");
            lblStatus.Text = debugMode ? "116117-Debugmodus geöffnet..." : "116117-Suche läuft...";
            _progressWindow?.UpdateStep("116117.de Suche", "In Arbeit");
            _progressWindow?.SetProgress(10);

            ElevenSixteenBrowserSearchWindow window = _debugWindow;
            window.ResetCompletion();

            if (debugMode)
            {
                await window.StartAutomationAsync();
                DialogResult debugResult = await window.WaitForCompletionAsync();
                request.UseElevenSixteen = false;
                if (debugResult != DialogResult.Ok)
                {
                    AppendDebug("116117: Assistent ohne Übernahme geschlossen.");
                    _progressWindow?.UpdateStep("116117.de Suche", "Abgebrochen");
                    return new List<SearchResultCandidate>();
                }
                _progressWindow?.UpdateStep("116117.de Suche", "Fertig", window.Candidates.Count);
                _progressWindow?.SetProgress(35);
                AppendDebug($"116117: {window.Candidates.Count} Treffer aus Webapp-Daten übernommen.");
                return window.Candidates;
            }

            List<SearchResultCandidate> automatic;
            try
            {
                automatic = await window.RunFullAutomaticSearchAsync(token);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                AppendDebug("116117: " + error.Message);
                window.Session.AppendLog("Fehler: " + error);
                _progressWindow?.UpdateStep("116117.de Suche", "Fehler", null, error.Message);
                _elevenSixteenError = "116117-Suche fehlgeschlagen: " + error.Message;
                request.UseElevenSixteen = false;
                if (!showDebugWindow) await window.Session.DisposeAsync();
                return new List<SearchResultCandidate>();
            }
            request.UseElevenSixteen = false;
            _progressWindow?.UpdateStep("116117.de Suche", "Fertig", automatic.Count);
            _progressWindow?.SetProgress(35);
            AppendDebug($"116117: {automatic.Count} Treffer automatisch übernommen.");
            if (!showDebugWindow)
            {
                await window.Session.DisposeAsync();
                _debugWindow = null;
            }
            return automatic;
        }

        private async Task<List<SearchResultCandidate>> RunKvRegisterIfRequestedAsync(OnlineSearchRequest request)
        {
            if (!request.UseKvRegister) return new List<SearchResultCandidate>();
            request.UseKvRegister = false;
            _progressWindow?.UpdateStep("KV-Register-Suche", "In Arbeit");
            KvRegisterAssistantWindow assistant = new(request);
            DialogResult result = await assistant.ShowDialog<DialogResult>(this);
            if (result != DialogResult.Ok)
            {
                _progressWindow?.UpdateStep("KV-Register-Suche", "Übersprungen", 0);
                return new List<SearchResultCandidate>();
            }
            _progressWindow?.UpdateStep("KV-Register-Suche", "Fertig", assistant.Candidates.Count);
            AppendDebug($"KV-Register: {assistant.Candidates.Count} Treffer übernommen.");
            return assistant.Candidates;
        }

        private async Task CloseDebugWindowAsync()
        {
            if (_debugWindow == null) return;
            ElevenSixteenBrowserSearchWindow window = _debugWindow;
            _debugWindow = null;
            if (window.IsVisible) window.Close();
            else await window.Session.DisposeAsync();
        }

        private async Task PrepareElevenSixteenCandidatesAsync(OnlineSearchRequest request, List<SearchResultCandidate> candidates, CancellationToken token)
        {
            // Treffer ohne Koordinaten werden je PLZ/Ort nur einmal geocodiert (statt jede Adresse einzeln).
            // Das reicht für die Entfernung und ist bei vielen Treffern um ein Vielfaches schneller.
            List<IGrouping<string, SearchResultCandidate>> groups = candidates
                .Where(candidate => !candidate.Latitude.HasValue || !candidate.Longitude.HasValue)
                .Where(candidate => !string.IsNullOrWhiteSpace(candidate.PLZ) || !string.IsNullOrWhiteSpace(candidate.Ort))
                .GroupBy(candidate => $"{candidate.PLZ} {candidate.Ort}".Trim(), StringComparer.OrdinalIgnoreCase)
                .ToList();
            AppendDebug($"Treffer werden vorbereitet: {candidates.Count} Treffer, {groups.Count} Orte zu bestimmen.");
            int done = 0;
            foreach (IGrouping<string, SearchResultCandidate> group in groups)
            {
                token.ThrowIfCancellationRequested();
                done++;
                string status = $"Entfernungen werden bestimmt ({done}/{groups.Count}) …";
                lblStatus.Text = status;
                _progressWindow?.SetStatus(status);
                try
                {
                    GeocodingResult? location = await _geocodingService.GeocodeAsync(group.Key, token);
                    if (location == null) continue;
                    foreach (SearchResultCandidate candidate in group)
                    {
                        candidate.Latitude = location.Latitude;
                        candidate.Longitude = location.Longitude;
                    }
                }
                catch (Exception error) when (error is HttpRequestException || (error is OperationCanceledException && !token.IsCancellationRequested))
                {
                    AppendDebug($"Ort „{group.Key}“ konnte nicht bestimmt werden: {error.Message}");
                }
            }

            foreach (SearchResultCandidate candidate in candidates)
            {
                if (request.Latitude.HasValue && request.Longitude.HasValue && candidate.Latitude.HasValue && candidate.Longitude.HasValue)
                {
                    candidate.DistanceKm = _distanceService.CalculateDistanceKm(request.Latitude.Value, request.Longitude.Value,
                        candidate.Latitude.Value, candidate.Longitude.Value);
                }
                if (!candidate.DistanceKm.HasValue) AppendCandidateNote(candidate, "Ohne Koordinate, daher keine sichere Distanzprüfung.");
            }

            if (request.IsNationwideSearch) return;

            // KV-Treffer stammen aus einer Suche, die du selbst auf der KV-Seite gemacht hast. Sie bleiben deshalb
            // erhalten und werden nur markiert, wenn sie außerhalb des Radius liegen.
            foreach (SearchResultCandidate candidate in candidates.Where(c => IsKvCandidate(c) && c.DistanceKm > request.RadiusKm))
            {
                AppendCandidateNote(candidate, $"Außerhalb des Suchradius ({request.RadiusKm} km).");
            }
            int removed = candidates.RemoveAll(candidate => !IsKvCandidate(candidate) &&
                                                            candidate.DistanceKm.HasValue && candidate.DistanceKm.Value > request.RadiusKm);
            if (removed > 0) AppendDebug($"116117: {removed} Treffer außerhalb des App-Radius entfernt.");
        }

        private static bool IsKvCandidate(SearchResultCandidate candidate) =>
            candidate.Sources.Contains("KV-Register", StringComparer.OrdinalIgnoreCase);

        private async Task EnsureRequestLocationGeocodedAsync(OnlineSearchRequest request, CancellationToken token)
        {
            if (request.Latitude.HasValue && request.Longitude.HasValue) return;
            AppendDebug("Suchort wird für 116117-Treffer geocodiert.");
            GeocodingResult? location = await _geocodingService.GeocodeAsync(request.LocationText, token);
            if (location == null)
            {
                AppendDebug("Suchort konnte nicht geocodiert werden. Distanzprüfung für 116117 wird übersprungen.");
                return;
            }
            request.Latitude = location.Latitude;
            request.Longitude = location.Longitude;
            _lastSearchResult.SearchLatitude = location.Latitude;
            _lastSearchResult.SearchLongitude = location.Longitude;
            AppendDebug($"Geocoding: {location.DisplayName} ({location.Latitude:0.000000}, {location.Longitude:0.000000})");
        }

        private static bool HasAnySelectedSource(OnlineSearchRequest r) =>
            r.UseElevenSixteen || r.UseOpenStreetMap || r.UseWebSearch || r.UseKvRegister || r.UseClinicSources;

        private static bool HasRemainingSearchServiceSources(OnlineSearchRequest r) =>
            r.UseOpenStreetMap || r.UseWebSearch || r.UseKvRegister || r.UseClinicSources;

        private OnlineSearchRequest BuildRequest()
        {
            OnlineSearchSettings settings = _settings.OnlineSearch;
            return new OnlineSearchRequest
            {
                LocationText = (txtLocation.Text ?? "").Trim(),
                SearchText = (txtSearchText.Text ?? "").Trim(),
                RadiusKm = ParseSelectedRadiusKm(),
                IsNationwideSearch = IsNationwideRadiusSelected(),
                Bundesland = settings.Bundesland,
                UseElevenSixteen = chkElevenSixteen.IsChecked == true,
                UseOpenStreetMap = chkOpenStreetMap.IsChecked == true,
                UseWebSearch = settings.EnableWebSearch && chkWebSearch.IsChecked == true,
                UseKvRegister = chkKvRegister.IsChecked == true,
                UseClinicSources = settings.EnableClinicSources && chkClinicSources.IsChecked == true,
                MaxResultsPerProvider = 80,
                SpecialtySearchTerms = CreateSpecialtySearchTerms()
            };
        }

        private void SaveLastSearchLocation(string locationText)
        {
            string normalized = string.Join(" ", (locationText ?? "").Split(Array.Empty<char>(), StringSplitOptions.RemoveEmptyEntries));
            if (string.IsNullOrWhiteSpace(normalized) ||
                string.Equals(_settings.OnlineSearch.LastSearchLocationText, normalized, StringComparison.Ordinal))
            {
                return;
            }
            try
            {
                _settings.OnlineSearch.LastSearchLocationText = normalized;
                AppSettingsStore store = new();
                AppSettings current = store.Load();
                current.OnlineSearch.LastSearchLocationText = normalized;
                store.Save(current);
            }
            catch (Exception ex)
            {
                AppendDebug("Letzter Suchort konnte nicht gespeichert werden: " + ex.Message);
            }
        }

        private List<string> CreateSpecialtySearchTerms()
        {
            string specialty = (_settings.OnlineSearch.EditSpecialty ? cmbSpecialty.Text : cmbSpecialtyFixed.SelectedItem as string ?? "")?.Trim() ?? "";
            return specialty.Length > 0 ? new List<string> { specialty } : GetDefaultSpecialtySearchTerms();
        }

        private static List<string> GetDefaultSpecialtySearchTerms() => new()
        {
            "Psychiatrie und Psychotherapie",
            "Neurologie / Psychiatrie",
            "Nervenheilkunde",
            "Neurologie",
            "Psychotherapie",
            "Ärztliche Psychotherapie",
            "Psychologische Psychotherapie",
            "Psychosomatische Medizin und Psychotherapie"
        };

        private int ParseSelectedRadiusKm()
        {
            if (IsNationwideRadiusSelected()) return 0;
            string value = cmbRadius.SelectedItem as string ?? "";
            string numberText = new(value.TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(numberText, out int radius) ? radius : 25;
        }

        private bool IsNationwideRadiusSelected() =>
            string.Equals(cmbRadius.SelectedItem as string, "bundesweit", StringComparison.OrdinalIgnoreCase);

        private static string BuildSelectedSourcesText(OnlineSearchRequest r)
        {
            List<string> sources = new();
            if (r.UseElevenSixteen) sources.Add("116117");
            if (r.UseOpenStreetMap) sources.Add("OpenStreetMap");
            if (r.UseWebSearch) sources.Add("Internetsuche");
            if (r.UseKvRegister) sources.Add("KV-Register");
            if (r.UseClinicSources) sources.Add("Kliniken/Ambulanzen/MVZ");
            return sources.Count == 0 ? "(keine)" : string.Join(", ", sources);
        }

        private static void AppendCandidateNote(SearchResultCandidate candidate, string note)
        {
            if (string.IsNullOrWhiteSpace(candidate.Notes)) candidate.Notes = note;
            else if (!candidate.Notes.Contains(note, StringComparison.OrdinalIgnoreCase)) candidate.Notes += " | " + note;
        }

        private void ShowSearchProgress(OnlineSearchRequest request)
        {
            _progressWindow?.Close();
            _progressWindow = new OnlineSearchProgressWindow();
            _progressWindow.CancelRequested += () => _searchCancellation?.Cancel();
            List<string> steps = new();
            if (request.UseElevenSixteen) steps.Add("116117.de Suche");
            if (request.UseOpenStreetMap) steps.Add("OpenStreetMap-Suche");
            if (request.UseWebSearch) steps.Add("Internetsuche");
            if (request.UseKvRegister) steps.Add("KV-Register-Suche");
            if (request.UseClinicSources) steps.Add("Kliniken/Ambulanzen/MVZ");
            steps.Add("Dublettenprüfung und Infozusammenführung");
            _progressWindow.SetSteps(steps);
            _progressWindow.Show(this);
        }

        private void CloseSearchProgress()
        {
            _progressWindow?.Close();
            _progressWindow = null;
        }

        private void MarkRemainingSearchSources(OnlineSearchRequest request, string status)
        {
            if (request.UseOpenStreetMap) _progressWindow?.UpdateStep("OpenStreetMap-Suche", status);
            if (request.UseWebSearch) _progressWindow?.UpdateStep("Internetsuche", status);
            if (request.UseKvRegister) _progressWindow?.UpdateStep("KV-Register-Suche", status);
            if (request.UseClinicSources) _progressWindow?.UpdateStep("Kliniken/Ambulanzen/MVZ", status);
            _progressWindow?.SetProgress(status == "In Arbeit" ? 45 : 55);
        }

        private void UpdateProviderProgressFromResult(OnlineSearchResult result)
        {
            foreach (SearchProviderResult providerResult in result.ProviderResults)
            {
                string stepName = providerResult.ProviderName switch
                {
                    "OpenStreetMap" => "OpenStreetMap-Suche",
                    "Internetsuche" => "Internetsuche",
                    "KV-Register" => "KV-Register-Suche",
                    _ => providerResult.ProviderName
                };
                _progressWindow?.UpdateStep(stepName, providerResult.Success ? "Fertig" : "Fehler",
                    providerResult.Candidates.Count, providerResult.ErrorMessage);
            }
            if (result.Warnings.Any(warning => warning.Contains("Kliniken/Ambulanzen/MVZ", StringComparison.OrdinalIgnoreCase)))
                _progressWindow?.UpdateStep("Kliniken/Ambulanzen/MVZ", "Nicht implementiert", 0);
            _progressWindow?.SetProgress(70);
        }

        private void AppendDebug(string message) => _debugWindow?.AppendExternalLog(message);

        private void RefreshMap() =>
            _map.ShowCandidates(_results.ToList(), _lastSearchResult.SearchLatitude, _lastSearchResult.SearchLongitude, ParseSelectedRadiusKm());

        private static string BuildStatusText(OnlineSearchResult result)
        {
            string status = $"{result.Candidates.Count} Treffer gefunden.";
            if (result.Warnings.Count > 0) status += " Hinweise: " + string.Join(" | ", result.Warnings.Take(3));
            return status;
        }
    }
}
