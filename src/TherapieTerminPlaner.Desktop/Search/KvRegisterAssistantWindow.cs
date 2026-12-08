using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Microsoft.Playwright;

namespace TherapieTerminPlaner
{
    /// <summary>
    /// Halbautomatische Suche im Arztregister der Kassenärztlichen Vereinigung (KV).
    /// Die KVs bieten keine offene Schnittstelle an. Deshalb öffnet die App die Arztsuche der
    /// zuständigen KV in einem Browserfenster. Nach der Suche liest die App die angezeigten Treffer
    /// (Name, Adresse, Telefon, E-Mail, Website) aus. Das funktioniert für alle KV-Seiten gleich.
    /// </summary>
    internal sealed class KvRegisterAssistantWindow : Window
    {
        public static readonly IReadOnlyDictionary<string, string> DefaultSearchUrls = new Dictionary<string, string>
        {
            ["Baden-Württemberg"] = "https://www.arztsuche-bw.de/",
            ["Bayern"] = "https://www.kvb.de/",
            ["Berlin"] = "https://www.kvberlin.de/",
            ["Brandenburg"] = "https://arztsuche.kvbb.de/",
            ["Bremen"] = "https://www.kvhb.de/arztsuche",
            ["Hamburg"] = "https://www.kvhh.net/de/patienten/arzt-und-psychotherapeutensuche.html",
            ["Hessen"] = "https://www.arztsuchehessen.de/",
            ["Mecklenburg-Vorpommern"] = "https://www.kvmv.de/patienten/arztsuche/",
            ["Niedersachsen"] = "https://www.arztauskunft-niedersachsen.de/",
            ["Nordrhein-Westfalen"] = "https://www.kvno.de/patienten/arztsuche",
            ["Westfalen-Lippe"] = "https://www.kvwl.de/arztsuche",
            ["Rheinland-Pfalz"] = "https://www.kv-rlp.de/patienten/arztsuche",
            ["Saarland"] = "https://www.kvsaarland.de/arztsuche",
            ["Sachsen"] = "https://asu.kvs-sachsen.de/arztsuche/",
            ["Sachsen-Anhalt"] = "https://www.kvsa.de/arztsuche",
            ["Schleswig-Holstein"] = "https://arztsuche.kvsh.de/",
            ["Thüringen"] = "https://www.kv-thueringen.de/arztsuche"
        };

        /// <summary>Startseiten der KVs als Ersatz, falls die Arztsuche-Adresse nicht (mehr) erreichbar ist.</summary>
        public static readonly IReadOnlyDictionary<string, string> HomePages = new Dictionary<string, string>
        {
            ["Baden-Württemberg"] = "https://www.kvbawue.de/",
            ["Bayern"] = "https://www.kvb.de/",
            ["Berlin"] = "https://www.kvberlin.de/",
            ["Brandenburg"] = "https://www.kvbb.de/",
            ["Bremen"] = "https://www.kvhb.de/",
            ["Hamburg"] = "https://www.kvhh.de/",
            ["Hessen"] = "https://www.kvhessen.de/",
            ["Mecklenburg-Vorpommern"] = "https://www.kvmv.de/",
            ["Niedersachsen"] = "https://www.kvn.de/",
            ["Nordrhein-Westfalen"] = "https://www.kvno.de/",
            ["Westfalen-Lippe"] = "https://www.kvwl.de/",
            ["Rheinland-Pfalz"] = "https://www.kv-rlp.de/",
            ["Saarland"] = "https://www.kvsaarland.de/",
            ["Sachsen"] = "https://www.kvsachsen.de/",
            ["Sachsen-Anhalt"] = "https://www.kvsa.de/",
            ["Schleswig-Holstein"] = "https://www.kvsh.de/",
            ["Thüringen"] = "https://www.kv-thueringen.de/"
        };

        /// <summary>Gemeinsame Arztsuche aller KVs als letzter Ausweg.</summary>
        public const string NationalSearchUrl = "https://arztsuche.116117.de/";

        internal const string ExtractScript = """
            () => {
              const plzRe = /\b\d{5}\s+[A-ZÄÖÜ][a-zäöüß]/g;
              const countPlz = t => ((t || '').match(plzRe) || []).length;
              const visible = el => { const r = el.getBoundingClientRect(); const s = getComputedStyle(el);
                return r.width > 0 && r.height > 0 && s.display !== 'none' && s.visibility !== 'hidden'; };
              const excluded = el => !!el.closest('header, footer, nav, aside, [role=banner], [role=contentinfo], [role=navigation], [role=search], [role=listbox], [role=option], form, select, option, label, button, input, textarea, [class*=suggest i], [class*=formfield i], [class*=autocomplete i], [class*=cookie i]');
              // Kleinste sichtbare Elemente, deren eigener Text eine PLZ enthält.
              const hits = [];
              const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
              let node;
              while ((node = walker.nextNode())) {
                if (!/\b\d{5}\s+[A-ZÄÖÜ]/.test(node.textContent || '')) continue;
                const el = node.parentElement;
                // Sichtbarkeit wird erst für die ganze Karte geprüft: Adressen stehen oft in Elementen mit
                // display:contents oder in eingeklappten Bereichen, die selbst keine Fläche haben.
                if (!el || excluded(el)) continue;
                hits.push(el);
              }
              // Von jedem Treffer aus nach oben bis zum größten Element mit genau einer PLZ = Trefferkarte.
              const cards = [];
              for (const hit of hits) {
                let card = hit;
                while (card.parentElement && card.parentElement !== document.body &&
                       countPlz(card.parentElement.innerText) === 1 && (card.parentElement.innerText || '').length < 2500) {
                  card = card.parentElement;
                }
                if (!cards.includes(card) && visible(card)) cards.push(card);
              }
              return cards.slice(0, 300).map(card => {
                const links = Array.from(card.querySelectorAll('a[href]')).map(a => a.href);
                const pick = sel => Array.from(card.querySelectorAll(sel)).map(h => (h.innerText || '').trim()).filter(t => t.length > 2 && t.length < 160);
                const titles = pick('h1,h2,h3,h4,h5,h6,[class*=headline i],[class*=name i]');
                const headings = titles.concat(pick('strong,b,[class*=title i],[class*=titel i]'));
                const titleEl = card.querySelector('h1,h2,h3,h4,h5,h6,[class*=headline i]');
                const subtitle = titleEl && titleEl.nextElementSibling ? (titleEl.nextElementSibling.innerText || '').trim() : '';
                return {
                  text: card.innerText || '',
                  headings: headings,
                  subtitle: subtitle.length < 160 ? subtitle : '',
                  mail: (links.find(h => h.startsWith('mailto:')) || '').replace('mailto:', '').split('?')[0],
                  web: links.find(h => /^https?:/.test(h) && !h.includes(location.hostname)) || ''
                };
              });
            }
            """;

        private readonly OnlineSearchRequest _request;
        private readonly ComboBox _state = new() { ItemsSource = DefaultSearchUrls.Keys.ToList(), Width = 220 };
        private readonly TextBox _url = new();
        private readonly TextBlock _status = Ui.Text("Noch keine Treffer gelesen.");
        private readonly Button _open = new() { Content = "KV-Arztsuche öffnen" };
        private readonly Button _read = new() { Content = "Treffer dieser Seite lesen", IsEnabled = false };
        private readonly Button _take = new() { Content = "Treffer übernehmen", IsEnabled = false };
        private readonly Button _savePage = new() { Content = "Seite zur Analyse speichern", IsEnabled = false };
        private readonly List<SearchResultCandidate> _candidates = new();
        private IPlaywright? _playwright;
        private IBrowser? _browser;
        private IPage? _page;

        public List<SearchResultCandidate> Candidates => _candidates;

        public KvRegisterAssistantWindow(OnlineSearchRequest request)
        {
            _request = request;
            Title = "KV-Register-Suche";
            Width = 620;
            Height = 470;
            MinWidth = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            string state = DefaultSearchUrls.ContainsKey(request.Bundesland) ? request.Bundesland : "";
            _state.SelectedItem = state.Length > 0 ? state : null;
            _url.Text = state.Length > 0 ? DefaultSearchUrls[state] : "";
            _state.SelectionChanged += (_, _) =>
            {
                if (_state.SelectedItem is string selected) _url.Text = DefaultSearchUrls[selected];
            };

            _open.Click += async (_, _) => await RunAsync(OpenAsync);
            _read.Click += async (_, _) => await RunAsync(ReadPageAsync);
            _take.Click += (_, _) => Close(DialogResult.Ok);
            _savePage.Click += async (_, _) => await RunAsync(SavePageAsync);
            ToolTip.SetTip(_savePage, "Speichert die angezeigte Seite als Datei. Damit lässt sich das Auslesen für deine KV verbessern.");
            Button cancel = new() { Content = "Ohne KV-Treffer weiter" };
            cancel.Click += (_, _) => Close(DialogResult.Cancel);

            StackPanel root = new() { Spacing = 10, Margin = new Thickness(16) };
            root.Children.Add(Ui.Text("Arztregister der Kassenärztlichen Vereinigung", bold: true));
            root.Children.Add(Ui.Text(
                "1. Bundesland wählen und die KV-Arztsuche öffnen.\n" +
                $"2. Im Browser nach „{string.Join(", ", request.SpecialtySearchTerms.Take(2))}“ in der Nähe von „{request.LocationText}“ suchen.\n" +
                "3. Sobald die Trefferliste zu sehen ist, „Treffer dieser Seite lesen“ klicken. Bei mehreren Seiten weiterblättern und erneut lesen.\n" +
                "4. „Treffer übernehmen“ fügt sie der Online-Suche hinzu.", foreground: Ui.GrayText));
            Grid form = Ui.Grid("Auto,Auto", "120,*");
            form.RowSpacing = 6;
            form.Add(Ui.RequiredLabel("Bundesland"));
            form.Add(_state, 0, 1);
            form.Add(Ui.Text("Adresse der Suche"), 1, 0);
            form.Add(_url, 1, 1);
            root.Children.Add(form);
            root.Children.Add(Ui.Row(8, _open, _read, _savePage));
            root.Children.Add(_status);
            StackPanel bottom = Ui.Row(8, _take, cancel);
            bottom.HorizontalAlignment = HorizontalAlignment.Right;
            root.Children.Add(bottom);
            Content = root;

            Closed += async (_, _) =>
            {
                try { if (_browser != null) await _browser.CloseAsync(); } catch { }
                _playwright?.Dispose();
            };
        }

        private async Task RunAsync(Func<Task> action)
        {
            _open.IsEnabled = _read.IsEnabled = false;
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                _status.Text = "Fehler: " + ex.Message;
            }
            finally
            {
                _open.IsEnabled = true;
                _read.IsEnabled = _savePage.IsEnabled = _page != null && !_page.IsClosed;
            }
        }

        private async Task OpenAsync()
        {
            string url = (_url.Text ?? "").Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out _))
            {
                _status.Text = "Bitte zuerst ein Bundesland wählen oder eine Adresse eintragen.";
                return;
            }
            _status.Text = "Browser wird gestartet …";
            if (_page == null || _page.IsClosed)
            {
                _playwright ??= await Playwright.CreateAsync();
                _browser = await PlaywrightBrowserLauncher.LaunchAsync(_playwright, new List<string> { "--lang=de-DE", "--window-size=1100,850" },
                    message => _status.Text = message);
                IBrowserContext context = await _browser.NewContextAsync(new BrowserNewContextOptions { Locale = "de-DE", ViewportSize = ViewportSize.NoViewport });
                _page = await context.NewPageAsync();
            }
            string state = _state.SelectedItem as string ?? "";
            List<(string Url, string Label)> attempts = new() { (url, "KV-Arztsuche") };
            if (HomePages.TryGetValue(state, out string? home) && !string.Equals(home, url, StringComparison.OrdinalIgnoreCase))
                attempts.Add((home, "Startseite der KV (dort bitte die Arztsuche öffnen)"));
            attempts.Add((NationalSearchUrl, "Arztsuche 116117 (gemeinsame Arztsuche aller KVs)"));

            List<string> failures = new();
            foreach ((string attemptUrl, string label) in attempts)
            {
                try
                {
                    IResponse? response = await _page.GotoAsync(attemptUrl, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 45000 });
                    if (response != null && response.Status >= 400)
                    {
                        failures.Add($"{attemptUrl}: Fehler {response.Status}");
                        continue;
                    }
                    _status.Text = failures.Count == 0
                        ? (label == "KV-Arztsuche" ? "KV-Arztsuche geöffnet. Bitte dort suchen und dann die Treffer lesen." : $"Geöffnet: {label}. Bitte dort suchen und dann die Treffer lesen.")
                        : $"Die eingetragene Seite war nicht erreichbar ({string.Join("; ", failures)}). Geöffnet: {label}.";
                    return;
                }
                catch (PlaywrightException error)
                {
                    failures.Add($"{attemptUrl}: {error.Message.Split('\n')[0]}");
                }
                catch (TimeoutException)
                {
                    failures.Add($"{attemptUrl}: keine Antwort");
                }
            }
            _status.Text = "Keine der Seiten war erreichbar: " + string.Join("; ", failures);
        }

        private async Task SavePageAsync()
        {
            if (_page == null || _page.IsClosed) return;
            Directory.CreateDirectory(AppPaths.LogsFolderPath);
            string file = Path.Combine(AppPaths.LogsFolderPath, $"kv-seite-{DateTime.Now:yyyyMMdd-HHmmss}.html");
            IPage page = _page.Context.Pages.LastOrDefault(p => !p.IsClosed) ?? _page;
            await File.WriteAllTextAsync(file, await page.ContentAsync());
            _status.Text = "Seite gespeichert: " + file;
            Dialogs.OpenWithSystem(AppPaths.LogsFolderPath);
        }

        private async Task ReadPageAsync()
        {
            if (_page == null || _page.IsClosed) return;
            // Manche KV-Seiten öffnen die Trefferliste in einem neuen Tab oder einem eingebetteten Rahmen.
            // Deshalb werden alle offenen Tabs und Rahmen geprüft und der mit den meisten Treffern genommen.
            JsonElement blocks = default;
            int best = -1;
            foreach (IPage page in _page.Context.Pages.Where(p => !p.IsClosed))
            {
                foreach (IFrame frame in page.Frames)
                {
                    try
                    {
                        JsonElement found = await frame.EvaluateAsync<JsonElement>(ExtractScript);
                        if (found.ValueKind == JsonValueKind.Array && found.GetArrayLength() > best)
                        {
                            best = found.GetArrayLength();
                            blocks = found;
                        }
                    }
                    catch (PlaywrightException)
                    {
                        // Rahmen anderer Herkunft oder gerade geschlossene Seiten überspringen.
                    }
                }
            }
            if (best < 0) return;
            int added = 0;
            foreach (JsonElement block in blocks.EnumerateArray())
            {
                SearchResultCandidate? candidate = ParseBlock(
                    block.GetProperty("text").GetString() ?? "",
                    block.GetProperty("headings").EnumerateArray().Select(h => h.GetString() ?? "").ToList(),
                    block.TryGetProperty("subtitle", out JsonElement sub) ? sub.GetString() ?? "" : "",
                    block.GetProperty("mail").GetString() ?? "",
                    block.GetProperty("web").GetString() ?? "");
                if (candidate == null) continue;
                if (_candidates.Any(c => string.Equals(c.Name, candidate.Name, StringComparison.OrdinalIgnoreCase) &&
                                         string.Equals(c.PLZ, candidate.PLZ, StringComparison.Ordinal))) continue;
                _candidates.Add(candidate);
                added++;
            }
            _take.IsEnabled = _candidates.Count > 0;
            _status.Text = added == 0
                ? "Auf dieser Seite wurden keine Treffer erkannt. Ist die Trefferliste sichtbar?"
                : $"{added} neue Treffer gelesen, insgesamt {_candidates.Count}.";
        }

        private static readonly Regex PlzRegex = new(@"\b(\d{5})\s+([A-ZÄÖÜ][\wäöüß\-\.]*(?:[ \-][A-ZÄÖÜ(][\wäöüß\-\.)]*)*)", RegexOptions.Compiled);
        private static readonly Regex PhoneRegex = new(@"(?:\+49|\b0)\d[\d \/\-()]{5,}\d", RegexOptions.Compiled);
        private static readonly Regex MailRegex = new(@"[\w.+\-]+@[\w\-]+\.[\w.\-]+", RegexOptions.Compiled);
        private static readonly Regex StreetRegex = new(@"(str\.|straße|strasse|weg|platz|allee|gasse|ring|damm|ufer|chaussee|markt|steig|pfad|tor)\b.*\d|^\D+\s\d+\s?[a-z]?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex NameHintRegex = new(@"(^(Frau|Herr)\s)|\b(Dr\.|Prof\.|Dipl\.-?|med\.|M\.\s?Sc\.|B\.\s?Sc\.|Praxis|MVZ|Gemeinschaftspraxis|Praxisgemeinschaft|Zentrum)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex LabelRegex = new(@"^(adresse|anschrift|telefon|tel\.?|fax|e-?mail|internet|website|homepage|entfernung|fachgebiet|fachrichtung|sprechzeiten|öffnungszeiten|details|mehr|route|karte|barrierefrei|zusatz|schwerpunkt|qualifikation|abrechnungsgenehmigung)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex SpecialtyRegex = new(@"psych|neurolog|nerven|kinder- und jugend|allgemeinmedizin|innere|ärztliche psychotherapie", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        internal static SearchResultCandidate? ParseBlock(string text, IReadOnlyList<string> headings, string subtitle, string mail, string web)
        {
            List<string> lines = text.Split('\n', '\t', '|').Select(l => Regex.Replace(l, @"\s+", " ").Trim()).Where(l => l.Length > 0).ToList();
            int plzLine = lines.FindIndex(l => PlzRegex.IsMatch(l));
            if (plzLine < 0) return null;
            Match plz = PlzRegex.Match(lines[plzLine]);

            bool IsNoise(string line) =>
                PlzRegex.IsMatch(line) || PhoneRegex.IsMatch(line) || MailRegex.IsMatch(line) || StreetRegex.IsMatch(line) ||
                LabelRegex.IsMatch(line) || line.Length < 3 || line.Length > 120 ||
                line.Contains("Kassenärztliche Vereinigung", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(line, @"^\d+([,.]\d+)?\s?km$", RegexOptions.IgnoreCase);

            // Name: bevorzugt eine Überschrift oder Zeile mit „Dr.“, „Praxis“, „Dipl.-Psych.“ usw.
            bool IsSpecialtyOnly(string line) => SpecialtyRegex.IsMatch(line) && !NameHintRegex.IsMatch(line);
            List<string> headingLines = headings.SelectMany(h => h.Split('\n')).Select(h => Regex.Replace(h, @"\s+", " ").Trim())
                .Where(h => !IsNoise(h) && !IsSpecialtyOnly(h)).ToList();
            string name = headingLines.FirstOrDefault(h => NameHintRegex.IsMatch(h))
                          ?? headingLines.FirstOrDefault()
                          ?? lines.FirstOrDefault(l => !IsNoise(l) && NameHintRegex.IsMatch(l))
                          ?? lines.FirstOrDefault(l => !IsNoise(l) && !IsSpecialtyOnly(l))
                          ?? "";
            if (name.Length < 3) return null;

            string street = lines.Take(plzLine + 1).LastOrDefault(l => StreetRegex.IsMatch(l) && !PlzRegex.IsMatch(l)) ?? "";
            if (street.Length == 0 && plzLine > 0 && Regex.IsMatch(lines[plzLine - 1], @"\d") && lines[plzLine - 1] != name && !PhoneRegex.IsMatch(lines[plzLine - 1]))
                street = lines[plzLine - 1];
            // Straße und PLZ stehen manchmal in einer Zeile („Hauptstr. 5, 63450 Hanau“).
            if (street.Length == 0)
            {
                string before = lines[plzLine][..plz.Index].Trim().TrimEnd(',', ';', '-').Trim();
                if (before.Length > 3) street = before;
            }

            Match phone = PhoneRegex.Match(string.Join("\n", lines.Where(l => !Regex.IsMatch(l, @"^fax", RegexOptions.IgnoreCase))));
            if (string.IsNullOrWhiteSpace(mail)) mail = MailRegex.Match(text).Value;
            string type = !string.IsNullOrWhiteSpace(subtitle) && !IsNoise(subtitle) && subtitle != name
                ? subtitle
                : lines.FirstOrDefault(l => SpecialtyRegex.IsMatch(l) && l != name && l.Length < 140) ?? "";
            type = Regex.Replace(type, @"^(fachgebiet|fachrichtung)e?:?\s*", "", RegexOptions.IgnoreCase);

            return new SearchResultCandidate
            {
                Name = name,
                Typ = type,
                Strasse = street,
                PLZ = plz.Groups[1].Value,
                Ort = plz.Groups[2].Value.Trim(),
                Telefon = phone.Success ? phone.Value.Trim() : "",
                Email = mail.Trim(),
                Website = web,
                Quelle = "KV-Register",
                Sources = new List<string> { "KV-Register" },
                RawSourceData = text,
                QualityScore = 50 + (phone.Success ? 15 : 0) + (mail.Length > 0 ? 20 : 0) + (street.Length > 0 ? 10 : 0)
            };
        }
    }

    /// <summary>Startet Edge, Chrome oder den Playwright-Chromium (wird bei Bedarf installiert).</summary>
    internal static class PlaywrightBrowserLauncher
    {
        public static async Task<IBrowser> LaunchAsync(IPlaywright playwright, List<string> args, Action<string> log)
        {
            foreach (string? channel in new[] { "msedge", "chrome", null })
            {
                try
                {
                    return await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Channel = channel, Headless = false, Args = args });
                }
                catch (PlaywrightException error)
                {
                    log($"Browser {channel ?? "chromium"} nicht verfügbar: {error.Message.Split('\n')[0]}");
                }
            }
            log("Chromium wird einmalig installiert …");
            int exitCode = await Task.Run(() => Microsoft.Playwright.Program.Main(new[] { "install", "chromium" }));
            if (exitCode != 0)
                throw new InvalidOperationException("Es wird Microsoft Edge, Google Chrome oder Chromium benötigt. Die automatische Installation ist fehlgeschlagen.");
            return await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = false, Args = args });
        }
    }
}
