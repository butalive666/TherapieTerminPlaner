using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace TherapieTerminPlaner
{
    public class GeocodingService
    {
        // Ein gemeinsamer HttpClient für alle Instanzen: vermeidet neue Verbindungen je Suche.
        private static readonly HttpClient SharedClient = CreateClient();
        // Nominatim erlaubt höchstens eine Anfrage pro Sekunde, deshalb gilt die Wartezeit für alle Instanzen gemeinsam.
        private static readonly SemaphoreSlim RateLimitGate = new(1, 1);
        private static DateTime _lastRequestAt = DateTime.MinValue;

        private readonly HttpClient _httpClient = SharedClient;
        private readonly string _cacheFilePath;
        private readonly Dictionary<string, GeocodingResult> _cache = new(StringComparer.OrdinalIgnoreCase);

        private static HttpClient CreateClient()
        {
            HttpClient client = new() { Timeout = TimeSpan.FromSeconds(12) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TherapiePlanner/2.0 (local desktop search)");
            return client;
        }

        public GeocodingService()
        {
            _cacheFilePath = AppPaths.GeocodingCacheFilePath;
            LoadCache();
        }

        public async Task<GeocodingResult?> GeocodeAsync(string query, CancellationToken cancellationToken)
        {
            string normalizedQuery = NormalizeCacheKey(query);

            if (string.IsNullOrWhiteSpace(normalizedQuery))
            {
                return null;
            }

            if (_cache.TryGetValue(normalizedQuery, out GeocodingResult? cachedResult))
            {
                return cachedResult;
            }

            string url =
                "https://nominatim.openstreetmap.org/search?format=jsonv2&limit=1&countrycodes=de&q=" +
                Uri.EscapeDataString(query.Trim());

            string json;
            await RateLimitGate.WaitAsync(cancellationToken);
            try
            {
                await RateLimitAsync(cancellationToken);
                using HttpResponseMessage response = await _httpClient.GetAsync(url, cancellationToken);
                response.EnsureSuccessStatusCode();
                json = await response.Content.ReadAsStringAsync(cancellationToken);
            }
            finally
            {
                RateLimitGate.Release();
            }
            using JsonDocument document = JsonDocument.Parse(json);

            JsonElement first = document.RootElement.EnumerateArray().FirstOrDefault();

            if (first.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (!TryGetDouble(first, "lat", out double latitude) ||
                !TryGetDouble(first, "lon", out double longitude))
            {
                return null;
            }

            GeocodingResult result = new()
            {
                Query = query.Trim(),
                Latitude = latitude,
                Longitude = longitude,
                DisplayName = TryGetString(first, "display_name")
            };

            _cache[normalizedQuery] = result;
            SaveCache();

            return result;
        }

        public async Task<SearchResultCandidate> GeocodeCandidateAsync(SearchResultCandidate candidate, CancellationToken cancellationToken)
        {
            if (candidate.Latitude.HasValue && candidate.Longitude.HasValue)
            {
                return candidate;
            }

            string address = string.Join(" ", new[]
            {
                candidate.Strasse,
                candidate.PLZ,
                candidate.Ort
            }.Where(value => !string.IsNullOrWhiteSpace(value)));

            if (string.IsNullOrWhiteSpace(address))
            {
                return candidate;
            }

            GeocodingResult? result = await GeocodeAsync(address, cancellationToken);

            if (result == null)
            {
                return candidate;
            }

            candidate.Latitude = result.Latitude;
            candidate.Longitude = result.Longitude;

            return candidate;
        }

        private static async Task RateLimitAsync(CancellationToken cancellationToken)
        {
            TimeSpan elapsed = DateTime.UtcNow - _lastRequestAt;

            if (elapsed < TimeSpan.FromSeconds(1.1))
            {
                await Task.Delay(TimeSpan.FromSeconds(1.1) - elapsed, cancellationToken);
            }

            _lastRequestAt = DateTime.UtcNow;
        }

        private void LoadCache()
        {
            try
            {
                if (!File.Exists(_cacheFilePath))
                {
                    return;
                }

                string json = File.ReadAllText(_cacheFilePath, Encoding.UTF8);
                Dictionary<string, GeocodingResult>? loadedCache =
                    JsonSerializer.Deserialize<Dictionary<string, GeocodingResult>>(json);

                if (loadedCache == null)
                {
                    return;
                }

                foreach (KeyValuePair<string, GeocodingResult> item in loadedCache)
                {
                    _cache[item.Key] = item.Value;
                }
            }
            catch
            {
                _cache.Clear();
            }
        }

        private void SaveCache()
        {
            Directory.CreateDirectory(AppPaths.DataFolderPath);
            string json = JsonSerializer.Serialize(_cache, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_cacheFilePath, json, Encoding.UTF8);
        }

        private static string NormalizeCacheKey(string query)
        {
            return (query ?? "").Trim().ToLowerInvariant();
        }

        private static bool TryGetDouble(JsonElement element, string propertyName, out double value)
        {
            value = 0;

            if (!element.TryGetProperty(propertyName, out JsonElement property))
            {
                return false;
            }

            return double.TryParse(
                property.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value);
        }

        private static string TryGetString(JsonElement element, string propertyName)
        {
            return element.TryGetProperty(propertyName, out JsonElement property)
                ? property.GetString() ?? ""
                : "";
        }
    }

    public class GeocodingResult
    {
        public string Query { get; set; } = "";
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public string DisplayName { get; set; } = "";
    }
}
