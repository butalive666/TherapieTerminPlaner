using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace TherapieTerminPlaner
{
    public class OpenStreetMapSearchProvider : ISearchProvider
    {
        // Ein gemeinsamer HttpClient für alle Suchen: vermeidet neue Verbindungen und offene Sockets je Suche.
        private static readonly HttpClient SharedClient = CreateClient();
        private readonly HttpClient _httpClient = SharedClient;

        public string Name => "OpenStreetMap";

        private static HttpClient CreateClient()
        {
            HttpClient client = new() { Timeout = TimeSpan.FromSeconds(70) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TherapiePlanner/2.0 (local desktop search)");
            return client;
        }

        public async Task<SearchProviderResult> SearchAsync(OnlineSearchRequest request, CancellationToken cancellationToken)
        {
            if (request.IsNationwideSearch)
            {
                return SearchProviderResult.Warning(
                    Name,
                    "OpenStreetMap/Overpass wird bei bundesweiter Suche uebersprungen, weil eine bundesweite Overpass-Abfrage zu gross waere.");
            }

            if (!request.Latitude.HasValue || !request.Longitude.HasValue)
            {
                return SearchProviderResult.Failed(Name, "OpenStreetMap-Suche benötigt Koordinaten.");
            }

            string query = BuildOverpassQuery(request.Latitude.Value, request.Longitude.Value, request.RadiusKm);
            List<string> errors = new();
            foreach (string endpoint in Endpoints)
            {
                try
                {
                    SearchProviderResult result = await QueryEndpointAsync(endpoint, query, request, cancellationToken);
                    result.DebugMessages.Insert(0, "Overpass-Server: " + endpoint);
                    if (errors.Count > 0) result.DebugMessages.AddRange(errors);
                    return result;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (OperationCanceledException)
                {
                    errors.Add($"{endpoint}: Zeitüberschreitung");
                }
                catch (Exception ex)
                {
                    errors.Add($"{endpoint}: {ex.Message}");
                }
            }

            SearchProviderResult failed = SearchProviderResult.Failed(Name,
                "Die OpenStreetMap-Server haben nicht rechtzeitig geantwortet. Bitte später erneut versuchen oder den Radius verkleinern.");
            failed.DebugMessages.AddRange(errors);
            return failed;
        }

        private static readonly string[] Endpoints =
        {
            "https://overpass-api.de/api/interpreter",
            "https://overpass.kumi.systems/api/interpreter",
            "https://overpass.private.coffee/api/interpreter"
        };

        private async Task<SearchProviderResult> QueryEndpointAsync(string endpoint, string query, OnlineSearchRequest request, CancellationToken cancellationToken)
        {
            {
                using StringContent content = new(
                    "data=" + Uri.EscapeDataString(query),
                    Encoding.UTF8,
                    "application/x-www-form-urlencoded");
                using HttpResponseMessage response = await _httpClient.PostAsync(endpoint, content, cancellationToken);
                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync(cancellationToken);
                if (json.Contains("\"remark\"", StringComparison.Ordinal) &&
                    (json.Contains("runtime error", StringComparison.OrdinalIgnoreCase) || json.Contains("timed out", StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException("Der Server hat die Abfrage wegen Überlastung abgebrochen.");
                }
                OsmParseResult parseResult = ParseOverpassJson(json, request.MaxResultsPerProvider, request.SearchText);

                SearchProviderResult result = SearchProviderResult.Successful(Name, parseResult.Candidates);
                result.DebugMessages.Add($"Roh-Treffer: {parseResult.RawCount}");
                result.DebugMessages.Add($"Fachlich verworfen: {parseResult.FilteredOutCount}");
                result.DebugMessages.Add($"Relevante OSM-Treffer: {parseResult.Candidates.Count}");

                if (parseResult.FilteredOutCount > 0)
                {
                    result.Warnings.Add($"{parseResult.FilteredOutCount} allgemeine OSM-Arzt-Treffer wurden wegen fehlender ADHS-naher Fachrichtung ausgefiltert.");
                }

                return result;
            }
        }

        private static string BuildOverpassQuery(double latitude, double longitude, int radiusKm)
        {
            int radiusMeters = Math.Max(1, radiusKm) * 1000;
            string lat = latitude.ToString(CultureInfo.InvariantCulture);
            string lon = longitude.ToString(CultureInfo.InvariantCulture);

            return
                "[out:json][timeout:60];" +
                "(" +
                $"node[\"amenity\"=\"doctors\"](around:{radiusMeters},{lat},{lon});" +
                $"way[\"amenity\"=\"doctors\"](around:{radiusMeters},{lat},{lon});" +
                $"relation[\"amenity\"=\"doctors\"](around:{radiusMeters},{lat},{lon});" +
                $"node[\"amenity\"=\"clinic\"](around:{radiusMeters},{lat},{lon});" +
                $"way[\"amenity\"=\"clinic\"](around:{radiusMeters},{lat},{lon});" +
                $"relation[\"amenity\"=\"clinic\"](around:{radiusMeters},{lat},{lon});" +
                $"node[\"healthcare\"=\"doctor\"](around:{radiusMeters},{lat},{lon});" +
                $"way[\"healthcare\"=\"doctor\"](around:{radiusMeters},{lat},{lon});" +
                $"relation[\"healthcare\"=\"doctor\"](around:{radiusMeters},{lat},{lon});" +
                $"node[\"healthcare\"=\"psychotherapist\"](around:{radiusMeters},{lat},{lon});" +
                $"way[\"healthcare\"=\"psychotherapist\"](around:{radiusMeters},{lat},{lon});" +
                $"relation[\"healthcare\"=\"psychotherapist\"](around:{radiusMeters},{lat},{lon});" +
                ");out center tags;";
        }

        private static OsmParseResult ParseOverpassJson(string json, int maxResults, string searchText)
        {
            List<SearchResultCandidate> candidates = new();
            int rawCount = 0;
            int filteredOutCount = 0;

            using JsonDocument document = JsonDocument.Parse(json);

            if (!document.RootElement.TryGetProperty("elements", out JsonElement elements))
            {
                return new OsmParseResult();
            }

            foreach (JsonElement element in elements.EnumerateArray())
            {
                if (!element.TryGetProperty("tags", out JsonElement tags))
                {
                    continue;
                }

                string name = GetTag(tags, "name");

                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                rawCount++;

                if (!IsRelevantForAdultAdhdSearch(tags, searchText))
                {
                    filteredOutCount++;
                    continue;
                }

                SearchResultCandidate candidate = new()
                {
                    Name = name,
                    Typ = BuildType(tags),
                    Email = FirstNonEmpty(GetTag(tags, "email"), GetTag(tags, "contact:email")),
                    Telefon = FirstNonEmpty(GetTag(tags, "phone"), GetTag(tags, "contact:phone")),
                    Website = FirstNonEmpty(GetTag(tags, "website"), GetTag(tags, "contact:website")),
                    Strasse = BuildStreet(tags),
                    PLZ = GetTag(tags, "addr:postcode"),
                    Ort = GetTag(tags, "addr:city"),
                    Quelle = "OpenStreetMap",
                    Sources = new List<string> { "OpenStreetMap" },
                    SourceId = GetOsmId(element),
                    RawSourceData = element.GetRawText()
                };

                if (TryGetCoordinate(element, out double latitude, out double longitude))
                {
                    candidate.Latitude = latitude;
                    candidate.Longitude = longitude;
                }

                AddMatchedKeyword(candidate, GetTag(tags, "healthcare:speciality"));
                AddMatchedKeyword(candidate, GetTag(tags, "description"));
                AddMatchedKeyword(candidate, GetTag(tags, "operator"));
                AddMatchedKeyword(candidate, GetTag(tags, "name"));

                candidates.Add(candidate);

                if (candidates.Count >= maxResults)
                {
                    break;
                }
            }

            return new OsmParseResult
            {
                Candidates = candidates,
                RawCount = rawCount,
                FilteredOutCount = filteredOutCount
            };
        }

        private static bool IsRelevantForAdultAdhdSearch(JsonElement tags, string searchText)
        {
            string searchable = string.Join(" ", new[]
            {
                GetTag(tags, "name"),
                GetTag(tags, "healthcare"),
                GetTag(tags, "amenity"),
                GetTag(tags, "healthcare:speciality"),
                GetTag(tags, "speciality"),
                GetTag(tags, "description"),
                GetTag(tags, "operator"),
                GetTag(tags, "brand"),
                GetTag(tags, "office")
            }).ToLowerInvariant();

            searchable = searchable
                .Replace("ä", "ae")
                .Replace("ö", "oe")
                .Replace("ü", "ue")
                .Replace("ß", "ss");

            string[] relevantTerms =
            {
                "adhs",
                "add",
                "psychiatr",
                "psychotherap",
                "psychosom",
                "neurolog",
                "nervenarzt",
                "nervenaerzt",
                "institutsambulanz",
                "ambulanz",
                "mvz psychiatr",
                "mvz neurolog",
                "mental",
                "adult",
                "erwachsen"
            };

            return relevantTerms.Any(term => searchable.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        private static bool TryGetCoordinate(JsonElement element, out double latitude, out double longitude)
        {
            latitude = 0;
            longitude = 0;

            if (TryGetDouble(element, "lat", out latitude) &&
                TryGetDouble(element, "lon", out longitude))
            {
                return true;
            }

            if (element.TryGetProperty("center", out JsonElement center) &&
                TryGetDouble(center, "lat", out latitude) &&
                TryGetDouble(center, "lon", out longitude))
            {
                return true;
            }

            return false;
        }

        private static bool TryGetDouble(JsonElement element, string name, out double value)
        {
            value = 0;

            if (!element.TryGetProperty(name, out JsonElement property))
            {
                return false;
            }

            return property.TryGetDouble(out value);
        }

        private static string GetTag(JsonElement tags, string name)
        {
            return tags.TryGetProperty(name, out JsonElement value)
                ? value.GetString() ?? ""
                : "";
        }

        private static string BuildType(JsonElement tags)
        {
            string healthcare = GetTag(tags, "healthcare");
            string amenity = GetTag(tags, "amenity");
            string speciality = GetTag(tags, "healthcare:speciality");

            return string.Join(", ", new[] { healthcare, amenity, speciality }
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase));
        }

        private static string BuildStreet(JsonElement tags)
        {
            string street = GetTag(tags, "addr:street");
            string houseNumber = GetTag(tags, "addr:housenumber");

            return string.Join(" ", new[] { street, houseNumber }.Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        private static string FirstNonEmpty(params string[] values)
        {
            return values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";
        }

        private static string GetOsmId(JsonElement element)
        {
            string type = element.TryGetProperty("type", out JsonElement typeElement)
                ? typeElement.GetString() ?? "osm"
                : "osm";

            string id = element.TryGetProperty("id", out JsonElement idElement)
                ? idElement.ToString()
                : "";

            return $"{type}/{id}";
        }

        private static void AddMatchedKeyword(SearchResultCandidate candidate, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            foreach (string part in value.Split(new[] { ';', ',', '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string keyword = part.Trim();

                if (!candidate.MatchedKeywords.Contains(keyword, StringComparer.OrdinalIgnoreCase))
                {
                    candidate.MatchedKeywords.Add(keyword);
                }
            }
        }

        private class OsmParseResult
        {
            public List<SearchResultCandidate> Candidates { get; set; } = new();
            public int RawCount { get; set; }
            public int FilteredOutCount { get; set; }
        }
    }
}
