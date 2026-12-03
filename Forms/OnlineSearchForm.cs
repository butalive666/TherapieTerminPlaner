using System.ComponentModel;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace TherapieTerminPlaner
{
    public class OnlineSearchForm : Form
    {
        private readonly AppSettings _settings;
        private readonly OnlineSearchService _searchService;
        private readonly MapHtmlGenerator _mapHtmlGenerator = new();
        private readonly GeocodingService _geocodingService = new();
        private readonly DistanceService _distanceService = new();
        private readonly SearchResultMerger _searchResultMerger = new();
        private readonly BindingList<SearchResultCandidate> _results = new();

        private CancellationTokenSource? _searchCancellation;
        private OnlineSearchResult _lastSearchResult = new();
        private ElevenSixteenBrowserSearchForm? _debugForm;
        private OnlineSearchProgressForm? _progressForm;

        private TextBox txtLocation = null!;
        private ComboBox cmbRadius = null!;
        private TextBox txtSearchText = null!;
        private ComboBox cmbSpecialty = null!;
        private CheckBox chkElevenSixteen = null!;
        private CheckBox chkOpenStreetMap = null!;
        private CheckBox chkWebSearch = null!;
        private CheckBox chkKvRegister = null!;
        private CheckBox chkClinicSources = null!;
        private Button btnStartSearch = null!;
        private Button btnCancelSearch = null!;
        private Button btnImportSelected = null!;
        private Button btnImportVisible = null!;
        private DataGridView dgvResults = null!;
        private WebView2 mapView = null!;
        private SplitContainer resultsSplitContainer = null!;
        private Label lblStatus = null!;
        private ProgressBar progressBar = null!;
        private bool _resultSplitterInitialized;

        public List<SearchResultCandidate> SelectedCandidates { get; private set; } = new();

        public OnlineSearchForm(AppSettings settings)
        {
            _settings = settings;
            _searchService = new OnlineSearchService(settings);

            InitializeComponent();
            InitializeGrid();
            Load += OnlineSearchForm_Load;
            Shown += OnlineSearchForm_Shown;
            FormClosed += OnlineSearchForm_FormClosed;
        }

        private void InitializeComponent()
        {
            Text = "Online-Suche";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(1120, 720);
            Size = new Size(1280, 820);

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 232));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

            root.Controls.Add(BuildSearchPanel(), 0, 0);
            root.Controls.Add(BuildResultsPanel(), 0, 1);
            root.Controls.Add(BuildStatusPanel(), 0, 2);
            root.Controls.Add(BuildButtonPanel(), 0, 3);

            Controls.Add(root);
        }

        private Control BuildSearchPanel()
        {
            OnlineSearchSettings settings = _settings.OnlineSearch;
            GroupBox group = new()
            {
                Text = "Suche",
                Dock = DockStyle.Fill,
                Padding = new Padding(10)
            };

            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 6,
                RowCount = 5
            };

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

            txtLocation = new TextBox
            {
                Dock = DockStyle.Fill,
                Text = settings.LastSearchLocationText
            };
            cmbRadius = new ComboBox { Dock = DockStyle.Left, DropDownStyle = ComboBoxStyle.DropDownList, Width = 125 };
            cmbRadius.Items.AddRange(new object[] { "5 km", "10 km", "25 km", "50 km", "100 km", "bundesweit" });
            cmbRadius.SelectedItem = "25 km";

            txtSearchText = new TextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = !settings.EditSearchTerms,
                Text = "ADHS Erwachsene Diagnostik Behandlung"
            };

            cmbSpecialty = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = settings.EditSpecialty ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList,
                Enabled = settings.EditSpecialty
            };
            cmbSpecialty.Items.AddRange(GetDefaultSpecialtySearchTerms().Cast<object>().ToArray());
            cmbSpecialty.SelectedIndex = 0;

            chkElevenSixteen = CreateSourceCheckBox("116117", 95, true);
            chkOpenStreetMap = CreateSourceCheckBox("OpenStreetMap / Overpass", 210, false);
            chkWebSearch = CreateSourceCheckBox("Internetsuche", 130, false);
            chkKvRegister = CreateSourceCheckBox("KV-Register", 120, false);
            chkClinicSources = CreateSourceCheckBox("Kliniken / Ambulanzen / MVZ", 220, false);
            chkOpenStreetMap.Enabled = settings.EnableOpenStreetMap;
            chkWebSearch.Enabled = settings.EnableWebSearch;
            chkKvRegister.Enabled = settings.EnableKvRegister;
            chkClinicSources.Enabled = settings.EnableClinicSources;

            btnStartSearch = new Button { Text = "Suche starten", Width = 130, Height = 30, Margin = new Padding(0, 4, 8, 0) };
            btnCancelSearch = new Button { Text = "Suche abbrechen", Width = 140, Height = 30, Margin = new Padding(0, 4, 8, 0), Enabled = false };

            btnStartSearch.Click += btnStartSearch_Click;
            btnCancelSearch.Click += btnCancelSearch_Click;

            layout.Controls.Add(CreateLabel("PLZ / Ort"), 0, 0);
            layout.Controls.Add(txtLocation, 1, 0);
            layout.Controls.Add(CreateLabel("Radius"), 2, 0);
            layout.Controls.Add(cmbRadius, 3, 0);
            layout.Controls.Add(CreateLabel("Suchbegriffe"), 4, 0);
            layout.Controls.Add(txtSearchText, 5, 0);

            layout.Controls.Add(CreateLabel("Fachrichtung"), 0, 1);
            layout.Controls.Add(cmbSpecialty, 1, 1);
            layout.SetColumnSpan(cmbSpecialty, 5);

            FlowLayoutPanel sourcesPanel = new()
            {
                Dock = DockStyle.Fill,
                WrapContents = true,
                AutoScroll = true,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0, 4, 0, 0)
            };

            sourcesPanel.Controls.AddRange(new Control[]
            {
                chkElevenSixteen,
                chkOpenStreetMap,
                chkWebSearch,
                chkKvRegister,
                chkClinicSources
            });

            layout.Controls.Add(CreateLabel("Quellen"), 0, 2);
            layout.Controls.Add(sourcesPanel, 1, 2);
            layout.SetColumnSpan(sourcesPanel, 5);

            FlowLayoutPanel buttonPanel = new()
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Padding = new Padding(0)
            };

            buttonPanel.Controls.Add(btnStartSearch);
            buttonPanel.Controls.Add(btnCancelSearch);

            layout.Controls.Add(buttonPanel, 1, 3);
            layout.SetColumnSpan(buttonPanel, 5);

            Label hint = new()
            {
                Text = "Hinweis: Quellen ohne konfigurierte Schnittstelle melden eine Warnung und blockieren die Suche nicht.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = SystemColors.GrayText,
                AutoEllipsis = true
            };

            layout.Controls.Add(hint, 1, 4);
            layout.SetColumnSpan(hint, 5);

            group.Controls.Add(layout);

            return group;
        }

        private Control BuildResultsPanel()
        {
            resultsSplitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterWidth = 8
            };

            dgvResults = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoGenerateColumns = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = SystemColors.Window
            };

            dgvResults.CellClick += dgvResults_CellClick;
            dgvResults.CurrentCellDirtyStateChanged += dgvResults_CurrentCellDirtyStateChanged;

            mapView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.White
            };

            Panel listPanel = new()
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(0, 0, 4, 0)
            };

            Panel mapPanel = new()
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(4, 0, 0, 0)
            };

            listPanel.Controls.Add(dgvResults);
            mapPanel.Controls.Add(mapView);

            resultsSplitContainer.Panel1.Controls.Add(listPanel);
            resultsSplitContainer.Panel2.Controls.Add(mapPanel);

            return resultsSplitContainer;
        }

        private Control BuildStatusPanel()
        {
            TableLayoutPanel panel = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1
            };

            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));

            lblStatus = new Label
            {
                Text = "Bereit.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            progressBar = new ProgressBar
            {
                Dock = DockStyle.Fill,
                Style = ProgressBarStyle.Blocks
            };

            panel.Controls.Add(lblStatus, 0, 0);
            panel.Controls.Add(progressBar, 1, 0);

            return panel;
        }

        private Control BuildButtonPanel()
        {
            Panel panel = new() { Dock = DockStyle.Fill };

            btnImportSelected = new Button
            {
                Text = "Ausgewählte übernehmen",
                Size = new Size(175, 30),
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };

            btnImportVisible = new Button
            {
                Text = "Alle sichtbaren übernehmen",
                Size = new Size(190, 30),
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };

            Button btnClose = new()
            {
                Text = "Schließen",
                Size = new Size(105, 30),
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };

            btnImportSelected.Click += btnImportSelected_Click;
            btnImportVisible.Click += btnImportVisible_Click;
            btnClose.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            panel.Controls.Add(btnImportSelected);
            panel.Controls.Add(btnImportVisible);
            panel.Controls.Add(btnClose);
            panel.Resize += (_, _) =>
            {
                btnClose.Location = new Point(panel.Width - btnClose.Width, 8);
                btnImportVisible.Location = new Point(btnClose.Left - btnImportVisible.Width - 8, 8);
                btnImportSelected.Location = new Point(btnImportVisible.Left - btnImportSelected.Width - 8, 8);
            };

            return panel;
        }

        private void InitializeGrid()
        {
            dgvResults.Columns.Clear();

            dgvResults.Columns.Add(new DataGridViewCheckBoxColumn
            {
                DataPropertyName = nameof(SearchResultCandidate.IsSelected),
                HeaderText = "",
                Width = 36
            });

            AddTextColumn(nameof(SearchResultCandidate.Name), "Name", 210);
            AddTextColumn(nameof(SearchResultCandidate.Typ), "Typ", 140);
            AddTextColumn(nameof(SearchResultCandidate.Ort), "Ort", 120);
            AddTextColumn(nameof(SearchResultCandidate.DistanceText), "Entfernung", 95);
            AddTextColumn(nameof(SearchResultCandidate.EmailDisplay), "E-Mail", 160);
            AddTextColumn(nameof(SearchResultCandidate.Telefon), "Telefon", 120);
            AddTextColumn(nameof(SearchResultCandidate.Website), "Website", 170);
            AddTextColumn(nameof(SearchResultCandidate.OpeningHours), "Öffnungszeiten", 150);
            AddTextColumn(nameof(SearchResultCandidate.SourcesText), "Quellen", 160);
            AddTextColumn(nameof(SearchResultCandidate.QualityScore), "Qualität", 70);
            AddTextColumn(nameof(SearchResultCandidate.Notes), "Hinweise", 240);

            dgvResults.DataSource = _results;
        }

        private void AddTextColumn(string propertyName, string headerText, int width)
        {
            dgvResults.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = propertyName,
                HeaderText = headerText,
                Width = width,
                ReadOnly = propertyName != nameof(SearchResultCandidate.IsSelected)
            });
        }

        private async void OnlineSearchForm_Load(object? sender, EventArgs e)
        {
            await InitializeMapAsync();
        }

        private void OnlineSearchForm_Shown(object? sender, EventArgs e)
        {
            BeginInvoke(new Action(SetInitialResultSplitterDistance));
        }

        private void SetInitialResultSplitterDistance()
        {
            if (_resultSplitterInitialized ||
                resultsSplitContainer == null ||
                resultsSplitContainer.IsDisposed ||
                resultsSplitContainer.Width <= 0)
            {
                return;
            }

            const int desiredMinPanelWidth = 160;
            int minDistance = Math.Min(desiredMinPanelWidth, Math.Max(25, resultsSplitContainer.Width / 4));
            int maxDistance = resultsSplitContainer.Width - minDistance;

            if (maxDistance < minDistance)
            {
                return;
            }

            int halfWidth = resultsSplitContainer.Width / 2;

            try
            {
                resultsSplitContainer.SplitterDistance = Math.Clamp(halfWidth, minDistance, maxDistance);
                _resultSplitterInitialized = true;
            }
            catch (InvalidOperationException)
            {
                _resultSplitterInitialized = true;
            }
        }

        private void OnlineSearchForm_FormClosed(object? sender, FormClosedEventArgs e)
        {
            if (_debugForm != null && !_debugForm.IsDisposed)
            {
                _debugForm.Close();
            }

            if (_progressForm != null && !_progressForm.IsDisposed)
            {
                _progressForm.Close();
            }
        }

        private async Task InitializeMapAsync()
        {
            try
            {
                await mapView.EnsureCoreWebView2Async();
                mapView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
                RefreshMap();
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Karte konnte nicht initialisiert werden: " + ex.Message;
            }
        }

        private async void btnStartSearch_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtLocation.Text))
            {
                MessageBox.Show("Bitte gib eine PLZ oder einen Ort ein.", "Online-Suche", MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtLocation.Focus();
                return;
            }

            _searchCancellation?.Cancel();
            _searchCancellation = new CancellationTokenSource();

            btnStartSearch.Enabled = false;
            btnCancelSearch.Enabled = true;
            progressBar.Style = ProgressBarStyle.Marquee;
            lblStatus.Text = "Suche läuft...";
            _results.Clear();
            RefreshMap();

            try
            {
                OnlineSearchRequest request = BuildRequest();

                if (!HasAnySelectedSource(request))
                {
                    MessageBox.Show("Bitte wähle mindestens eine Suchquelle aus.", "Online-Suche", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                SaveLastSearchLocation(request.LocationText);

                ResetDebugFormForNewSearch();
                ShowSearchProgress(request);
                ClearDebug();
                AppendDebug("Online-Suche gestartet.");
                AppendDebug($"Ort/PLZ: {request.LocationText}");
                AppendDebug("Radius: " + GetRadiusDisplayText(request));
                AppendDebug("Quellen: " + BuildSelectedSourcesText(request));
                AppendDebug("Fachrichtung: " + string.Join(", ", request.SpecialtySearchTerms));

                List<SearchResultCandidate> elevenSixteenCandidates = await RunElevenSixteenSearchIfRequestedAsync(
                    request,
                    _searchCancellation.Token);

                if (HasRemainingSearchServiceSources(request))
                {
                    MarkRemainingSearchSources(request, "In Arbeit");

                    Progress<string> progress = new(message =>
                    {
                        lblStatus.Text = message;
                        AppendDebug(message);
                    });

                    _lastSearchResult = await _searchService.SearchAsync(
                        request,
                        progress,
                        _searchCancellation.Token);

                    UpdateProviderProgressFromResult(_lastSearchResult);

                    if (request.Latitude.HasValue)
                    {
                        _lastSearchResult.SearchLatitude = request.Latitude;
                    }

                    if (request.Longitude.HasValue)
                    {
                        _lastSearchResult.SearchLongitude = request.Longitude;
                    }
                }
                else
                {
                    _lastSearchResult = new OnlineSearchResult();
                    AppendDebug("Keine weiteren Suchquellen aktiv. Es wird nur die 116117-Suche betrachtet.");
                    MarkRemainingSearchSources(request, "Übersprungen");
                }

                if (elevenSixteenCandidates.Count > 0)
                {
                    UpdateProgressStep("Dublettenprüfung und Infozusammenführung", "In Arbeit", null);
                    await EnsureRequestLocationGeocodedAsync(request, _searchCancellation.Token);
                    await PrepareElevenSixteenCandidatesAsync(request, elevenSixteenCandidates, _searchCancellation.Token);

                    int beforeMerge = _lastSearchResult.Candidates.Count + elevenSixteenCandidates.Count;
                    _lastSearchResult.Candidates = _searchResultMerger.Merge(
                        _lastSearchResult.Candidates.Concat(elevenSixteenCandidates));
                    _lastSearchResult.DebugMessages.Add($"116117-Assistent: {elevenSixteenCandidates.Count} Kandidat(en) übernommen.");
                    _lastSearchResult.DebugMessages.Add($"Nach Zusammenführung inkl. 116117: {beforeMerge} Kandidat(en) -> {_lastSearchResult.Candidates.Count} Treffer.");
                    _lastSearchResult.Warnings.RemoveAll(warning =>
                        warning.Contains("keine Suchquelle", StringComparison.OrdinalIgnoreCase));
                    UpdateProgressStep("Dublettenprüfung und Infozusammenführung", "Fertig", _lastSearchResult.Candidates.Count);
                }
                else
                {
                    UpdateProgressStep("Dublettenprüfung und Infozusammenführung", "Fertig", _lastSearchResult.Candidates.Count);
                }

                AppendSearchDebug(_lastSearchResult);

                foreach (SearchResultCandidate candidate in _lastSearchResult.Candidates)
                {
                    _results.Add(candidate);
                }

                RefreshMap();

                lblStatus.Text = BuildStatusText(_lastSearchResult);
                SetSearchProgress(100);
                CloseSearchProgress();
            }
            catch (OperationCanceledException)
            {
                lblStatus.Text = "Suche abgebrochen.";
                AppendDebug("Suche abgebrochen.");
                UpdateProgressStep("Dublettenprüfung und Infozusammenführung", "Abgebrochen", null);
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Suche fehlgeschlagen.";
                AppendDebug("Fehler: " + ex.Message);
                UpdateProgressStep("Dublettenprüfung und Infozusammenführung", "Fehler", null, ex.Message);
                MessageBox.Show("Die Online-Suche ist fehlgeschlagen.\n\n" + ex.Message, "Online-Suche", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnStartSearch.Enabled = true;
                btnCancelSearch.Enabled = false;
                progressBar.Style = ProgressBarStyle.Blocks;
                progressBar.Value = 0;
            }
        }

        private void btnCancelSearch_Click(object? sender, EventArgs e)
        {
            _searchCancellation?.Cancel();
        }

        private async Task<List<SearchResultCandidate>> RunElevenSixteenSearchIfRequestedAsync(
            OnlineSearchRequest request,
            CancellationToken cancellationToken)
        {
            if (!request.UseElevenSixteen)
            {
                return new List<SearchResultCandidate>();
            }

            bool debugMode = _settings.OnlineSearch.ShowDebugPanel &&
                _settings.OnlineSearch.DebugElevenSixteenSearch;
            bool showDebugWindow = ShouldShowDebugWindowForRequest(request);

            EnsureDebugForm(
                request,
                force: true,
                showUi: showDebugWindow,
                allowManualControls: debugMode);

            AppendDebug(debugMode
                ? "116117: Debugmodus geöffnet. Bitte Treffer manuell prüfen und übernehmen."
                : "116117: Automatik wird gestartet.");
            lblStatus.Text = debugMode ? "116117-Debugmodus geöffnet..." : "116117-Suche läuft...";
            UpdateProgressStep("116117.de Suche", "In Arbeit", null);
            SetSearchProgress(10);

            ElevenSixteenBrowserSearchForm form = _debugForm!;
            form.ResetCompletion();

            if (debugMode)
            {
                await form.StartAutomationAsync();
                DialogResult debugResult = await form.WaitForCompletionAsync();

                request.UseElevenSixteen = false;

                if (debugResult != DialogResult.OK)
                {
                    AppendDebug("116117: Assistent ohne Übernahme geschlossen.");
                    UpdateProgressStep("116117.de Suche", "Abgebrochen", null);
                    return new List<SearchResultCandidate>();
                }

                UpdateProgressStep("116117.de Suche", "Fertig", form.Candidates.Count);
                SetSearchProgress(35);
                AppendDebug($"116117: {form.Candidates.Count} Treffer aus Webapp-Daten übernommen.");
                return form.Candidates;
            }

            List<SearchResultCandidate> automaticCandidates = await form.RunFullAutomaticSearchAsync(cancellationToken);

            request.UseElevenSixteen = false;
            UpdateProgressStep("116117.de Suche", "Fertig", automaticCandidates.Count);
            SetSearchProgress(35);
            AppendDebug($"116117: {automaticCandidates.Count} Treffer automatisch übernommen.");

            await Task.Yield();
            return automaticCandidates;
        }

        private async Task PrepareElevenSixteenCandidatesAsync(
            OnlineSearchRequest request,
            List<SearchResultCandidate> candidates,
            CancellationToken cancellationToken)
        {
            lblStatus.Text = "116117-Treffer werden geprüft...";
            AppendDebug("116117: Treffer werden geocodiert und für die gemeinsame Liste vorbereitet.");

            foreach (SearchResultCandidate candidate in candidates.ToList())
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!candidate.Latitude.HasValue || !candidate.Longitude.HasValue)
                {
                    await _geocodingService.GeocodeCandidateAsync(candidate, cancellationToken);
                }

                if (request.Latitude.HasValue &&
                    request.Longitude.HasValue &&
                    candidate.Latitude.HasValue &&
                    candidate.Longitude.HasValue)
                {
                    candidate.DistanceKm = _distanceService.CalculateDistanceKm(
                        request.Latitude.Value,
                        request.Longitude.Value,
                        candidate.Latitude.Value,
                        candidate.Longitude.Value);
                }

                if (!candidate.DistanceKm.HasValue)
                {
                    AppendCandidateNote(candidate, "Ohne Koordinate, daher keine sichere Distanzprüfung.");
                }
            }

            int removed = request.IsNationwideSearch
                ? 0
                : candidates.RemoveAll(candidate =>
                    candidate.DistanceKm.HasValue && candidate.DistanceKm.Value > request.RadiusKm);

            if (removed > 0)
            {
                AppendDebug($"116117: {removed} Treffer außerhalb des App-Radius entfernt.");
            }
        }

        private async Task EnsureRequestLocationGeocodedAsync(OnlineSearchRequest request, CancellationToken cancellationToken)
        {
            if (request.Latitude.HasValue && request.Longitude.HasValue)
            {
                return;
            }

            AppendDebug("Suchort wird für 116117-Treffer geocodiert.");
            GeocodingResult? location = await _geocodingService.GeocodeAsync(request.LocationText, cancellationToken);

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

        private static bool HasAnySelectedSource(OnlineSearchRequest request)
        {
            return request.UseElevenSixteen ||
                request.UseOpenStreetMap ||
                request.UseWebSearch ||
                request.UseKvRegister ||
                request.UseClinicSources;
        }

        private static bool HasRemainingSearchServiceSources(OnlineSearchRequest request)
        {
            return request.UseOpenStreetMap ||
                request.UseWebSearch ||
                request.UseKvRegister ||
                request.UseClinicSources;
        }

        private OnlineSearchRequest BuildRequest()
        {
            OnlineSearchSettings settings = _settings.OnlineSearch;
            return new OnlineSearchRequest
            {
                LocationText = txtLocation.Text.Trim(),
                SearchText = txtSearchText.Text.Trim(),
                RadiusKm = ParseSelectedRadiusKm(),
                IsNationwideSearch = IsNationwideRadiusSelected(),
                Bundesland = settings.Bundesland,
                UseElevenSixteen = chkElevenSixteen.Checked,
                UseOpenStreetMap = settings.EnableOpenStreetMap && chkOpenStreetMap.Checked,
                UseWebSearch = settings.EnableWebSearch && chkWebSearch.Checked,
                UseKvRegister = settings.EnableKvRegister && chkKvRegister.Checked,
                UseClinicSources = settings.EnableClinicSources && chkClinicSources.Checked,
                MaxResultsPerProvider = 80,
                SpecialtySearchTerms = CreateSpecialtySearchTerms()
            };
        }

        private void SaveLastSearchLocation(string locationText)
        {
            string normalizedLocation = NormalizeWhitespace(locationText);

            if (string.IsNullOrWhiteSpace(normalizedLocation) ||
                string.Equals(_settings.OnlineSearch.LastSearchLocationText, normalizedLocation, StringComparison.Ordinal))
            {
                return;
            }

            try
            {
                _settings.OnlineSearch.LastSearchLocationText = normalizedLocation;
                Directory.CreateDirectory(AppPaths.DataFolderPath);

                JsonSerializerOptions options = new()
                {
                    WriteIndented = true
                };

                string json = JsonSerializer.Serialize(_settings, options);
                File.WriteAllText(
                    AppPaths.SettingsFilePath,
                    json,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            }
            catch (Exception ex)
            {
                AppendDebug("Letzter Suchort konnte nicht gespeichert werden: " + ex.Message);
            }
        }

        private static string NormalizeWhitespace(string value)
        {
            return string.Join(" ", (value ?? "")
                .Split(Array.Empty<char>(), StringSplitOptions.RemoveEmptyEntries));
        }

        private List<string> CreateSpecialtySearchTerms()
        {
            string specialty = cmbSpecialty.Text.Trim();
            return specialty.Length > 0 ? [specialty] : GetDefaultSpecialtySearchTerms();
        }

        private List<string> GetDefaultSpecialtySearchTerms()
        {
            return new List<string>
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
        }

        private int ParseSelectedRadiusKm()
        {
            if (IsNationwideRadiusSelected())
            {
                return 0;
            }

            string value = cmbRadius.SelectedItem?.ToString() ?? "";
            string numberText = new string(value.TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(numberText, out int radius) ? radius : 25;
        }

        private bool IsNationwideRadiusSelected()
        {
            return string.Equals(cmbRadius.SelectedItem?.ToString(), "bundesweit", StringComparison.OrdinalIgnoreCase);
        }

        private string GetRadiusDisplayText(OnlineSearchRequest request)
        {
            return request.IsNationwideSearch ? "bundesweit" : $"{request.RadiusKm} km";
        }

        private string BuildSelectedSourcesText(OnlineSearchRequest request)
        {
            List<string> sources = new();

            if (request.UseElevenSixteen) sources.Add("116117");
            if (request.UseOpenStreetMap) sources.Add("OpenStreetMap");
            if (request.UseWebSearch) sources.Add("Internetsuche");
            if (request.UseKvRegister) sources.Add("KV-Register");
            if (request.UseClinicSources) sources.Add("Kliniken/Ambulanzen/MVZ");

            return sources.Count == 0 ? "(keine)" : string.Join(", ", sources);
        }

        private static void AppendCandidateNote(SearchResultCandidate candidate, string note)
        {
            if (string.IsNullOrWhiteSpace(candidate.Notes))
            {
                candidate.Notes = note;
                return;
            }

            if (!candidate.Notes.Contains(note, StringComparison.OrdinalIgnoreCase))
            {
                candidate.Notes += " | " + note;
            }
        }

        private void AppendSearchDebug(OnlineSearchResult result)
        {
            AppendDebug("Suchlauf abgeschlossen.");

            foreach (string message in result.DebugMessages)
            {
                AppendDebug(message);
            }

            foreach (string warning in result.Warnings)
            {
                AppendDebug("WARNUNG: " + warning);
            }
        }

        private void ShowSearchProgress(OnlineSearchRequest request)
        {
            if (_progressForm != null && !_progressForm.IsDisposed)
            {
                _progressForm.Close();
            }

            _progressForm = new OnlineSearchProgressForm();
            _progressForm.SetSteps(BuildProgressSteps(request));
            _progressForm.StartPosition = FormStartPosition.Manual;
            _progressForm.Location = new Point(
                Left + (Width - _progressForm.Width) / 2,
                Top + (Height - _progressForm.Height) / 2);
            _progressForm.Show(this);
            _progressForm.Update();
        }

        private List<string> BuildProgressSteps(OnlineSearchRequest request)
        {
            List<string> steps = new();

            if (request.UseElevenSixteen) steps.Add("116117.de Suche");
            if (request.UseOpenStreetMap) steps.Add("OpenStreetMap-Suche");
            if (request.UseWebSearch) steps.Add("Internetsuche");
            if (request.UseKvRegister) steps.Add("KV-Register-Suche");
            if (request.UseClinicSources) steps.Add("Kliniken/Ambulanzen/MVZ");

            steps.Add("Dublettenprüfung und Infozusammenführung");
            return steps;
        }

        private void UpdateProgressStep(string stepName, string status, int? count = null, string note = "")
        {
            if (_progressForm == null || _progressForm.IsDisposed)
            {
                return;
            }

            _progressForm.UpdateStep(stepName, status, count, note);
        }

        private void SetSearchProgress(int percent)
        {
            if (_progressForm == null || _progressForm.IsDisposed)
            {
                return;
            }

            _progressForm.SetProgress(percent);
        }

        private void CloseSearchProgress()
        {
            if (_progressForm == null || _progressForm.IsDisposed)
            {
                _progressForm = null;
                return;
            }

            _progressForm.Close();
            _progressForm = null;
        }

        private void MarkRemainingSearchSources(OnlineSearchRequest request, string status)
        {
            if (request.UseOpenStreetMap) UpdateProgressStep("OpenStreetMap-Suche", status, null);
            if (request.UseWebSearch) UpdateProgressStep("Internetsuche", status, null);
            if (request.UseKvRegister) UpdateProgressStep("KV-Register-Suche", status, null);
            if (request.UseClinicSources) UpdateProgressStep("Kliniken/Ambulanzen/MVZ", status, null);
            SetSearchProgress(status == "In Arbeit" ? 45 : 55);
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

                UpdateProgressStep(
                    stepName,
                    providerResult.Success ? "Fertig" : "Fehler",
                    providerResult.Candidates.Count,
                    providerResult.ErrorMessage);
            }

            if (result.Warnings.Any(warning => warning.Contains("Kliniken/Ambulanzen/MVZ", StringComparison.OrdinalIgnoreCase)))
            {
                UpdateProgressStep("Kliniken/Ambulanzen/MVZ", "Nicht implementiert", 0);
            }

            SetSearchProgress(70);
        }

        private void ClearDebug()
        {
            if (_debugForm != null && !_debugForm.IsDisposed)
            {
                _debugForm.ClearLog();
            }
        }

        private void AppendDebug(string message)
        {
            if (_debugForm == null || _debugForm.IsDisposed)
            {
                return;
            }

            _debugForm.AppendExternalLog(message);
        }

        private bool ShouldShowDebugWindowForRequest(OnlineSearchRequest request)
        {
            return _settings.OnlineSearch.ShowDebugPanel;
        }

        private void EnsureDebugForm(
            OnlineSearchRequest request,
            bool force = false,
            bool showUi = true,
            bool allowManualControls = true)
        {
            if (!force && !_settings.OnlineSearch.ShowDebugPanel)
            {
                return;
            }

            if (_debugForm != null && !_debugForm.IsDisposed)
            {
                return;
            }

            _debugForm = new ElevenSixteenBrowserSearchForm(
                request,
                autoStart: false,
                showAutomationWindows: showUi,
                allowManualControls: allowManualControls)
            {
                Location = showUi
                    ? new Point(Math.Max(0, Left - 640), Top)
                    : new Point(-32000, -32000)
            };

            _debugForm.Show(this);
        }

        private void ResetDebugFormForNewSearch()
        {
            if (_debugForm == null || _debugForm.IsDisposed)
            {
                _debugForm = null;
                return;
            }

            _debugForm.Close();
            _debugForm = null;
        }

        private void RefreshMap()
        {
            if (mapView.CoreWebView2 == null)
            {
                return;
            }

            string html = _mapHtmlGenerator.Generate(
                _results,
                _lastSearchResult.SearchLatitude,
                _lastSearchResult.SearchLongitude,
                ParseSelectedRadiusKm());

            mapView.NavigateToString(html);
        }

        private string BuildStatusText(OnlineSearchResult result)
        {
            string status = $"{result.Candidates.Count} Treffer gefunden.";

            if (result.Warnings.Count > 0)
            {
                status += " Hinweise: " + string.Join(" | ", result.Warnings.Take(3));
            }

            return status;
        }

        private void btnImportSelected_Click(object? sender, EventArgs e)
        {
            SelectedCandidates = _results.Where(candidate => candidate.IsSelected).ToList();

            if (SelectedCandidates.Count == 0)
            {
                MessageBox.Show("Bitte wähle mindestens einen Treffer aus.", "Online-Suche", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void btnImportVisible_Click(object? sender, EventArgs e)
        {
            SelectedCandidates = _results.ToList();

            if (SelectedCandidates.Count == 0)
            {
                MessageBox.Show("Es gibt keine sichtbaren Treffer zum Übernehmen.", "Online-Suche", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void dgvResults_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }

            FocusMapMarker(e.RowIndex);
        }

        private void dgvResults_CurrentCellDirtyStateChanged(object? sender, EventArgs e)
        {
            if (dgvResults.IsCurrentCellDirty)
            {
                dgvResults.CommitEdit(DataGridViewDataErrorContexts.Commit);
            }
        }

        private void FocusMapMarker(int rowIndex)
        {
            if (mapView.CoreWebView2 == null || rowIndex < 0)
            {
                return;
            }

            mapView.CoreWebView2.ExecuteScriptAsync($"focusMarker({rowIndex});");
        }

        private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string json = e.WebMessageAsJson;

                if (!json.Contains("marker-click", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                int indexPosition = json.IndexOf("\"index\":", StringComparison.OrdinalIgnoreCase);

                if (indexPosition < 0)
                {
                    return;
                }

                string numberText = new string(json
                    .Skip(indexPosition + 8)
                    .TakeWhile(ch => char.IsDigit(ch))
                    .ToArray());

                if (!int.TryParse(numberText, out int rowIndex) ||
                    rowIndex < 0 ||
                    rowIndex >= dgvResults.Rows.Count)
                {
                    return;
                }

                dgvResults.ClearSelection();
                dgvResults.Rows[rowIndex].Selected = true;
                dgvResults.CurrentCell = dgvResults.Rows[rowIndex].Cells[1];
            }
            catch
            {
                // Marker-Klicks sind nur eine Komfortfunktion.
            }
        }

        private Label CreateLabel(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private CheckBox CreateSourceCheckBox(string text, int width, bool isChecked)
        {
            return new CheckBox
            {
                Text = text,
                Width = width,
                Height = 28,
                Checked = isChecked,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 0, 10, 4)
            };
        }
    }
}

