using System.Diagnostics;
using System.Net;
using System.Text;

namespace TherapieTerminPlaner
{
    /// <summary>Prüft, ob alle Online-Suchquellen von diesem Computer aus erreichbar sind.</summary>
    internal static class SearchSourceCheck
    {
        public static async Task<(string Report, string LogFile)> RunAsync(Action<string> progress, CancellationToken token = default)
        {
            List<(string Name, string Url)> targets = new()
            {
                ("Nominatim (Geokodierung)", "https://nominatim.openstreetmap.org/search?format=jsonv2&limit=1&countrycodes=de&q=63450%20Hanau"),
                ("Overpass overpass-api.de", "https://overpass-api.de/api/status"),
                ("Overpass kumi.systems", "https://overpass.kumi.systems/api/status"),
                ("Overpass private.coffee", "https://overpass.private.coffee/api/status"),
                ("116117 Arztsuche", KvRegisterAssistantWindow.NationalSearchUrl)
            };
            foreach (KeyValuePair<string, string> pair in KvRegisterAssistantWindow.DefaultSearchUrls)
            {
                targets.Add(($"KV {pair.Key} – Arztsuche", pair.Value));
                if (KvRegisterAssistantWindow.HomePages.TryGetValue(pair.Key, out string? home) &&
                    !string.Equals(home, pair.Value, StringComparison.OrdinalIgnoreCase))
                    targets.Add(($"KV {pair.Key} – Startseite", home));
            }

            using HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = true }) { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) TherapieTerminPlaner/2.0");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("de-DE,de;q=0.9");

            StringBuilder report = new();
            int ok = 0, failed = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                (string name, string url) = targets[i];
                progress($"Prüfe {i + 1}/{targets.Count}: {name}");
                Stopwatch watch = Stopwatch.StartNew();
                string line;
                try
                {
                    using HttpResponseMessage response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
                    string final = response.RequestMessage?.RequestUri?.ToString() ?? url;
                    bool good = (int)response.StatusCode < 400 || response.StatusCode == HttpStatusCode.Forbidden;
                    // 403 bedeutet meist Bot-Schutz: im echten Browser funktioniert die Seite trotzdem.
                    string hint = response.StatusCode == HttpStatusCode.Forbidden ? " (Bot-Schutz, im Browser meist erreichbar)" : "";
                    line = $"{(good ? "OK  " : "FEHL")} {name}: HTTP {(int)response.StatusCode}{hint}, {watch.ElapsedMilliseconds} ms" +
                           (final != url ? $" → {final}" : "");
                    if (good) ok++; else failed++;
                }
                catch (Exception error) when (error is HttpRequestException or TaskCanceledException && !token.IsCancellationRequested)
                {
                    line = $"FEHL {name}: {(error is TaskCanceledException ? "keine Antwort (Zeitüberschreitung)" : error.Message)}";
                    failed++;
                }
                report.AppendLine(line);
                if (name.StartsWith("Nominatim")) await Task.Delay(1100, token);
            }
            string summary = $"Suchquellen-Test vom {DateTime.Now:dd.MM.yyyy HH:mm}: {ok} erreichbar, {failed} mit Fehler.";
            string text = summary + Environment.NewLine + Environment.NewLine + report;

            Directory.CreateDirectory(AppPaths.LogsFolderPath);
            string logFile = Path.Combine(AppPaths.LogsFolderPath, $"quellen-test-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            await File.WriteAllTextAsync(logFile, text, token);
            return (text, logFile);
        }
    }
}
