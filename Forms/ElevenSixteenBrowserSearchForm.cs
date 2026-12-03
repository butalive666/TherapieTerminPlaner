using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace TherapieTerminPlaner
{
    public class ElevenSixteenBrowserSearchForm : Form
    {
        private const string SearchUrl = "https://arztsuche.116117.de/";
        private static readonly string[] KnownSpecialtyTerms =
        {
            "Psychosomatische Medizin und Psychotherapie",
            "Psychiatrie und Psychotherapie",
            "Neurologie / Psychiatrie",
            "Ärztliche Psychotherapie",
            "Psychologische Psychotherapie",
            "Nervenheilkunde",
            "Psychotherapie",
            "Psychiatrie",
            "Neurologie"
        };

        private readonly OnlineSearchRequest _request;
        private readonly BindingList<SearchResultCandidate> _candidates = new();
        private readonly HashSet<string> _sourceIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _debugMessages = new();
        private readonly bool _autoStart;
        private readonly bool _showAutomationWindows;
        private readonly bool _allowManualControls;
        private TaskCompletionSource<DialogResult> _completion = new();
        private bool _acceptFilteredSearchResponses;
        private int _ignoredPreFilterResponses;
        private int _pendingDataResponses;
        private int _receivedFilteredDataResponses;
        private bool _isFullAutomaticRun;
        private bool _isClosing;
        private Task _browserInitializationTask = Task.CompletedTask;

        private ElevenSixteenWebViewForm? webViewForm;
        private WebView2 browser = null!;
        private TextBox txtLog = null!;
        private Button btnAutoFill = null!;
        private Button btnReadPage = null!;
        private Button btnUseResults = null!;

        public List<SearchResultCandidate> Candidates { get; private set; } = new();
        public IReadOnlyList<string> DebugMessages => _debugMessages;

        public ElevenSixteenBrowserSearchForm(
            OnlineSearchRequest request,
            bool autoStart = true,
            bool showAutomationWindows = true,
            bool allowManualControls = true)
        {
            _request = request;
            _autoStart = autoStart;
            _showAutomationWindows = showAutomationWindows;
            _allowManualControls = allowManualControls;

            InitializeComponent();
            Load += ElevenSixteenBrowserSearchForm_Load;
            Shown += ElevenSixteenBrowserSearchForm_Shown;
            FormClosing += ElevenSixteenBrowserSearchForm_FormClosing;
        }

        private void InitializeComponent()
        {
            Text = "116117-Suche";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(680, 620);
            Size = new Size(760, 820);
            ShowInTaskbar = _showAutomationWindows;
            Opacity = _showAutomationWindows ? 1 : 0;

            Controls.Add(BuildControlPanel());
        }

        private Control BuildControlPanel()
        {
            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10),
                ColumnCount = 1,
                RowCount = 2
            };

            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));

            SplitContainer contentSplit = new()
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal
            };

            contentSplit.HandleCreated += (_, _) => ConfigureStatusSplitter(contentSplit);
            contentSplit.SizeChanged += (_, _) => ConfigureStatusSplitter(contentSplit);

            contentSplit.Panel1.Controls.Add(BuildSearchControlPanel());
            contentSplit.Panel2.Controls.Add(BuildStatusPanel());
            root.Controls.Add(contentSplit, 0, 0);
            root.Controls.Add(BuildBottomButtons(), 0, 1);

            return root;
        }

        private Control BuildSearchControlPanel()
        {
            TableLayoutPanel panel = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };

            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Label requestInfo = new()
            {
                Dock = DockStyle.Fill,
                Text = $"Ort: {_request.LocationText}{Environment.NewLine}Fachrichtung: {BuildSpecialtyText()}",
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Padding = new Padding(4, 0, 4, 0)
            };

            Panel actionPanel = new()
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8)
            };

            TableLayoutPanel actionLayout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };

            actionLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            actionLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Label actionTitle = new()
            {
                Dock = DockStyle.Fill,
                Text = "116117-Suche",
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font(Font, FontStyle.Bold)
            };

            TableLayoutPanel buttonLayout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 4, 0, 0)
            };

            buttonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            buttonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));

            btnAutoFill = CreateButton("Automatik starten", 150);
            btnReadPage = CreateButton("Treffer aus Seite lesen", 170);
            btnAutoFill.Dock = DockStyle.Fill;
            btnReadPage.Dock = DockStyle.Fill;
            btnAutoFill.Enabled = _allowManualControls;
            btnReadPage.Enabled = _allowManualControls;

            btnAutoFill.Click += async (_, _) => await RunAutomationAsync();
            btnReadPage.Click += async (_, _) => await ReadVisiblePageAsync();

            buttonLayout.Controls.Add(btnAutoFill, 0, 0);
            buttonLayout.Controls.Add(btnReadPage, 1, 0);

            actionLayout.Controls.Add(actionTitle, 0, 0);
            actionLayout.Controls.Add(buttonLayout, 0, 1);
            actionPanel.Controls.Add(actionLayout);

            panel.Controls.Add(requestInfo, 0, 0);
            panel.Controls.Add(actionPanel, 0, 1);
            panel.Controls.Add(BuildOpenStreetMapPanel(), 0, 2);

            return panel;
        }

        private Control BuildOpenStreetMapPanel()
        {
            Panel openStreetMapPanel = new()
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8),
                Margin = new Padding(0, 8, 0, 0)
            };

            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Label title = new()
            {
                Dock = DockStyle.Fill,
                Text = "Übernahme",
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font(Font, FontStyle.Bold)
            };

            FlowLayoutPanel buttons = new()
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };

            btnUseResults = CreateButton("Treffer übernehmen", 170);
            btnUseResults.Enabled = false;
            btnUseResults.Click += async (_, _) => await FinishWithCollectedCandidatesAsync();

            buttons.Controls.Add(btnUseResults);
            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(buttons, 0, 1);
            openStreetMapPanel.Controls.Add(layout);

            return openStreetMapPanel;
        }

        private Control BuildStatusPanel()
        {
            TableLayoutPanel statusPanel = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 1
            };

            statusPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            txtLog = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font(FontFamily.GenericMonospace, 9f)
            };

            statusPanel.Controls.Add(txtLog, 0, 0);

            return statusPanel;
        }

        private Control BuildBottomButtons()
        {
            TableLayoutPanel bottomButtons = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 1,
                Padding = new Padding(0, 8, 0, 0)
            };

            bottomButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            Button btnCancel = CreateButton("Abbrechen", 10);
            btnCancel.Dock = DockStyle.Fill;

            btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                _completion.TrySetResult(DialogResult.Cancel);
                SetStatusText("116117-Schritt wurde abgebrochen.");
                Close();
            };

            bottomButtons.Controls.Add(btnCancel, 0, 0);

            return bottomButtons;
        }

        private void ConfigureStatusSplitter(SplitContainer split)
        {
            if (split.IsDisposed || split.Height <= split.SplitterWidth + 4)
            {
                return;
            }

            try
            {
                int availableHeight = split.Height - split.SplitterWidth;
                int panel1Min = availableHeight >= 420 ? 250 : Math.Max(80, availableHeight / 2);
                int panel2Min = availableHeight >= 320 ? 140 : Math.Max(40, availableHeight / 3);

                if (panel1Min + panel2Min >= availableHeight)
                {
                    panel1Min = Math.Max(20, availableHeight / 3);
                    panel2Min = Math.Max(20, availableHeight / 3);
                }

                split.Panel1MinSize = panel1Min;
                split.Panel2MinSize = panel2Min;

                int desiredDistance = Math.Max(panel1Min, Math.Min(290, availableHeight - panel2Min));
                int maxDistance = availableHeight - panel2Min;

                if (desiredDistance >= panel1Min && desiredDistance <= maxDistance)
                {
                    split.SplitterDistance = desiredDistance;
                }
            }
            catch (InvalidOperationException)
            {
            }
            catch (ArgumentException)
            {
            }
        }

        private Button CreateButton(string text, int width)
        {
            return new Button
            {
                Text = text,
                Width = width,
                Height = 30,
                Margin = new Padding(0, 4, 8, 4)
            };
        }

        private async void ElevenSixteenBrowserSearchForm_Load(object? sender, EventArgs e)
        {
            _browserInitializationTask = InitializeBrowserAsync();
            await _browserInitializationTask;
        }

        private async void ElevenSixteenBrowserSearchForm_Shown(object? sender, EventArgs e)
        {
            await Task.Delay(300);
            if (IsClosingOrDisposed())
            {
                return;
            }

            if (_autoStart)
            {
                await RunAutomationAsync();
            }
        }

        private void ElevenSixteenBrowserSearchForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            _isClosing = true;
            _completion.TrySetResult(DialogResult == DialogResult.None ? DialogResult.Cancel : DialogResult);

            if (browser != null && !browser.IsDisposed && browser.CoreWebView2 != null)
            {
                browser.CoreWebView2.WebResourceResponseReceived -= CoreWebView2_WebResourceResponseReceived;
                browser.CoreWebView2.WebMessageReceived -= CoreWebView2_WebMessageReceived;
                browser.CoreWebView2.NewWindowRequested -= CoreWebView2_NewWindowRequested;
            }

            if (webViewForm != null && !webViewForm.IsDisposed)
            {
                webViewForm.Close();
            }
        }

        public void ClearLog()
        {
            _debugMessages.Clear();

            if (IsClosingOrDisposed() || txtLog.IsDisposed)
            {
                return;
            }

            try
            {
                if (txtLog.InvokeRequired)
                {
                    txtLog.BeginInvoke(new Action(ClearLog));
                    return;
                }

                txtLog.Clear();
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        public void AppendExternalLog(string message)
        {
            AppendLog(message);
        }

        public void SetExternalStatus(string message)
        {
            SetStatusText(message);
        }

        public void ResetCompletion()
        {
            _completion = new TaskCompletionSource<DialogResult>();
        }

        public Task<DialogResult> WaitForCompletionAsync()
        {
            return _completion.Task;
        }

        public Task StartAutomationAsync()
        {
            return RunAutomationAsync();
        }

        public async Task<List<SearchResultCandidate>> RunFullAutomaticSearchAsync(CancellationToken cancellationToken)
        {
            ResetCompletion();
            SetButtonsEnabled(false);
            _isFullAutomaticRun = true;

            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                AppendLog("116117-Automatiklauf startet.");
                await EnsureBrowserReadyForAutomationAsync(cancellationToken);
                await RunAutomationAsync();

                cancellationToken.ThrowIfCancellationRequested();
                await WaitForFilteredDataResponsesAsync(cancellationToken);

                Candidates = _candidates.ToList();
                AppendLog($"116117-Automatiklauf abgeschlossen: {Candidates.Count} Treffer.");
                SetStatusText($"{Candidates.Count} 116117-Treffer automatisch übernommen.");
                DialogResult = Candidates.Count > 0 ? DialogResult.OK : DialogResult.Cancel;
                _completion.TrySetResult(DialogResult);

                return Candidates;
            }
            finally
            {
                _isFullAutomaticRun = false;
                SetButtonsEnabled(_allowManualControls);
            }
        }

        private async Task InitializeBrowserAsync()
        {
            try
            {
                EnsureWebViewWindow();
                await browser.EnsureCoreWebView2Async();
                browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
                browser.CoreWebView2.Settings.AreDevToolsEnabled = true;
                browser.CoreWebView2.WebResourceResponseReceived += CoreWebView2_WebResourceResponseReceived;
                browser.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
                browser.CoreWebView2.NewWindowRequested += CoreWebView2_NewWindowRequested;
                browser.CoreWebView2.Navigate(SearchUrl);
                AppendLog("116117-Seite wird geladen.");
            }
            catch (Exception ex)
            {
                AppendLog("WebView2 konnte nicht gestartet werden: " + ex.Message);
                SetStatusText("WebView2-Fehler.");
            }
        }

        private async Task EnsureBrowserReadyForAutomationAsync(CancellationToken cancellationToken)
        {
            EnsureWebViewWindow();

            try
            {
                await _browserInitializationTask;
            }
            catch (Exception ex)
            {
                AppendLog("116117-WebView-Initialisierung meldete einen Fehler: " + ex.Message);
            }

            DateTime end = DateTime.Now.AddSeconds(45);
            string lastState = "";

            while (DateTime.Now < end)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (IsBrowserUnavailable())
                {
                    await Task.Delay(250, cancellationToken);
                    continue;
                }

                string script = """
                    (function() {
                        const visible = el => {
                            if (!el) return false;
                            const style = getComputedStyle(el);
                            const rect = el.getBoundingClientRect();
                            return style.display !== 'none' &&
                                style.visibility !== 'hidden' &&
                                rect.width > 0 &&
                                rect.height > 0;
                        };

                        const bodyText = (document.body?.innerText || '').toLowerCase();
                        const inputs = Array.from(document.querySelectorAll('input, textarea, [contenteditable="true"]'))
                            .filter(visible);
                        const inputDescriptions = inputs.map(input => [
                            input.getAttribute('aria-label'),
                            input.getAttribute('placeholder'),
                            input.getAttribute('name'),
                            input.id,
                            input.closest('label')?.innerText,
                            input.parentElement?.innerText
                        ].filter(Boolean).join(' ').toLowerCase());

                        const hasLocationInput = inputDescriptions.some(text =>
                            text.includes('ort') ||
                            text.includes('plz') ||
                            text.includes('standort') ||
                            text.includes('adresse'));
                        const hasSearchButton = Array.from(document.querySelectorAll('button, a, [role="button"]'))
                            .filter(visible)
                            .some(el => /suchen|suche starten|finden/i.test(el.innerText || el.getAttribute('aria-label') || ''));
                        const has116117Text = bodyText.includes('arzt') ||
                            bodyText.includes('psychotherapeut') ||
                            bodyText.includes('116117');

                        return JSON.stringify({
                            readyState: document.readyState,
                            inputCount: inputs.length,
                            hasLocationInput,
                            hasSearchButton,
                            has116117Text,
                            url: location.href
                        });
                    })();
                    """;

                string? json = await ExecuteScriptWithTimeoutAsync(script, 5000);

                if (!string.IsNullOrWhiteSpace(json))
                {
                    string decoded = DecodeJsonString(json);
                    lastState = decoded;

                    try
                    {
                        using JsonDocument document = JsonDocument.Parse(decoded);
                        JsonElement root = document.RootElement;
                        bool hasLocationInput = root.TryGetProperty("hasLocationInput", out JsonElement locationElement) &&
                            locationElement.GetBoolean();
                        bool hasSearchButton = root.TryGetProperty("hasSearchButton", out JsonElement searchElement) &&
                            searchElement.GetBoolean();
                        bool has116117Text = root.TryGetProperty("has116117Text", out JsonElement textElement) &&
                            textElement.GetBoolean();

                        if (hasLocationInput && hasSearchButton && has116117Text)
                        {
                            AppendLog("116117-Seite ist bereit für die Automatik.");
                            await Task.Delay(600, cancellationToken);
                            return;
                        }
                    }
                    catch (JsonException)
                    {
                    }
                }

                await Task.Delay(350, cancellationToken);
            }

            AppendLog("116117-Seite war nach Wartezeit nicht sicher bereit. Letzter Zustand: " + lastState);
        }

        private void EnsureWebViewWindow()
        {
            if (webViewForm != null && !webViewForm.IsDisposed)
            {
                PositionWebViewWindow(webViewForm);

                if (!webViewForm.Visible)
                {
                    webViewForm.Show(this);
                }

                if (_showAutomationWindows)
                {
                    webViewForm.Activate();
                }

                browser = webViewForm.Browser;
                return;
            }

            webViewForm = new ElevenSixteenWebViewForm();
            webViewForm.ShowInTaskbar = _showAutomationWindows;
            webViewForm.Opacity = _showAutomationWindows ? 1 : 0;
            PositionWebViewWindow(webViewForm);
            webViewForm.FormClosed += (_, _) =>
            {
                if (!_isClosing)
                {
                    AppendLog("116117-Webansicht wurde geschlossen.");
                }
            };

            browser = webViewForm.Browser;
            webViewForm.Show(this);
        }

        private void PositionWebViewWindow(Form window)
        {
            if (!_showAutomationWindows)
            {
                window.StartPosition = FormStartPosition.Manual;
                window.Location = new Point(-32000, -32000);
                return;
            }

            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int gap = 18;
            int x = Right + gap;
            int y = Top;

            if (x + window.Width > workingArea.Right)
            {
                x = Left - window.Width - gap;
            }

            if (x < workingArea.Left)
            {
                x = Math.Min(workingArea.Right - window.Width, workingArea.Left + gap);
            }

            if (y + window.Height > workingArea.Bottom)
            {
                y = Math.Max(workingArea.Top, workingArea.Bottom - window.Height);
            }

            window.Location = new Point(Math.Max(workingArea.Left, x), Math.Max(workingArea.Top, y));
        }

        private void PrepareWebViewForAutomation()
        {
            if (webViewForm == null || webViewForm.IsDisposed)
            {
                return;
            }

            Size compactSize = webViewForm.MinimumSize;

            if (webViewForm.Size != compactSize)
            {
                webViewForm.Size = compactSize;
                PositionWebViewWindow(webViewForm);
                AppendLog("116117-Webansicht wurde für die Automatik auf die kompakte Ansicht gesetzt.");
            }
        }

        private async Task RunAutomationAsync()
        {
            if (IsClosingOrDisposed())
            {
                return;
            }

            EnsureWebViewWindow();
            PrepareWebViewForAutomation();

            if (IsBrowserUnavailable())
            {
                return;
            }

            await EnsureBrowserReadyForAutomationAsync(CancellationToken.None);
            SetButtonsEnabled(false);

            try
            {
                _acceptFilteredSearchResponses = false;
                _ignoredPreFilterResponses = 0;
                _pendingDataResponses = 0;
                _receivedFilteredDataResponses = 0;
                _candidates.Clear();
                _sourceIds.Clear();
                btnUseResults.Enabled = false;
                AppendLog("Automatik startet. Erst Ort suchen, dann Filter öffnen, Fachrichtung und bundesweit setzen.");

                string script = BuildAutomationScript();
                string json = await browser.CoreWebView2.ExecuteScriptAsync(script);
                string message = DecodeJsonString(json);
                AppendLog(string.IsNullOrWhiteSpace(message) ? "Automatik ausgeführt." : message);
                SetStatusText("Automatik ausgeführt. Warte auf Ergebnisdaten...");

                if (message.Contains("danach:", StringComparison.OrdinalIgnoreCase) &&
                    !message.Contains("nicht aktualisiert", StringComparison.OrdinalIgnoreCase))
                {
                    AppendLog("Gefilterte Ergebnisse sind sichtbar. Bitte jetzt mit \"Treffer aus Seite lesen\" auslesen.");
                    SetStatusText("116117-Ergebnisse bereit zum Auslesen.");
                }
                else
                {
                    AppendLog("116117-Automatik wurde nicht vollständig aktualisiert. Bitte Ergebnisseite prüfen.");
                    SetStatusText("116117-Automatik prüfen.");
                }
            }
            catch (Exception ex)
            {
                AppendLog("Automatik fehlgeschlagen: " + ex.Message);
                SetStatusText("Automatik fehlgeschlagen.");
            }
            finally
            {
                SetButtonsEnabled(_allowManualControls);
            }
        }

        private string BuildAutomationScript()
        {
            string location = JsonSerializer.Serialize(_request.LocationText);
            string specialties = JsonSerializer.Serialize(SelectPreferredSpecialties());

            return $$"""
                (async function() {
                    const locationText = {{location}};
                    const specialties = {{specialties}};
                    const wait = ms => new Promise(resolve => setTimeout(resolve, ms));

                    function isVisible(el) {
                        if (!el) return false;
                        const style = getComputedStyle(el);
                        const rect = el.getBoundingClientRect();
                        return style.visibility !== 'hidden' && style.display !== 'none' && rect.width > 0 && rect.height > 0;
                    }

                    function describe(el) {
                        const parts = [
                            el.getAttribute('aria-label'),
                            el.getAttribute('placeholder'),
                            el.getAttribute('name'),
                            el.id,
                            el.closest('label')?.innerText,
                            el.parentElement?.innerText
                        ];
                        return parts.filter(Boolean).join(' ').toLowerCase();
                    }

                    function candidateInputs() {
                        return Array.from(document.querySelectorAll('input, textarea, [contenteditable="true"]')).filter(isVisible);
                    }

                    function findInput(words) {
                        const inputs = candidateInputs();
                        let best = null;
                        let bestScore = -1;
                        for (const input of inputs) {
                            const text = describe(input);
                            let score = 0;
                            for (const word of words) {
                                if (text.includes(word)) score += 5;
                            }
                            if ((input.value || '').length === 0) score += 1;
                            if (score > bestScore) {
                                best = input;
                                bestScore = score;
                            }
                        }
                        return bestScore > 0 ? best : null;
                    }

                    function setNativeValue(el, value) {
                        if (el.isContentEditable) {
                            el.textContent = value;
                            return;
                        }

                        const setter = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')?.set;
                        if (setter && el instanceof HTMLInputElement) {
                            setter.call(el, value);
                            return;
                        }

                        el.value = value;
                    }

                    function dispatchTextEvents(el, data) {
                        el.dispatchEvent(new InputEvent('input', { bubbles: true, inputType: 'insertText', data: data || '' }));
                        el.dispatchEvent(new Event('change', { bubbles: true }));
                        el.dispatchEvent(new KeyboardEvent('keyup', { bubbles: true, key: data || '' }));
                    }

                    async function setValue(el, value) {
                        el.focus();
                        setNativeValue(el, '');
                        dispatchTextEvents(el, '');
                        await wait(120);

                        let typed = '';
                        for (const char of value) {
                            typed += char;
                            setNativeValue(el, typed);
                            dispatchTextEvents(el, char);
                            await wait(35);
                        }
                    }

                    function normalize(value) {
                        return (value || '').trim().toLowerCase().replace(/\s+/g, ' ');
                    }

                    function isUnsafeLink(el) {
                        const link = el.closest ? el.closest('a') : null;
                        const href = normalize((link || el).getAttribute?.('href') || '');
                        const text = normalize(el.innerText || el.textContent || el.getAttribute?.('aria-label') || '');

                        return href.startsWith('mailto:') ||
                            href.startsWith('tel:') ||
                            href.includes('mailto:') ||
                            href.includes('tel:') ||
                            text.includes('@') ||
                            text.includes('e-mail') ||
                            text.includes('email') ||
                            text.includes('pdf') ||
                            text.includes('download') ||
                            text.includes('drucken');
                    }

                    function pressEnter(el) {
                        el.focus();
                        el.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, cancelable: true, key: 'Enter', code: 'Enter', which: 13, keyCode: 13 }));
                        el.dispatchEvent(new KeyboardEvent('keypress', { bubbles: true, cancelable: true, key: 'Enter', code: 'Enter', which: 13, keyCode: 13 }));
                        el.dispatchEvent(new KeyboardEvent('keyup', { bubbles: true, cancelable: true, key: 'Enter', code: 'Enter', which: 13, keyCode: 13 }));
                    }

                    function findMatchingOption(text) {
                        const normalized = normalize(text);
                        const selectors = [
                            '[role="option"]',
                            '[role="listbox"] *',
                            'li',
                            'button',
                            'a',
                            '.v-list-item',
                            '[class*="suggest"]',
                            '[class*="autocomplete"]',
                            '[class*="dropdown"]'
                        ];

                        const nodes = Array.from(document.querySelectorAll(selectors.join(',')))
                            .filter(isVisible)
                            .filter(el => !isUnsafeLink(el))
                            .filter(el => !el.querySelector('input, textarea'))
                            .map(el => ({ el: el, text: normalize(el.innerText || el.textContent || el.getAttribute('aria-label') || '') }))
                            .filter(item => item.text.length > 0)
                            .filter(item => item.text.includes(normalized) || normalized.includes(item.text))
                            .sort((left, right) => {
                                const leftExact = left.text === normalized ? 0 : 1;
                                const rightExact = right.text === normalized ? 0 : 1;
                                if (leftExact !== rightExact) return leftExact - rightExact;
                                return left.text.length - right.text.length;
                            });

                        return nodes.length > 0 ? nodes[0] : null;
                    }

                    async function selectSuggestion(text, timeoutMs) {
                        const end = Date.now() + timeoutMs;

                        while (Date.now() < end) {
                            const match = findMatchingOption(text);

                            if (match) {
                                match.el.scrollIntoView({ block: 'center', inline: 'nearest' });
                                await wait(120);
                                match.el.click();
                                await wait(700);
                                return match.text;
                            }

                            await wait(150);
                        }

                        return '';
                    }

                    async function selectSuggestionOrEnter(input, text, timeoutMs) {
                        const selectedText = await selectSuggestion(text, timeoutMs);

                        if (selectedText) {
                            return selectedText;
                        }

                        input.focus();
                        input.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowDown' }));
                        await wait(150);
                        pressEnter(input);
                        await wait(700);
                        return '';
                    }

                    function clickMatchingText(text) {
                        const node = findMatchingOption(text)?.el;
                        if (node) {
                            node.click();
                            return true;
                        }
                        return false;
                    }

                    function findSearchButton() {
                        return Array.from(document.querySelectorAll('button, a, [role="button"]'))
                            .filter(isVisible)
                            .filter(el => !isUnsafeLink(el))
                            .find(el => /suchen|suche starten|finden/i.test(el.innerText || el.getAttribute('aria-label') || '')) || null;
                    }

                    function countVisibleResultHints() {
                        const blocks = Array.from(document.querySelectorAll('article, section, li, .card, [class*="result"], [class*="arzt"], [class*="praxis"]'))
                            .filter(isVisible)
                            .map(el => (el.innerText || '').trim())
                            .filter(text => text.length > 40)
                            .filter(text => /\b\d{5}\b/.test(text) || /@/.test(text) || /tel|telefon|praxis|sprechzeiten/i.test(text));

                        return blocks.length;
                    }

                    function findVisibleResultStatus() {
                        const bodyText = normalize(document.body?.innerText || '');
                        const resultCount = countVisibleResultHints();
                        const filter = findFilterButton();

                        const explicitCount = bodyText.match(/[>≥]?\s*(\d+)\s*(treffer|ergebnisse|suchergebnisse)/);
                        const resultPhrase = /(treffer|ergebnisse|suchergebnisse)\s+gefunden|gefunden\s+im\s+umkreis|im\s+umkreis\s+von\s+\d+\s*km/.test(bodyText);
                        const noResults = /keine treffer|keine ergebnisse|0\s*(treffer|ergebnisse|suchergebnisse)/.test(bodyText);

                        return {
                            resultCount,
                            filterText: filter?.text || '',
                            explicitText: explicitCount ? explicitCount[0] : (resultPhrase ? 'Ergebnisse gefunden' : ''),
                            hasFilter: !!filter,
                            hasStableResults: resultCount > 0 || !!explicitCount || resultPhrase || noResults,
                            noResults
                        };
                    }

                    function getLocationResultText() {
                        const bodyText = normalize(document.body?.innerText || '');
                        const match = bodyText.match(/[>≥]?\s*\d+\s*(treffer|ergebnisse|suchergebnisse)\s+gefunden\s+im\s+umkreis(?:\s+von\s+\d+\s*km)?/);

                        if (match) {
                            return match[0];
                        }

                        if (/gefunden\s+im\s+umkreis/.test(bodyText)) {
                            return 'gefunden im Umkreis';
                        }

                        if (/im\s+umkreis\s+von\s+\d+\s*km/.test(bodyText) && /(treffer|ergebnisse|suchergebnisse)/.test(bodyText)) {
                            return 'Ergebnisse im Umkreis';
                        }

                        if (/keine treffer|keine ergebnisse|0\s*(treffer|ergebnisse|suchergebnisse)/.test(bodyText)) {
                            return 'keine Treffer';
                        }

                        return '';
                    }

                    async function waitForLocationResultText(timeoutMs) {
                        const end = Date.now() + timeoutMs;
                        let lastText = '';
                        let stableHits = 0;

                        while (Date.now() < end) {
                            const text = getLocationResultText();

                            if (text) {
                                stableHits = text === lastText ? stableHits + 1 : 1;
                                lastText = text;

                                if (stableHits >= 2) {
                                    return text;
                                }
                            } else {
                                stableHits = 0;
                                lastText = '';
                            }

                            await wait(250);
                        }

                        return '';
                    }

                    async function waitForResults(timeoutMs) {
                        const end = Date.now() + timeoutMs;
                        let lastStatus = null;
                        let stableHits = 0;

                        while (Date.now() < end) {
                            const status = findVisibleResultStatus();
                            const sameAsLast = lastStatus &&
                                status.resultCount === lastStatus.resultCount &&
                                status.filterText === lastStatus.filterText &&
                                status.explicitText === lastStatus.explicitText &&
                                status.hasFilter === lastStatus.hasFilter;

                            stableHits = sameAsLast ? stableHits + 1 : 1;
                            lastStatus = status;

                            if (status.hasStableResults && status.hasFilter && stableHits >= 2) {
                                return status.noResults
                                    ? `keine Treffer bestätigt, Filter: ${status.filterText || 'sichtbar'}`
                                    : `${status.resultCount || status.explicitText || 'Treffer'} bestätigt, Filter: ${status.filterText || 'sichtbar'}`;
                            }

                            await wait(250);
                        }

                        if (lastStatus?.hasStableResults) {
                            return `Ergebnisstatus unvollständig: ${lastStatus.resultCount || lastStatus.explicitText || 'Treffertext'}, Filter: ${lastStatus.filterText || 'nicht sichtbar'}`;
                        }

                        return 'keine sicheren Ergebnishinweise';
                    }

                    function scoreNationwideControl(el) {
                        const text = normalize([
                            el.innerText,
                            el.textContent,
                            el.getAttribute('aria-label'),
                            el.getAttribute('placeholder'),
                            el.getAttribute('name'),
                            el.id,
                            el.closest('label')?.innerText,
                            el.parentElement?.innerText
                        ].filter(Boolean).join(' '));

                        let score = 0;
                        if (text.includes('bundesweit')) score += 8;
                        if (text.includes('umkreis')) score += 7;
                        if (text.includes('radius')) score += 7;
                        if (text.includes('entfernung')) score += 5;
                        if (text.includes('km')) score += 4;
                        if (text.includes('5') || text.includes('10') || text.includes('25') || text.includes('50') || text.includes('100')) score += 2;

                        return score;
                    }

                    function scoreFilterButton(el) {
                        const text = normalize([
                            el.innerText,
                            el.textContent,
                            el.getAttribute('aria-label'),
                            el.getAttribute('title'),
                            el.id,
                            el.className
                        ].filter(Boolean).join(' '));

                        let score = 0;
                        if (/^filter\s*(\(\s*\d+\s*\))?$/.test(text)) score += 30;
                        if (/filter\s*\(\s*\d+\s*\)/.test(text)) score += 28;
                        if (text.includes('filter')) score += 14;
                        if (text.includes('suchfilter')) score += 14;
                        if (text.includes('umkreis')) score += 7;
                        if (text.includes('entfernung')) score += 6;
                        if (text.includes('radius')) score += 6;
                        if (text.includes('einstellungen')) score += 5;
                        if (text.includes('anpassen')) score += 4;
                        if (text.includes('ändern') || text.includes('aendern')) score += 4;
                        if (text.includes('pdf') || text.includes('download') || text.includes('drucken')) score -= 20;
                        if (text.includes('suchen') || text.includes('suche starten')) score -= 8;

                        return score;
                    }

                    function findFilterButton() {
                        const candidates = Array.from(document.querySelectorAll('button, a, [role="button"], [tabindex]'))
                            .filter(isVisible)
                            .filter(el => !isUnsafeLink(el))
                            .map(el => ({ el: el, score: scoreFilterButton(el), text: normalize(el.innerText || el.getAttribute('aria-label') || el.getAttribute('title') || '') }))
                            .filter(item => item.score >= 10)
                            .sort((left, right) => right.score - left.score);

                        return candidates.length > 0 ? candidates[0] : null;
                    }

                    async function waitForNationwideChoice(timeoutMs) {
                        const end = Date.now() + timeoutMs;

                        while (Date.now() < end) {
                            if (normalize(document.body?.innerText || '').includes('bundesweit')) {
                                return true;
                            }

                            await wait(200);
                        }

                        return false;
                    }

                    async function chooseVisibleNationwide() {
                        const selects = Array.from(document.querySelectorAll('select')).filter(isVisible);

                        for (const select of selects) {
                            const option = Array.from(select.options || [])
                                .find(item => normalize(item.textContent || item.label || item.value).includes('bundesweit'));

                            if (option) {
                                select.value = option.value;
                                select.dispatchEvent(new Event('input', { bubbles: true }));
                                select.dispatchEvent(new Event('change', { bubbles: true }));
                                await wait(700);
                                return 'bundesweit';
                            }
                        }

                        const direct = findMatchingOption('bundesweit');
                        if (direct) {
                            direct.el.scrollIntoView({ block: 'center', inline: 'nearest' });
                            await wait(150);
                            direct.el.click();
                            await wait(700);
                            return direct.text || 'bundesweit';
                        }

                        const controls = Array.from(document.querySelectorAll('button, [role="button"], [role="radio"], [role="option"], label, .v-list-item, .v-radio, .v-input'))
                            .filter(isVisible)
                            .map(el => ({ el: el, score: scoreNationwideControl(el), text: normalize(el.innerText || el.textContent || el.getAttribute('aria-label') || '') }))
                            .filter(item => item.score >= 8 && item.text.includes('bundesweit'))
                            .sort((left, right) => right.score - left.score);

                        if (controls.length > 0) {
                            controls[0].el.scrollIntoView({ block: 'center', inline: 'nearest' });
                            await wait(150);
                            controls[0].el.click();
                            await wait(700);
                            return controls[0].text || 'bundesweit';
                        }

                        return '';
                    }

                    async function clickFilterApplyButton() {
                        const buttons = Array.from(document.querySelectorAll('button, a, [role="button"]'))
                            .filter(isVisible)
                            .filter(el => !isUnsafeLink(el))
                            .map(el => ({ el: el, text: normalize(el.innerText || el.getAttribute('aria-label') || el.getAttribute('title') || '') }))
                            .filter(item => /aktualisieren|anwenden|übernehmen|uebernehmen|ergebnisse anzeigen|treffer anzeigen|filter anwenden|anzeigen|\d+\s*anzeigen/.test(item.text))
                            .filter(item => !/pdf|download|drucken/.test(item.text));

                        if (buttons.length === 0) {
                            return '';
                        }

                        buttons.sort((left, right) => left.text.length - right.text.length);
                        buttons[0].el.scrollIntoView({ block: 'center', inline: 'nearest' });
                        await wait(150);

                        if (window.chrome && window.chrome.webview) {
                            window.chrome.webview.postMessage({ type: '116117-filtered-search-starting' });
                            await wait(150);
                        }

                        buttons[0].el.click();
                        await wait(900);
                        return buttons[0].text || 'aktualisiert';
                    }

                    async function applySpecialtyInFilter(specialty) {
                        const input = findInput(['wen', 'was', 'fach', 'fachrichtung', 'arzt', 'psych', 'such']);
                        if (!input) {
                            return '';
                        }

                        await setValue(input, specialty);
                        await wait(1200);
                        pressEnter(input);
                        await wait(1800);

                        const selectedText = normalize(input.value || input.textContent || '');
                        return selectedText || specialty;
                    }

                    async function applyFilters(specialty) {
                        const filterButton = findFilterButton();
                        if (!filterButton) {
                            return {
                                filter: 'Filter-Button nicht gefunden',
                                specialty: '',
                                radius: '',
                                apply: ''
                            };
                        }

                        filterButton.el.scrollIntoView({ block: 'center', inline: 'nearest' });
                        await wait(200);
                        filterButton.el.click();
                        await wait(700);

                        const selectedSpecialty = specialty ? await applySpecialtyInFilter(specialty) : '';
                        await wait(800);
                        const filterOpened = await waitForNationwideChoice(4000);
                        const selectedRadius = filterOpened ? await chooseVisibleNationwide() : '';
                        const applied = await clickFilterApplyButton();

                        return {
                            filter: filterButton.text || 'Filter geöffnet',
                            specialty: selectedSpecialty || '',
                            radius: selectedRadius || (filterOpened ? 'bundesweit nicht auswählbar' : 'bundesweit nicht sichtbar'),
                            apply: applied || 'kein Anzeigen-Button'
                        };
                    }

                    async function setNationwideRadius() {
                        let selected = await chooseVisibleNationwide();
                        if (selected) {
                            const appliedDirectly = await clickFilterApplyButton();
                            return appliedDirectly ? `${selected}, ${appliedDirectly}` : selected;
                        }

                        const filterButton = findFilterButton();
                        if (!filterButton) {
                            return 'Filter-Button nicht gefunden';
                        }

                        filterButton.el.scrollIntoView({ block: 'center', inline: 'nearest' });
                        await wait(200);
                        filterButton.el.click();

                        const filterOpened = await waitForNationwideChoice(4000);
                        if (!filterOpened) {
                            return `Filter geöffnet (${filterButton.text || 'ohne Text'}), bundesweit nicht sichtbar`;
                        }

                        selected = await chooseVisibleNationwide();
                        if (!selected) {
                            return `Filter geöffnet (${filterButton.text || 'ohne Text'}), bundesweit nicht auswählbar`;
                        }

                        const applied = await clickFilterApplyButton();
                        return applied ? `${selected}, ${applied}` : `${selected}, kein Aktualisieren-Button`;
                    }

                    const locationInput = findInput(['ort', 'plz', 'standort', 'adresse']);
                    if (!locationInput) return 'Ort-Feld wurde nicht gefunden. Bitte manuell eintragen.';

                    await setValue(locationInput, locationText);
                    const selectedLocation = await selectSuggestionOrEnter(locationInput, locationText, 4500);
                    await wait(900);

                    const searchButton = findSearchButton();

                    if (searchButton) {
                        await wait(700);
                        searchButton.click();
                        const locationResultText = await waitForLocationResultText(30000);
                        if (!locationResultText) {
                            return `Ort gesetzt${selectedLocation ? ` (${selectedLocation})` : ''}, aber "gefunden im Umkreis" wurde nicht erkannt. Filter wurde noch nicht geöffnet.`;
                        }

                        const initialResults = await waitForResults(15000);
                        if (initialResults.includes('keine sicheren Ergebnishinweise')) {
                            return `Ort gesetzt${selectedLocation ? ` (${selectedLocation})` : ''}, aber Ergebnisse wurden nicht sicher erkannt. Filter wurde noch nicht geöffnet.`;
                        }

                        const specialty = specialties.length > 0 ? specialties[0] : '';
                        const filterResult = await applyFilters(specialty);
                        const refreshedResults = filterResult.apply && filterResult.apply !== 'kein Anzeigen-Button'
                            ? await waitForResults(9000)
                            : 'nicht aktualisiert';

                        return `Ort gesetzt${selectedLocation ? ` (${selectedLocation})` : ''}, Umkreistext: ${locationResultText}, erste Ergebnisse: ${initialResults}, Filter: ${filterResult.filter}, Fachrichtung: ${filterResult.specialty || 'nicht übernommen'}, 116117-Umkreis: ${filterResult.radius}, Aktualisierung: ${filterResult.apply}, danach: ${refreshedResults}`;
                    }

                    return `Ort gesetzt${selectedLocation ? ` (${selectedLocation})` : ''}. Suchbutton wurde nicht gefunden.`;
                })();
                """;
        }

        private async Task ReadVisiblePageAsync()
        {
            if (IsClosingOrDisposed())
            {
                return;
            }

            EnsureWebViewWindow();

            if (IsBrowserUnavailable())
            {
                return;
            }

            try
            {
                _acceptFilteredSearchResponses = true;
                _pendingDataResponses = 0;
                _receivedFilteredDataResponses = 0;
                _candidates.Clear();
                _sourceIds.Clear();

                string script = """
                    (function() {
                        const visible = el => {
                            const style = getComputedStyle(el);
                            const rect = el.getBoundingClientRect();
                            return style.display !== 'none' && style.visibility !== 'hidden' && rect.width > 0 && rect.height > 0;
                        };

                        const blocks = Array.from(document.querySelectorAll('article, section, li, .card, [class*="result"], [class*="arzt"], [class*="praxis"]'))
                            .filter(visible)
                            .map(el => (el.innerText || '').trim())
                            .filter(text => text.length > 60 && text.length < 2500)
                            .filter(text => /\b\d{5}\b/.test(text) || /@/.test(text) || /tel|telefon/i.test(text));

                        return Array.from(new Set(blocks)).join('\n\n---TREFFER---\n\n');
                    })();
                    """;

                string json = await browser.CoreWebView2.ExecuteScriptAsync(script);
                string pageText = DecodeJsonString(json);
                List<SearchResultCandidate> extracted = ParseCandidatesFromVisibleText(pageText);

                AppendPlainTextPreview("sichtbare Seite", extracted, pageText);

                await CollectRemainingResultPagesAsync();
                await WaitForDataResponsesToFinishAsync();
                AppendCandidatePreview("116117-Datenantworten", _candidates);
                btnUseResults.Enabled = _candidates.Count > 0;
                SetStatusText($"{_candidates.Count} Treffer ausgelesen. Bitte Klartext prüfen und dann übernehmen.");
            }
            catch (Exception ex)
            {
                AppendLog("Sichtbare Seite konnte nicht ausgelesen werden: " + ex.Message);
            }
        }

        private async Task CollectRemainingResultPagesAsync()
        {
            if (IsBrowserUnavailable())
            {
                return;
            }

            try
            {
                string script = """
                    (async function() {
                        const wait = ms => new Promise(resolve => setTimeout(resolve, ms));
                        const normalize = value => (value || '').trim().toLowerCase().replace(/\s+/g, ' ');
                        const clickedTexts = [];

                        function isVisible(el) {
                            if (!el) return false;
                            const style = getComputedStyle(el);
                            const rect = el.getBoundingClientRect();
                            return style.display !== 'none' && style.visibility !== 'hidden' && rect.width > 0 && rect.height > 0;
                        }

                        function isDisabled(el) {
                            return el.disabled ||
                                el.getAttribute('aria-disabled') === 'true' ||
                                /\b(disabled|inactive)\b/i.test(el.className || '');
                        }

                        function describe(el) {
                            return normalize([
                                el.innerText,
                                el.textContent,
                                el.getAttribute?.('aria-label'),
                                el.getAttribute?.('title'),
                                el.getAttribute?.('rel'),
                                el.id,
                                el.className
                            ].filter(Boolean).join(' '));
                        }

                        function scoreNextControl(el) {
                            const text = describe(el);
                            let score = 0;

                            if (/^(weiter|nächste|naechste|next)$/.test(text)) score += 40;
                            if (text.includes('weiter')) score += 22;
                            if (text.includes('nächste') || text.includes('naechste') || text.includes('next')) score += 22;
                            if (text.includes('mehr laden') || text.includes('weitere')) score += 20;
                            if (text.includes('seite')) score += 8;
                            if (text.includes('pagination') || text.includes('paginierung')) score += 8;
                            if (/[›»>]/.test(text)) score += 14;
                            if (/^\d+$/.test(text)) score += 2;
                            if (text.includes('zurück') || text.includes('zurueck') || text.includes('previous') || text.includes('back')) score -= 40;
                            if (text.includes('pdf') || text.includes('drucken') || text.includes('filter') || text.includes('suchen')) score -= 25;

                            return score;
                        }

                        function findNextControl() {
                            const candidates = Array.from(document.querySelectorAll('button, a, [role="button"], [aria-label], .pagination *'))
                                .filter(isVisible)
                                .filter(el => !isDisabled(el))
                                .map(el => ({ el, text: describe(el), score: scoreNextControl(el) }))
                                .filter(item => item.score >= 15)
                                .sort((left, right) => right.score - left.score);

                            return candidates.length > 0 ? candidates[0] : null;
                        }

                        for (let page = 2; page <= 25; page++) {
                            const next = findNextControl();
                            if (!next) {
                                return clickedTexts.length === 0
                                    ? 'Keine weitere Ergebnisseite gefunden.'
                                    : `${clickedTexts.length} weitere Ergebnisseite(n) angeklickt.`;
                            }

                            next.el.scrollIntoView({ block: 'center', inline: 'nearest' });
                            await wait(200);
                            next.el.click();
                            clickedTexts.push(next.text || `Seite ${page}`);
                            await wait(1800);
                        }

                        return `Maximalgrenze erreicht: ${clickedTexts.length} weitere Ergebnisseite(n) angeklickt.`;
                    })();
                    """;

                string? json = await ExecuteScriptWithTimeoutAsync(script, 60000);
                string message = json == null
                    ? "Weitere Ergebnisseiten konnten nicht innerhalb der Zeit geprüft werden."
                    : DecodeJsonString(json);

                AppendLog("116117-Seitennavigation: " + message);
            }
            catch (Exception ex)
            {
                AppendLog("116117-Seitennavigation fehlgeschlagen: " + ex.Message);
            }
        }

        private void AppendPlainTextPreview(string sourceDescription, List<SearchResultCandidate> candidates, string rawText)
        {
            AppendLog($"--- Klartext {sourceDescription}: {candidates.Count} Treffer erkannt ---");

            if (candidates.Count > 0)
            {
                AppendCandidatePreview(sourceDescription, candidates);
                return;
            }

            string text = NormalizeWhitespace(rawText);

            if (text.Length > 1800)
            {
                text = text[..1800] + " ...";
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                AppendLog(text);
            }
        }

        private void AppendCandidatePreview(string sourceDescription, IEnumerable<SearchResultCandidate> candidates)
        {
            List<SearchResultCandidate> materialized = candidates.ToList();
            AppendLog($"--- Klartext {sourceDescription}: {materialized.Count} Treffer gesammelt ---");

            const int maxPreviewCandidates = 200;

            foreach (SearchResultCandidate candidate in materialized.Take(maxPreviewCandidates))
            {
                AppendLog(
                    "Treffer: " + NormalizeWhitespace(candidate.Name) +
                    " | Fachrichtung: " + NormalizeWhitespace(candidate.Typ) +
                    " | Adresse: " + FormatCandidateAddress(candidate) +
                    " | Entfernung: " + FormatCandidateDistance(candidate) +
                    " | Telefon: " + FormatCandidateValue(candidate.Telefon) +
                    " | E-Mail: " + FormatCandidateValue(candidate.Email) +
                    " | Web: " + FormatCandidateValue(candidate.Website));
            }

            if (materialized.Count > maxPreviewCandidates)
            {
                AppendLog($"... {materialized.Count - maxPreviewCandidates} weitere Treffer nicht im Klartext angezeigt.");
            }
        }

        private static string FormatCandidateAddress(SearchResultCandidate candidate)
        {
            string city = NormalizeWhitespace($"{candidate.PLZ} {candidate.Ort}");

            if (!string.IsNullOrWhiteSpace(candidate.Strasse) && !string.IsNullOrWhiteSpace(city))
            {
                return NormalizeWhitespace(candidate.Strasse + ", " + city);
            }

            return FormatCandidateValue(NormalizeWhitespace(candidate.Strasse + " " + city));
        }

        private static string FormatCandidateDistance(SearchResultCandidate candidate)
        {
            return candidate.DistanceKm.HasValue
                ? candidate.DistanceKm.Value.ToString("0.#", CultureInfo.GetCultureInfo("de-DE")) + " km"
                : "-";
        }

        private static string FormatCandidateValue(string value)
        {
            string normalized = NormalizeWhitespace(value);
            return string.IsNullOrWhiteSpace(normalized) ? "-" : normalized;
        }

        private async Task FinishWithCollectedCandidatesAsync()
        {
            await WaitForDataResponsesToFinishAsync();
            await Task.Yield();

            Candidates = _candidates.ToList();
            AppendLog($"116117-Datensammlung abgeschlossen: {Candidates.Count} Treffer.");
            SetStatusText($"{Candidates.Count} 116117-Treffer gesammelt.");

            DialogResult = Candidates.Count > 0 ? DialogResult.OK : DialogResult.Cancel;
            _completion.TrySetResult(DialogResult);
        }

        private async Task WaitForDataResponsesToFinishAsync()
        {
            DateTime end = DateTime.Now.AddSeconds(8);
            int lastCandidateCount = -1;
            int stableRounds = 0;

            while (DateTime.Now < end)
            {
                int pendingResponses = Volatile.Read(ref _pendingDataResponses);
                int candidateCount = _candidates.Count;

                if (pendingResponses == 0)
                {
                    stableRounds = candidateCount == lastCandidateCount
                        ? stableRounds + 1
                        : 0;

                    if (stableRounds >= 3)
                    {
                        return;
                    }
                }
                else
                {
                    stableRounds = 0;
                }

                lastCandidateCount = candidateCount;
                await Task.Delay(250);
            }

            AppendLog("116117-Datensammlung: Wartezeit auf Datenantworten beendet.");
        }

        private async Task WaitForFilteredDataResponsesAsync(CancellationToken cancellationToken)
        {
            DateTime end = DateTime.Now.AddSeconds(35);
            int lastCandidateCount = -1;
            int stableRounds = 0;
            bool sawFilteredDataResponse = false;

            while (DateTime.Now < end)
            {
                cancellationToken.ThrowIfCancellationRequested();

                int receivedResponses = Volatile.Read(ref _receivedFilteredDataResponses);
                int pendingResponses = Volatile.Read(ref _pendingDataResponses);
                int candidateCount = _candidates.Count;

                if (receivedResponses > 0)
                {
                    sawFilteredDataResponse = true;
                }

                if (sawFilteredDataResponse && pendingResponses == 0)
                {
                    stableRounds = candidateCount == lastCandidateCount
                        ? stableRounds + 1
                        : 0;

                    if (stableRounds >= 5)
                    {
                        return;
                    }
                }
                else
                {
                    stableRounds = 0;
                }

                lastCandidateCount = candidateCount;
                await Task.Delay(300, cancellationToken);
            }

            string responseText = Volatile.Read(ref _receivedFilteredDataResponses) > 0
                ? "gefilterte Datenantworten wurden empfangen, aber nicht rechtzeitig stabil"
                : "keine gefilterte Datenantwort empfangen";

            AppendLog("116117-Automatik: Wartezeit auf Ergebnisdaten beendet, " + responseText + ".");
        }

        private async void CoreWebView2_WebResourceResponseReceived(object? sender, CoreWebView2WebResourceResponseReceivedEventArgs e)
        {
            bool tracksPendingResponse = false;

            try
            {
                if (IsClosingOrDisposed())
                {
                    return;
                }

                Uri uri = new(e.Request.Uri);

                if (!uri.Host.Contains("116117", StringComparison.OrdinalIgnoreCase) ||
                    !uri.AbsolutePath.EndsWith("/data", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (!_acceptFilteredSearchResponses)
                {
                    _ignoredPreFilterResponses++;

                    if (_ignoredPreFilterResponses == 1)
                    {
                        AppendLog("116117-Datenantwort vor gesetztem Filter ignoriert.");
                    }

                    return;
                }

                Interlocked.Increment(ref _pendingDataResponses);
                tracksPendingResponse = true;

                using Stream stream = await e.Response.GetContentAsync();
                using StreamReader reader = new(stream);
                string json = await reader.ReadToEndAsync();

                if (string.IsNullOrWhiteSpace(json))
                {
                    return;
                }

                Interlocked.Increment(ref _receivedFilteredDataResponses);
                List<SearchResultCandidate> candidates = ParseCandidatesFromApiJson(json, out ApiParseStats parseStats);
                await AddCandidatesSafeAsync(candidates, "116117-Datenantwort");
                AppendLog(
                    "116117-Datenantwort Diagnose: " +
                    $"{parseStats.RawObjectItems} Rohobjekte, " +
                    $"{parseStats.RawDuplicateItems} rohe Dubletten, " +
                    $"{parseStats.NullCandidateItems} nicht als Treffer nutzbar, " +
                    $"{candidates.Count} Kandidaten vor Gesamt-Dublettenprüfung.");

                if (candidates.Count == 0)
                {
                    AppendLog("116117-Datenantwort empfangen, aber keine Kandidaten erkannt. JSON-Länge: " + json.Length.ToString("n0"));
                }
            }
            catch (Exception ex)
            {
                AppendLog("116117-Antwort konnte nicht gelesen werden: " + ex.Message);
            }
            finally
            {
                if (tracksPendingResponse)
                {
                    Interlocked.Decrement(ref _pendingDataResponses);
                }
            }
        }

        private void CoreWebView2_WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                if (IsClosingOrDisposed())
                {
                    return;
                }

                string json = e.WebMessageAsJson;

                if (!json.Contains("116117-filtered-search-starting", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (_isFullAutomaticRun)
                {
                    _acceptFilteredSearchResponses = true;
                    _pendingDataResponses = 0;
                    _receivedFilteredDataResponses = 0;
                    AppendLog("116117-Filter angewendet. Automatik sammelt jetzt gefilterte Datenantworten.");
                    return;
                }

                AppendLog("116117-Filter angewendet. Daten werden erst mit \"Treffer aus Seite lesen\" gesammelt.");
            }
            catch (Exception ex)
            {
                AppendLog("116117-Filterstatus konnte nicht übernommen werden: " + ex.Message);
            }
        }

        private void CoreWebView2_NewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;
            browser.CoreWebView2.Navigate(e.Uri);
        }

        private readonly record struct ApiParseStats(
            int RawObjectItems,
            int RawDuplicateItems,
            int NullCandidateItems);

        private List<SearchResultCandidate> ParseCandidatesFromApiJson(string json, out ApiParseStats stats)
        {
            List<SearchResultCandidate> candidates = new();
            int rawObjectItems = 0;
            int rawDuplicateItems = 0;
            int nullCandidateItems = 0;

            using JsonDocument document = JsonDocument.Parse(json);

            HashSet<string> seenRawItems = new(StringComparer.OrdinalIgnoreCase);
            string[] primaryArrayNames =
            {
                "arztPraxisDatas",
                "arztPraxisData"
            };

            foreach (string arrayName in primaryArrayNames)
            {
                foreach (JsonElement element in FindArrays(document.RootElement, arrayName))
                {
                    AddCandidatesFromJsonArray(
                        element,
                        candidates,
                        seenRawItems,
                        ref rawObjectItems,
                        ref rawDuplicateItems,
                        ref nullCandidateItems);
                }
            }

            if (candidates.Count > 0)
            {
                stats = new ApiParseStats(rawObjectItems, rawDuplicateItems, nullCandidateItems);
                return candidates;
            }

            string[] fallbackArrayNames =
            {
                "results",
                "result",
                "items",
                "data",
                "content",
                "treffer"
            };

            foreach (string arrayName in fallbackArrayNames)
            {
                foreach (JsonElement element in FindArrays(document.RootElement, arrayName))
                {
                    AddCandidatesFromJsonArray(
                        element,
                        candidates,
                        seenRawItems,
                        ref rawObjectItems,
                        ref rawDuplicateItems,
                        ref nullCandidateItems);
                }
            }

            if (candidates.Count == 0)
            {
                foreach (JsonElement array in FindLikelyCandidateArrays(document.RootElement))
                {
                    AddCandidatesFromJsonArray(
                        array,
                        candidates,
                        seenRawItems,
                        ref rawObjectItems,
                        ref rawDuplicateItems,
                        ref nullCandidateItems);
                }
            }

            stats = new ApiParseStats(rawObjectItems, rawDuplicateItems, nullCandidateItems);
            return candidates;
        }

        private void AddCandidatesFromJsonArray(
            JsonElement array,
            List<SearchResultCandidate> candidates,
            HashSet<string> seenRawItems,
            ref int rawObjectItems,
            ref int rawDuplicateItems,
            ref int nullCandidateItems)
        {
            if (array.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (JsonElement item in array.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                rawObjectItems++;

                string raw = item.GetRawText();
                if (!seenRawItems.Add(raw))
                {
                    rawDuplicateItems++;
                    continue;
                }

                SearchResultCandidate? candidate = CreateCandidateFromJson(item);

                if (candidate != null)
                {
                    candidates.Add(candidate);
                }
                else
                {
                    nullCandidateItems++;
                }
            }
        }

        private IEnumerable<JsonElement> FindLikelyCandidateArrays(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    foreach (JsonElement nested in FindLikelyCandidateArrays(property.Value))
                    {
                        yield return nested;
                    }
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                int objectCount = 0;
                int likelyCandidateCount = 0;

                foreach (JsonElement item in element.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object)
                    {
                        objectCount++;

                        if (LooksLikeCandidateObject(item))
                        {
                            likelyCandidateCount++;
                        }
                    }

                    foreach (JsonElement nested in FindLikelyCandidateArrays(item))
                    {
                        yield return nested;
                    }
                }

                if (objectCount > 0 && likelyCandidateCount > 0)
                {
                    yield return element;
                }
            }
        }

        private IEnumerable<JsonElement> FindArrays(JsonElement element, string propertyName)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (property.NameEquals(propertyName) && property.Value.ValueKind == JsonValueKind.Array)
                    {
                        yield return property.Value;
                    }

                    foreach (JsonElement nested in FindArrays(property.Value, propertyName))
                    {
                        yield return nested;
                    }
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in element.EnumerateArray())
                {
                    foreach (JsonElement nested in FindArrays(item, propertyName))
                    {
                        yield return nested;
                    }
                }
            }
        }

        private bool LooksLikeCandidateObject(JsonElement item)
        {
            return !string.IsNullOrWhiteSpace(FindFirstString(item, "name", "nachname", "arztname", "praxisname", "bezeichnung")) ||
                !string.IsNullOrWhiteSpace(FindFirstString(item, "strasse", "straße", "street", "plz", "ort", "city")) ||
                !string.IsNullOrWhiteSpace(FindFirstString(item, "email", "e-mail", "mail", "telefon", "tel", "phone"));
        }

        private SearchResultCandidate? CreateCandidateFromJson(JsonElement item)
        {
            string raw = item.GetRawText();
            string lastName = FindFirstString(item, "name", "nachname", "arztname", "lastname", "lastName");
            string firstName = FindFirstString(item, "vorname", "firstname", "firstName");
            string title = FindFirstString(item, "titel", "title");
            string practiceName = FindFirstString(item, "praxisname", "praxis", "betriebsstaette", "betriebsstättenname", "bezeichnung", "institution", "organisation", "organization");

            string name = NormalizeWhitespace(string.Join(" ", new[] { title, firstName, lastName }.Where(value => !string.IsNullOrWhiteSpace(value))));

            if (!string.IsNullOrWhiteSpace(practiceName) &&
                !practiceName.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                name = string.IsNullOrWhiteSpace(name) ? practiceName : name + " / " + practiceName;
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = FindLikelyName(raw);
            }

            string street = NormalizeWhitespace(string.Join(" ", new[]
            {
                FindFirstString(item, "strasse", "straße", "street"),
                FindFirstString(item, "hausnr", "hausnummer", "hnummer")
            }.Where(value => !string.IsNullOrWhiteSpace(value))));

            SearchResultCandidate candidate = new()
            {
                Name = name,
                Typ = FindSpecialtyFromJson(item, raw),
                Email = FindFirstString(item, "email", "e-mail", "mail", "mailadresse", "emailadresse"),
                Telefon = FindFirstPhone(
                    FindFirstString(item, "tel", "telefon", "telefonnummer", "telefonnummer1", "telefonnummer2", "phone", "phoneNumber", "rufnummer"),
                    raw),
                Website = FindFirstWebsite(
                    FindFirstString(item, "web", "website", "homepage", "url"),
                    raw),
                Strasse = street,
                PLZ = FindFirstString(item, "plz", "zip", "zipcode", "postalCode"),
                Ort = FindFirstString(item, "ort", "city", "stadt"),
                Quelle = "116117",
                SourceId = BuildSourceId(item, name),
                RawSourceData = raw
            };

            candidate.Sources.Add("116117");
            candidate.Latitude = FindFirstDouble(item, "lat", "latitude", "breitengrad");
            candidate.Longitude = FindFirstDouble(item, "lon", "lng", "longitude", "laengengrad", "längengrad");
            candidate.MatchedKeywords.AddRange(FindMatchedTerms(raw));
            CleanElevenSixteenCandidate(candidate);

            if (string.IsNullOrWhiteSpace(candidate.Name) &&
                string.IsNullOrWhiteSpace(candidate.PLZ) &&
                string.IsNullOrWhiteSpace(candidate.Ort))
            {
                return null;
            }

            return candidate;
        }

        private List<SearchResultCandidate> ParseCandidatesFromVisibleText(string pageText)
        {
            List<SearchResultCandidate> candidates = new();

            foreach (string block in pageText.Split("---TREFFER---", StringSplitOptions.RemoveEmptyEntries))
            {
                string text = NormalizeVisibleResultText(block);

                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                Match distance = Regex.Match(text, @"(?<distance>\d+(?:,\d+)?)\s*km\s+entfernt", RegexOptions.IgnoreCase);
                string textWithoutDistance = Regex.Replace(text, @"\b\d+(?:,\d+)?\s*km\s+entfernt\s*", " ", RegexOptions.IgnoreCase);
                Match address = Regex.Match(textWithoutDistance, @"(?<street>[A-ZÄÖÜa-zäöüß0-9 .'\-]+?\s+\d+[a-zA-Z]?(?:\s*-\s*\d+)?)\s*,?\s*(?<plz>\d{5})\s+(?<ort>[A-ZÄÖÜa-zäöüß .'\-]+)");
                Match email = Regex.Match(text, @"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase);
                List<string> phones = FindPhones(text);
                Match website = Regex.Match(text, @"https?://[^\s;]+|www\.[^\s;]+", RegexOptions.IgnoreCase);
                VisibleAddressParts addressParts = address.Success
                    ? SplitVisibleStreetAndNamePrefix(address.Groups["street"].Value)
                    : new VisibleAddressParts("", "");

                string name = textWithoutDistance;
                int addressIndex = address.Success ? address.Index : Math.Min(90, text.Length);
                name = textWithoutDistance[..Math.Max(0, addressIndex)].Trim();
                name = NormalizeWhitespace(name + " " + addressParts.NamePrefix);
                name = CleanVisibleCandidateName(name);

                if (name.Length > 120)
                {
                    name = name[..120].Trim();
                }

                SearchResultCandidate candidate = new()
                {
                    Name = name,
                    Typ = FindSpecialtyInText(text),
                    Email = email.Success ? email.Value : "",
                    Telefon = FormatPhoneList(phones),
                    Website = website.Success ? website.Value.Trim() : "",
                    Strasse = address.Success ? addressParts.Street : "",
                    PLZ = address.Success ? address.Groups["plz"].Value.Trim() : "",
                    Ort = address.Success ? CleanCity(address.Groups["ort"].Value, email.Success ? email.Value : "", website.Success ? website.Value : "") : "",
                    Quelle = "116117",
                    SourceId = "116117-page-" + text.GetHashCode().ToString(CultureInfo.InvariantCulture),
                    RawSourceData = text,
                    Notes = "Aus sichtbarer 116117-Seite gelesen."
                };

                candidate.Sources.Add("116117");
                candidate.MatchedKeywords.AddRange(FindMatchedTerms(text));
                candidate.DistanceKm = ParseDistanceKm(distance);
                CleanElevenSixteenCandidate(candidate);

                if (!string.IsNullOrWhiteSpace(candidate.Name))
                {
                    candidates.Add(candidate);
                }
            }

            return candidates;
        }

        private static string NormalizeVisibleResultText(string value)
        {
            string text = NormalizeWhitespace(value);
            text = Regex.Replace(text, @"^\[\d{2}:\d{2}:\d{2}\]\s*", "");
            return text;
        }

        private string CleanVisibleCandidateName(string name)
        {
            string cleaned = NormalizeWhitespace(name);
            cleaned = RemoveOpeningStatusText(cleaned);

            foreach (string term in _request.SpecialtySearchTerms.OrderByDescending(term => term.Length))
            {
                if (!string.IsNullOrWhiteSpace(term))
                {
                    cleaned = Regex.Replace(cleaned, Regex.Escape(term), "", RegexOptions.IgnoreCase);
                }
            }

            foreach (string term in KnownSpecialtyTerms.OrderByDescending(term => term.Length))
            {
                cleaned = Regex.Replace(cleaned, Regex.Escape(term), "", RegexOptions.IgnoreCase);
            }

            cleaned = Regex.Replace(cleaned, @"\b(Neurologie\s*/\s*Psychiatrie|Psychiatrie|Psychotherapie|Neurologie)\b\s*,?", "", RegexOptions.IgnoreCase);
            cleaned = Regex.Replace(cleaned, @"\s+\d+(?:,\d+)?\s*,?$", "");
            cleaned = Regex.Replace(cleaned, @"^[,;\s]+|[,;\s]+$", "");
            return NormalizeWhitespace(cleaned);
        }

        private static void CleanElevenSixteenCandidate(SearchResultCandidate candidate)
        {
            candidate.Name = CleanImportedCandidateName(candidate.Name);
            candidate.Strasse = CleanImportedCandidateStreet(candidate.Strasse);
            MoveDanglingStreetParticleFromName(candidate);

            if (HasOnlyStatusOrSeparator(candidate.Name) && !string.IsNullOrWhiteSpace(candidate.Strasse))
            {
                VisibleAddressParts parts = SplitVisibleStreetAndNamePrefix(candidate.Strasse);
                string recoveredName = CleanImportedCandidateName(parts.NamePrefix);

                if (!string.IsNullOrWhiteSpace(recoveredName))
                {
                    candidate.Name = CleanImportedCandidateName(CombineSalutationWithRecoveredName(candidate.Name, recoveredName));
                    candidate.Strasse = parts.Street;
                }
            }
            else if (!string.IsNullOrWhiteSpace(candidate.Strasse))
            {
                VisibleAddressParts parts = SplitVisibleStreetAndNamePrefix(candidate.Strasse);
                string recoveredName = CleanImportedCandidateName(parts.NamePrefix);

                if (!string.IsNullOrWhiteSpace(recoveredName) && !NameAlreadyContains(candidate.Name, recoveredName))
                {
                    candidate.Name = CleanImportedCandidateName(candidate.Name + " " + recoveredName);
                    candidate.Strasse = parts.Street;
                }
            }

            candidate.Name = CleanDanglingStreetPrefix(candidate.Name, candidate.Strasse);
            MoveTrailingStreetPrefixFromName(candidate);
            candidate.Name = Regex.Replace(candidate.Name, @"\s+-\s*", "-");
            candidate.Name = Regex.Replace(candidate.Name, @"\bDr\.\s+Peter$", "Dr. Peter", RegexOptions.IgnoreCase);
            candidate.Strasse = CleanImportedCandidateStreet(candidate.Strasse);
        }

        private static string CombineSalutationWithRecoveredName(string originalName, string recoveredName)
        {
            string salutation = NormalizeWhitespace(originalName);

            if (salutation.Equals("Herr", StringComparison.OrdinalIgnoreCase) ||
                salutation.Equals("Frau", StringComparison.OrdinalIgnoreCase))
            {
                return salutation + " " + recoveredName;
            }

            return recoveredName;
        }

        private static string CleanImportedCandidateName(string name)
        {
            string cleaned = RemoveOpeningStatusText(name);
            cleaned = Regex.Replace(cleaned, @"^[,/|\-\s]+|[,/|\-\s]+$", "");
            cleaned = Regex.Replace(cleaned, @"\s*,\s*", ", ");
            cleaned = Regex.Replace(cleaned, @"\s+/", " /");
            cleaned = Regex.Replace(cleaned, @"/\s+", "/ ");
            return NormalizeWhitespace(cleaned);
        }

        private static string CleanImportedCandidateStreet(string street)
        {
            string cleaned = RemoveOpeningStatusText(street);
            cleaned = Regex.Replace(cleaned, @"^[,/|\-\s]+|[,/|\-\s]+$", "");
            return CleanStreet(cleaned);
        }

        private static string RemoveOpeningStatusText(string value)
        {
            string cleaned = NormalizeWhitespace(value);
            string statusPattern = @"(?:geschlossen|geöffnet|öffnet\s+bald|schließt\s+bald|telefonisch\s+erreichbar)";

            for (int i = 0; i < 4; i++)
            {
                string previous = cleaned;
                cleaned = Regex.Replace(cleaned, @"^\s*" + statusPattern + @"\s*[,/|\-]*\s*", "", RegexOptions.IgnoreCase);
                cleaned = Regex.Replace(cleaned, @"\s*[,/|\-]*\s*" + statusPattern + @"\s*$", "", RegexOptions.IgnoreCase);
                cleaned = Regex.Replace(cleaned, @"^[,/|\-\s]+|[,/|\-\s]+$", "");
                cleaned = NormalizeWhitespace(cleaned);

                if (string.Equals(previous, cleaned, StringComparison.Ordinal))
                {
                    break;
                }
            }

            return cleaned;
        }

        private static bool HasOnlyStatusOrSeparator(string value)
        {
            string cleaned = RemoveOpeningStatusText(value);
            cleaned = Regex.Replace(cleaned, @"[,/|\-\s]", "");
            return string.IsNullOrWhiteSpace(cleaned) ||
                cleaned.Equals("herr", StringComparison.OrdinalIgnoreCase) ||
                cleaned.Equals("frau", StringComparison.OrdinalIgnoreCase);
        }

        private static bool NameAlreadyContains(string name, string recoveredName)
        {
            string normalizedName = NormalizeSearchKey(name);
            string normalizedRecovered = NormalizeSearchKey(recoveredName);
            return !string.IsNullOrWhiteSpace(normalizedRecovered) &&
                normalizedName.Contains(normalizedRecovered, StringComparison.OrdinalIgnoreCase);
        }

        private static void MoveDanglingStreetParticleFromName(SearchResultCandidate candidate)
        {
            string name = NormalizeWhitespace(candidate.Name);
            string street = NormalizeWhitespace(candidate.Strasse);

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(street))
            {
                return;
            }

            Match danglingParticle = Regex.Match(name, @"\s(?<particle>An|Am|Im|In|Auf)$", RegexOptions.IgnoreCase);

            if (!danglingParticle.Success)
            {
                return;
            }

            string firstStreetToken = street.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

            if (!IsStreetPrefixParticle(firstStreetToken))
            {
                return;
            }

            candidate.Name = NormalizeWhitespace(name[..danglingParticle.Index]);
            candidate.Strasse = NormalizeWhitespace(danglingParticle.Groups["particle"].Value + " " + street);
        }

        private static void MoveTrailingStreetPrefixFromName(SearchResultCandidate candidate)
        {
            string name = NormalizeWhitespace(candidate.Name);
            string street = NormalizeWhitespace(candidate.Strasse);

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(street))
            {
                return;
            }

            string[] nameWords = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string[] streetWords = street.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (nameWords.Length < 3 || streetWords.Length == 0)
            {
                return;
            }

            string trailingNameWord = nameWords[^1].Trim(',', ';', '.', ':');
            string firstStreetWord = streetWords[0].Trim(',', ';', '.', ':');

            if (!IsKnownComposableStreetHead(firstStreetWord) ||
                !LooksLikeStreetPrefixWord(trailingNameWord))
            {
                return;
            }

            candidate.Name = NormalizeWhitespace(string.Join(" ", nameWords.Take(nameWords.Length - 1)));
            candidate.Strasse = NormalizeWhitespace(trailingNameWord + " " + street);
        }

        private static bool IsKnownComposableStreetHead(string token)
        {
            return token.Equals("Hellweg", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("Markt", StringComparison.OrdinalIgnoreCase);
        }

        private static bool LooksLikeStreetPrefixWord(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            string cleaned = token.Trim(',', ';', '.', ':');

            if (cleaned.Equals("Herr", StringComparison.OrdinalIgnoreCase) ||
                cleaned.Equals("Frau", StringComparison.OrdinalIgnoreCase) ||
                cleaned.Equals("Dr", StringComparison.OrdinalIgnoreCase) ||
                cleaned.Equals("Dr.", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return char.IsUpper(cleaned[0]);
        }

        private static string CleanDanglingStreetPrefix(string name, string street)
        {
            string cleaned = NormalizeWhitespace(name);

            if (string.IsNullOrWhiteSpace(cleaned) || string.IsNullOrWhiteSpace(street))
            {
                return cleaned;
            }

            string[] streetWords = street.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (streetWords.Length == 0)
            {
                return cleaned;
            }

            string firstStreetWord = Regex.Replace(streetWords[0], @"[^\p{L}\p{N}]", "");

            if (string.IsNullOrWhiteSpace(firstStreetWord))
            {
                return cleaned;
            }

            return Regex.Replace(
                    cleaned,
                    @"\s+" + Regex.Escape(firstStreetWord) + @"(?:\s+Str\.?)?$",
                    "",
                    RegexOptions.IgnoreCase)
                .Trim();
        }

        private readonly record struct VisibleAddressParts(string Street, string NamePrefix);

        private static VisibleAddressParts SplitVisibleStreetAndNamePrefix(string street)
        {
            string cleaned = CleanStreet(street);
            List<string> tokens = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();

            if (tokens.Count == 0)
            {
                return new VisibleAddressParts("", "");
            }

            int streetTokenIndex = tokens.FindIndex(IsStreetToken);

            if (streetTokenIndex < 0)
            {
                int houseNumberIndex = tokens.FindLastIndex(token => Regex.IsMatch(token, @"^\d+[a-zA-Z]?(?:-\d+)?$"));

                if (houseNumberIndex > 0)
                {
                    int particleIndex = FindStreetParticleBeforeHouseNumber(tokens, houseNumberIndex);

                    if (particleIndex >= 0)
                    {
                        string particleNamePrefix = string.Join(" ", tokens.Take(particleIndex));
                        string particleStreet = string.Join(" ", tokens.Skip(particleIndex));
                        return new VisibleAddressParts(
                            NormalizeWhitespace(particleStreet.Trim(',', ' ')),
                            NormalizeWhitespace(particleNamePrefix.Trim(',', ' ')));
                    }
                }

                return new VisibleAddressParts(cleaned, "");
            }

            int start = streetTokenIndex;

            if (IsStandaloneStreetType(tokens[streetTokenIndex]) && streetTokenIndex > 0)
            {
                start = streetTokenIndex - 1;
            }

            while (start > 0 && IsStreetPrefixParticle(tokens[start - 1]))
            {
                start--;
            }

            string namePrefix = string.Join(" ", tokens.Take(start));
            string streetOnly = string.Join(" ", tokens.Skip(start));
            return new VisibleAddressParts(
                NormalizeWhitespace(streetOnly.Trim(',', ' ')),
                NormalizeWhitespace(namePrefix.Trim(',', ' ')));
        }

        private static int FindStreetParticleBeforeHouseNumber(List<string> tokens, int houseNumberIndex)
        {
            int minIndex = Math.Max(0, houseNumberIndex - 4);

            for (int index = houseNumberIndex - 1; index >= minIndex; index--)
            {
                if (IsStreetPrefixParticle(tokens[index]))
                {
                    int start = index;

                    while (start > 0 && IsStreetPrefixParticle(tokens[start - 1]))
                    {
                        start--;
                    }

                    return start;
                }
            }

            return -1;
        }

        private static bool IsStreetToken(string token)
        {
            string normalized = NormalizeStreetToken(token);
            return normalized.Contains("straße", StringComparison.OrdinalIgnoreCase) ||
                normalized.Contains("strasse", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("str", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("weg", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("platz", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("allee", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("ring", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("damm", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("gasse", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("markt", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("ufer", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("pfad", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("steig", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("stieg", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("wall", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("tor", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("hof", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("mühle", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("hoehe", StringComparison.OrdinalIgnoreCase) ||
                normalized.EndsWith("höhe", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsStandaloneStreetType(string token)
        {
            string normalized = NormalizeStreetToken(token);
            return normalized.Equals("straße", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("strasse", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("str", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("weg", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("platz", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("allee", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("ring", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("damm", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("gasse", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("ufer", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("mühle", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsStreetPrefixParticle(string token)
        {
            string normalized = NormalizeStreetToken(token);
            return normalized.Equals("an", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("am", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("auf", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("im", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("in", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("der", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("den", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("dem", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("alten", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("alte", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("neuen", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("neue", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("obere", StringComparison.OrdinalIgnoreCase) ||
                normalized.Equals("untere", StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeStreetToken(string token)
        {
            return (token ?? "").Trim(',', ';', '.', ':', ' ');
        }

        private static string CleanStreet(string street)
        {
            string cleaned = NormalizeWhitespace(street);
            cleaned = Regex.Replace(cleaned, @"^\d+(?:,\d+)?\s*km\s+entfernt\s+", "", RegexOptions.IgnoreCase);
            return NormalizeWhitespace(cleaned.Trim(',', ' '));
        }

        private static string CleanCity(string city, string email, string website)
        {
            string cleaned = NormalizeWhitespace(city).Trim(',', ' ');
            string emailLocalPart = "";

            if (!string.IsNullOrWhiteSpace(email))
            {
                int atIndex = email.IndexOf('@');
                emailLocalPart = atIndex > 0 ? email[..atIndex] : "";
            }

            string[] removableTrailingTokens =
            {
                "info",
                "kontakt",
                "praxis",
                "http",
                "https",
                "www",
                emailLocalPart
            };

            List<string> words = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();

            while (words.Count > 1)
            {
                string last = words[^1].Trim(',', ';');
                bool removable = removableTrailingTokens.Any(token =>
                    !string.IsNullOrWhiteSpace(token) &&
                    last.Equals(token, StringComparison.OrdinalIgnoreCase));

                removable |= last.Contains('@') ||
                    last.Contains('.') ||
                    (!char.IsUpper(last[0]) &&
                        !last.Equals("am", StringComparison.OrdinalIgnoreCase) &&
                        !last.Equals("an", StringComparison.OrdinalIgnoreCase) &&
                        !last.Equals("der", StringComparison.OrdinalIgnoreCase) &&
                        !last.Equals("den", StringComparison.OrdinalIgnoreCase));

                if (!removable)
                {
                    break;
                }

                words.RemoveAt(words.Count - 1);
            }

            return string.Join(" ", words);
        }

        private static Match FindPhoneMatch(string text)
        {
            return FindPhoneMatches(text).FirstOrDefault() ?? Match.Empty;
        }

        private static List<string> FindPhones(string text)
        {
            return FindPhoneMatches(text)
                .Select(match => CleanPhone(match.Groups["phone"].Value))
                .Where(phone => !string.IsNullOrWhiteSpace(phone))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static List<Match> FindPhoneMatches(string text)
        {
            string value = text ?? "";
            List<Match> matches = Regex.Matches(
                    value,
                    @"(?<!\d)(?<phone>(?:\+49\s*)?0\d{2,5}[\s/().\-]+[1-9]\d{2,8})(?!\d)",
                    RegexOptions.IgnoreCase)
                .Cast<Match>()
                .Where(match => match.Success)
                .ToList();

            if (matches.Count > 0)
            {
                return matches;
            }

            Match labelled = Regex.Match(
                value,
                @"(?:Tel\.?|Telefon|Fon|Phone)\s*[: ]\s*(?<phone>(?:\+49|0)[0-9][0-9\s/().\-]{5,})",
                RegexOptions.IgnoreCase);

            return labelled.Success ? new List<Match> { labelled } : new List<Match>();
        }

        private static string FindFirstPhone(string preferredValue, string raw)
        {
            if (!string.IsNullOrWhiteSpace(preferredValue))
            {
                List<string> preferredPhones = FindPhones(preferredValue);
                return preferredPhones.Count > 0 ? FormatPhoneList(preferredPhones) : CleanPhone(preferredValue);
            }

            return FormatPhoneList(FindPhones(raw));
        }

        private static string FormatPhoneList(IEnumerable<string> phones)
        {
            return string.Join(" / ", phones
                .Select(CleanPhone)
                .Where(phone => !string.IsNullOrWhiteSpace(phone))
                .Distinct(StringComparer.OrdinalIgnoreCase));
        }

        private static string CleanPhone(string phone)
        {
            string cleaned = Regex.Replace(phone ?? "", @"[^\d+()/ .-]", " ");
            return NormalizeWhitespace(cleaned).Trim(',', ';', '.', ' ');
        }

        private static string FindFirstWebsite(string preferredValue, string raw)
        {
            if (!string.IsNullOrWhiteSpace(preferredValue))
            {
                return preferredValue.Trim();
            }

            Match fallback = Regex.Match(raw, @"https?://[^\s"";]+|www\.[^\s"";]+", RegexOptions.IgnoreCase);
            return fallback.Success ? fallback.Value.Trim() : "";
        }

        private static double? ParseDistanceKm(Match distanceMatch)
        {
            if (!distanceMatch.Success)
            {
                return null;
            }

            string value = distanceMatch.Groups["distance"].Value.Replace(',', '.');
            return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double distance)
                ? distance
                : null;
        }

        private void AddCandidates(IEnumerable<SearchResultCandidate> candidates, string sourceDescription)
        {
            bool isElevenSixteenSource = sourceDescription.Contains("116117", StringComparison.OrdinalIgnoreCase);
            int added = 0;
            int skipped = 0;
            int total = 0;

            foreach (SearchResultCandidate candidate in candidates)
            {
                total++;

                if (isElevenSixteenSource)
                {
                    string key = BuildElevenSixteenTechnicalKey(candidate);

                    if (!_sourceIds.Add(key))
                    {
                        skipped++;
                        continue;
                    }
                }
                else
                {
                    string key = BuildCandidateDeduplicationKey(candidate);

                    if (!_sourceIds.Add(key))
                    {
                        skipped++;
                        continue;
                    }
                }

                _candidates.Add(candidate);
                added++;
            }

            string skippedText = isElevenSixteenSource
                ? $"{skipped} technische Wiederholungen übersprungen, keine fachliche Dublettenprüfung"
                : $"{skipped} Dubletten übersprungen";

            AppendLog($"{sourceDescription}: {total} gelesen, {added} neue Treffer, {skippedText}, insgesamt {_candidates.Count}.");
            SetStatusText($"{_candidates.Count} 116117-Treffer gesammelt.");
        }

        private static string BuildElevenSixteenTechnicalKey(SearchResultCandidate candidate)
        {
            if (!string.IsNullOrWhiteSpace(candidate.SourceId))
            {
                return "116117-source|" + NormalizeSearchKey(candidate.SourceId);
            }

            string nameAddress = NormalizeSearchKey($"{candidate.Name}|{candidate.Strasse}|{candidate.PLZ}|{candidate.Ort}");

            if (!string.IsNullOrWhiteSpace(nameAddress))
            {
                return "116117-name-address|" + nameAddress;
            }

            return "116117-raw|" + NormalizeSearchKey(candidate.RawSourceData);
        }

        private static string BuildCandidateDeduplicationKey(SearchResultCandidate candidate)
        {
            string address = NormalizeSearchKey($"{candidate.Strasse}|{candidate.PLZ}|{candidate.Ort}");
            string email = NormalizeSearchKey(candidate.Email);
            string phone = NormalizeSearchKey(candidate.Telefon);
            string website = NormalizeSearchKey(candidate.Website);
            string name = NormalizeSearchKey(candidate.Name);
            bool isElevenSixteen = candidate.Sources.Contains("116117", StringComparer.OrdinalIgnoreCase) ||
                string.Equals(candidate.Quelle, "116117", StringComparison.OrdinalIgnoreCase);

            if (isElevenSixteen)
            {
                if (!string.IsNullOrWhiteSpace(candidate.SourceId))
                {
                    return "source|" + NormalizeSearchKey(candidate.SourceId);
                }

                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(address))
                {
                    return "name-address|" + name + "|" + address;
                }

                if (!string.IsNullOrWhiteSpace(address))
                {
                    return "address|" + address + "|" + name;
                }

                return "raw|" + NormalizeSearchKey(candidate.RawSourceData);
            }

            if (!string.IsNullOrWhiteSpace(email))
            {
                return "mail|" + email;
            }

            if (!string.IsNullOrWhiteSpace(phone) && !string.IsNullOrWhiteSpace(address))
            {
                return "phone-address|" + phone + "|" + address;
            }

            if (!string.IsNullOrWhiteSpace(website) && !string.IsNullOrWhiteSpace(address))
            {
                return "web-address|" + website + "|" + address;
            }

            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(address))
            {
                return "name-address|" + name + "|" + address;
            }

            if (!string.IsNullOrWhiteSpace(address))
            {
                return "address|" + address;
            }

            if (!string.IsNullOrWhiteSpace(candidate.SourceId))
            {
                return "source|" + NormalizeSearchKey(candidate.SourceId);
            }

            return "raw|" + NormalizeSearchKey(candidate.RawSourceData);
        }

        private static string NormalizeSearchKey(string value)
        {
            return Regex.Replace(value ?? "", @"\s+", " ")
                .Trim()
                .ToLowerInvariant();
        }

        private Task AddCandidatesSafeAsync(IEnumerable<SearchResultCandidate> candidates, string sourceDescription)
        {
            List<SearchResultCandidate> materialized = candidates.ToList();

            if (IsClosingOrDisposed())
            {
                return Task.CompletedTask;
            }

            if (InvokeRequired)
            {
                TaskCompletionSource completion = new();

                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            AddCandidates(materialized, sourceDescription);
                            completion.TrySetResult();
                        }
                        catch (Exception ex)
                        {
                            completion.TrySetException(ex);
                        }
                    }));
                }
                catch (ObjectDisposedException)
                {
                    completion.TrySetResult();
                }
                catch (InvalidOperationException)
                {
                    completion.TrySetResult();
                }

                return completion.Task;
            }

            AddCandidates(materialized, sourceDescription);
            return Task.CompletedTask;
        }

        private string FindFirstString(JsonElement element, params string[] names)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (names.Any(name => property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) &&
                        property.Value.ValueKind != JsonValueKind.Null &&
                        property.Value.ValueKind != JsonValueKind.Undefined)
                    {
                        string value = property.Value.ValueKind == JsonValueKind.String
                            ? property.Value.GetString() ?? ""
                            : property.Value.ToString();

                        if (!string.IsNullOrWhiteSpace(value))
                        {
                            return NormalizeWhitespace(value);
                        }
                    }
                }

                foreach (JsonProperty property in element.EnumerateObject())
                {
                    string nested = FindFirstString(property.Value, names);

                    if (!string.IsNullOrWhiteSpace(nested))
                    {
                        return nested;
                    }
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in element.EnumerateArray())
                {
                    string nested = FindFirstString(item, names);

                    if (!string.IsNullOrWhiteSpace(nested))
                    {
                        return nested;
                    }
                }
            }

            return "";
        }

        private double? FindFirstDouble(JsonElement element, params string[] names)
        {
            string value = FindFirstString(element, names);

            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ||
                double.TryParse(value, NumberStyles.Float, CultureInfo.GetCultureInfo("de-DE"), out parsed))
            {
                return parsed;
            }

            return null;
        }

        private string BuildSourceId(JsonElement item, string name)
        {
            string id = NormalizeWhitespace(string.Join("|", new[]
            {
                FindFirstString(item, "bsnr"),
                FindFirstString(item, "lanr", "lanrs"),
                name,
                FindFirstString(item, "plz"),
                FindFirstString(item, "strasse", "straße")
            }));

            return string.IsNullOrWhiteSpace(id)
                ? "116117-" + item.GetRawText().GetHashCode().ToString(CultureInfo.InvariantCulture)
                : "116117-" + id;
        }

        private IEnumerable<string> FindMatchedTerms(string raw)
        {
            foreach (string term in GetSpecialtyTermsForParsing())
            {
                if (!string.IsNullOrWhiteSpace(term) &&
                    raw.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    yield return term;
                }
            }
        }

        private string FindSpecialtyInText(string text)
        {
            List<string> matches = new();

            foreach (string term in GetSpecialtyTermsForParsing())
            {
                if (!text.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool isAlreadyCovered = matches.Any(existing =>
                    existing.Contains(term, StringComparison.OrdinalIgnoreCase));

                if (!isAlreadyCovered)
                {
                    matches.Add(term);
                }
            }

            return string.Join(", ", matches);
        }

        private string FindSpecialtyFromJson(JsonElement item, string raw)
        {
            List<string> values = new();

            foreach (string propertyName in new[]
            {
                "fg",
                "fgg",
                "fachgebiet",
                "fachgebiete",
                "fachrichtung",
                "fachrichtungen",
                "arztgruppe",
                "specialty",
                "speciality"
            })
            {
                foreach (JsonElement element in FindNamedElements(item, propertyName))
                {
                    CollectSpecialtyStrings(element, values);
                }
            }

            if (values.Count == 0)
            {
                string textMatch = FindSpecialtyInText(raw);
                if (!string.IsNullOrWhiteSpace(textMatch))
                {
                    values.AddRange(textMatch.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
                }
            }

            return string.Join(", ", values
                .Select(NormalizeWhitespace)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase));
        }

        private IEnumerable<JsonElement> FindNamedElements(JsonElement element, string propertyName)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (property.Name.Equals(propertyName, StringComparison.OrdinalIgnoreCase))
                    {
                        yield return property.Value;
                    }

                    foreach (JsonElement nested in FindNamedElements(property.Value, propertyName))
                    {
                        yield return nested;
                    }
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in element.EnumerateArray())
                {
                    foreach (JsonElement nested in FindNamedElements(item, propertyName))
                    {
                        yield return nested;
                    }
                }
            }
        }

        private void CollectSpecialtyStrings(JsonElement element, List<string> values)
        {
            if (element.ValueKind == JsonValueKind.String)
            {
                AddSpecialtyValue(element.GetString() ?? "", values);
                return;
            }

            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if ((property.Name.Equals("value", StringComparison.OrdinalIgnoreCase) ||
                         property.Name.Equals("label", StringComparison.OrdinalIgnoreCase) ||
                         property.Name.Equals("name", StringComparison.OrdinalIgnoreCase) ||
                         property.Name.Equals("text", StringComparison.OrdinalIgnoreCase)) &&
                        property.Value.ValueKind == JsonValueKind.String)
                    {
                        AddSpecialtyValue(property.Value.GetString() ?? "", values);
                        continue;
                    }

                    CollectSpecialtyStrings(property.Value, values);
                }

                return;
            }

            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in element.EnumerateArray())
                {
                    CollectSpecialtyStrings(item, values);
                }
            }
        }

        private void AddSpecialtyValue(string value, List<string> values)
        {
            string normalized = NormalizeWhitespace(value);

            if (string.IsNullOrWhiteSpace(normalized))
            {
                return;
            }

            string knownMatch = FindSpecialtyInText(normalized);
            if (!string.IsNullOrWhiteSpace(knownMatch))
            {
                foreach (string item in knownMatch.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    values.Add(item);
                }

                return;
            }

            if (normalized.Length <= 80)
            {
                values.Add(normalized);
            }
        }

        private List<string> GetSpecialtyTermsForParsing()
        {
            return _request.SpecialtySearchTerms
                .Concat(KnownSpecialtyTerms)
                .Where(term => !string.IsNullOrWhiteSpace(term))
                .Select(NormalizeWhitespace)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(term => term.Length)
                .ToList();
        }

        private string FindLikelyName(string raw)
        {
            Match match = Regex.Match(raw, @"""(?:displayName|bezeichnung|name)""\s*:\s*""(?<name>[^""]+)""", RegexOptions.IgnoreCase);
            return match.Success ? NormalizeWhitespace(match.Groups["name"].Value) : "";
        }

        private IReadOnlyList<string> SelectPreferredSpecialties()
        {
            List<string> terms = _request.SpecialtySearchTerms.Count > 0
                ? _request.SpecialtySearchTerms
                : new List<string> { "Neurologie", "Psychiatrie und Psychotherapie" };

            List<string> preferred = new();

            AddPreferred("Neurologie");
            AddPreferred("Psychiatrie und Psychotherapie");
            AddPreferred("Psychiatrie");

            foreach (string term in terms)
            {
                if (!preferred.Contains(term, StringComparer.OrdinalIgnoreCase))
                {
                    preferred.Add(term);
                }
            }

            return preferred;

            void AddPreferred(string value)
            {
                string? match = terms.FirstOrDefault(term => term.Equals(value, StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrWhiteSpace(match))
                {
                    preferred.Add(match);
                }
            }
        }

        private string BuildSpecialtyText()
        {
            IReadOnlyList<string> specialties = SelectPreferredSpecialties();
            return specialties.Count == 0 ? "(keine)" : string.Join(", ", specialties.Take(5));
        }

        private void SetButtonsEnabled(bool enabled)
        {
            if (IsClosingOrDisposed())
            {
                return;
            }

            btnAutoFill.Enabled = enabled && _allowManualControls;
            btnReadPage.Enabled = enabled && _allowManualControls;
        }

        private void AppendLog(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
            _debugMessages.Add(message);

            if (IsClosingOrDisposed() || txtLog.IsDisposed)
            {
                return;
            }

            try
            {
                if (txtLog.InvokeRequired)
                {
                    txtLog.BeginInvoke(new Action(() => AppendLogToTextBox(line)));
                    return;
                }

                AppendLogToTextBox(line);
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void AppendLogToTextBox(string line)
        {
            if (IsClosingOrDisposed() || txtLog.IsDisposed)
            {
                return;
            }

            txtLog.AppendText(line + Environment.NewLine);
        }

        private void SetStatusText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            AppendLog("Status: " + text);
        }

        private bool IsClosingOrDisposed()
        {
            return _isClosing || IsDisposed || Disposing || !IsHandleCreated;
        }

        private bool IsBrowserUnavailable()
        {
            return IsClosingOrDisposed() ||
                browser == null ||
                browser.IsDisposed ||
                browser.CoreWebView2 == null;
        }

        private static string DecodeJsonString(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<string>(json) ?? "";
            }
            catch
            {
                return json.Trim('"');
            }
        }

        private async Task<string?> ExecuteScriptWithTimeoutAsync(string script, int timeoutMs)
        {
            if (IsBrowserUnavailable())
            {
                return null;
            }

            Task<string> scriptTask = browser.CoreWebView2.ExecuteScriptAsync(script);
            Task completedTask = await Task.WhenAny(scriptTask, Task.Delay(timeoutMs));

            if (completedTask != scriptTask)
            {
                _ = scriptTask.ContinueWith(
                    task =>
                    {
                        _ = task.Exception;
                    },
                    TaskContinuationOptions.OnlyOnFaulted);

                return null;
            }

            return await scriptTask;
        }

        private static string NormalizeWhitespace(string value)
        {
            return Regex.Replace(value ?? "", @"\s+", " ").Trim();
        }

    }
}
