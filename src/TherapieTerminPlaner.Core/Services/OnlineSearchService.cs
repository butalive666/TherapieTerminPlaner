namespace TherapieTerminPlaner
{
    public class OnlineSearchService
    {
        private readonly AppSettings _settings;
        private readonly GeocodingService _geocodingService = new();
        private readonly DistanceService _distanceService = new();
        private readonly SearchResultMerger _merger = new();
        private readonly KvProviderFactory _kvProviderFactory = new();

        public OnlineSearchService(AppSettings settings)
        {
            _settings = settings;
        }

        public async Task<OnlineSearchResult> SearchAsync(
            OnlineSearchRequest request,
            IProgress<string>? progress,
            CancellationToken cancellationToken)
        {
            OnlineSearchResult result = new();

            progress?.Report("Geocodiere Suchort...");
            result.DebugMessages.Add(request.IsNationwideSearch
                ? $"Suchort: {request.LocationText}, Radius: bundesweit"
                : $"Suchort: {request.LocationText}, Radius: {request.RadiusKm} km");
            GeocodingResult? location;
            try
            {
                location = await _geocodingService.GeocodeAsync(request.LocationText, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                result.Warnings.Add("Der Suchort konnte nicht ermittelt werden: Der Kartendienst hat nicht rechtzeitig geantwortet.");
                return result;
            }
            catch (HttpRequestException ex)
            {
                result.Warnings.Add("Der Suchort konnte nicht ermittelt werden: " + ex.Message);
                return result;
            }

            if (location == null)
            {
                result.Warnings.Add("PLZ oder Ort konnte nicht geocodiert werden.");
                result.DebugMessages.Add("Geocoding fehlgeschlagen.");
                return result;
            }

            request.Latitude = location.Latitude;
            request.Longitude = location.Longitude;
            result.DebugMessages.Add($"Geocoding: {location.DisplayName} ({location.Latitude:0.000000}, {location.Longitude:0.000000})");

            List<ISearchProvider> providers = BuildProviders(request);
            result.DebugMessages.Add("Aktive Provider: " + string.Join(", ", providers.Select(provider => provider.Name)));

            if (providers.Count == 0)
            {
                if (request.UseClinicSources)
                {
                    result.Warnings.Add("Kliniken/Ambulanzen/MVZ sind als eigene Quelle vorbereitet, aber noch nicht implementiert.");
                    result.DebugMessages.Add("Keine ausführbare Provider-Quelle aktiv; Kliniken/Ambulanzen/MVZ sind vorbereitet.");
                    return result;
                }

                result.Warnings.Add("Es ist keine Suchquelle aktiviert.");
                return result;
            }

            progress?.Report("Starte Suchquellen...");

            List<SearchProviderResult> providerResults = new();

            IEnumerable<Task<SearchProviderResult>> providerTasks = providers
                .Select(provider => RunProviderSafelyAsync(provider, request, cancellationToken));

            providerResults.AddRange(await Task.WhenAll(providerTasks));

            foreach (SearchProviderResult providerResult in providerResults)
            {
                result.ProviderResults.Add(providerResult);

                if (!providerResult.Success && !string.IsNullOrWhiteSpace(providerResult.ErrorMessage))
                {
                    result.Warnings.Add($"{providerResult.ProviderName}: {providerResult.ErrorMessage}");
                }

                foreach (string warning in providerResult.Warnings)
                {
                    result.Warnings.Add($"{providerResult.ProviderName}: {warning}");
                }

                result.DebugMessages.Add($"{providerResult.ProviderName}: {providerResult.Candidates.Count} Kandidat(en), Erfolg: {providerResult.Success}");

                foreach (string debugMessage in providerResult.DebugMessages)
                {
                    result.DebugMessages.Add($"{providerResult.ProviderName}: {debugMessage}");
                }
            }

            if (request.UseClinicSources)
            {
                result.Warnings.Add("Kliniken/Ambulanzen/MVZ sind als eigene Quelle vorbereitet, aber noch nicht implementiert.");
            }

            List<SearchResultCandidate> candidates = providerResults
                .SelectMany(providerResult => providerResult.Candidates)
                .ToList();
            result.DebugMessages.Add($"Vor Radiusprüfung: {candidates.Count} Kandidat(en).");

            progress?.Report("Geocodiere Treffer und prüfe Radius...");

            foreach (SearchResultCandidate candidate in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!candidate.Latitude.HasValue || !candidate.Longitude.HasValue)
                {
                    try
                    {
                        await _geocodingService.GeocodeCandidateAsync(candidate, cancellationToken);
                    }
                    catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
                    {
                        result.DebugMessages.Add($"Geocoding für {candidate.Name} fehlgeschlagen: {ex.Message}");
                    }
                }

                ApplyDistance(request, candidate);
            }

            if (!request.IsNationwideSearch)
            {
                candidates = candidates
                    .Where(candidate => !candidate.DistanceKm.HasValue || candidate.DistanceKm.Value <= request.RadiusKm)
                    .ToList();
            }
            result.DebugMessages.Add($"Nach Radiusprüfung: {candidates.Count} Kandidat(en).");

            foreach (SearchResultCandidate candidate in candidates.Where(candidate => !candidate.DistanceKm.HasValue))
            {
                AppendNote(candidate, "Ohne Koordinate, daher keine sichere Distanzprüfung.");
            }

            progress?.Report("Führe Dubletten zusammen...");

            result.Candidates = _merger.Merge(candidates);
            result.DebugMessages.Add($"Nach Deduplizierung: {result.Candidates.Count} Treffer.");
            result.SearchLatitude = request.Latitude;
            result.SearchLongitude = request.Longitude;

            progress?.Report($"Fertig: {result.Candidates.Count} Treffer.");

            return result;
        }

        private List<ISearchProvider> BuildProviders(OnlineSearchRequest request)
        {
            List<ISearchProvider> providers = new();

            if (request.UseOpenStreetMap)
            {
                providers.Add(new OpenStreetMapSearchProvider());
            }

            if (request.UseElevenSixteen)
            {
                providers.Add(new ElevenSixteenSearchProvider());
            }

            if (request.UseWebSearch)
            {
                providers.Add(new WebSearchProvider(_settings.OnlineSearch));
            }

            if (request.UseKvRegister)
            {
                providers.Add(_kvProviderFactory.Create(request.Bundesland));
            }

            return providers;
        }

        private static async Task<SearchProviderResult> RunProviderSafelyAsync(
            ISearchProvider provider,
            OnlineSearchRequest request,
            CancellationToken cancellationToken)
        {
            try
            {
                return await provider.SearchAsync(request, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return SearchProviderResult.Failed(provider.Name, "Zeitüberschreitung: Die Quelle hat nicht rechtzeitig geantwortet.");
            }
            catch (Exception ex)
            {
                return SearchProviderResult.Failed(provider.Name, ex.Message);
            }
        }

        private void ApplyDistance(OnlineSearchRequest request, SearchResultCandidate candidate)
        {
            if (!request.Latitude.HasValue ||
                !request.Longitude.HasValue ||
                !candidate.Latitude.HasValue ||
                !candidate.Longitude.HasValue)
            {
                return;
            }

            candidate.DistanceKm = _distanceService.CalculateDistanceKm(
                request.Latitude.Value,
                request.Longitude.Value,
                candidate.Latitude.Value,
                candidate.Longitude.Value);
        }

        private static void AppendNote(SearchResultCandidate candidate, string note)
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
    }

    public class OnlineSearchResult
    {
        public List<SearchResultCandidate> Candidates { get; set; } = new();
        public List<SearchProviderResult> ProviderResults { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<string> DebugMessages { get; set; } = new();
        public double? SearchLatitude { get; set; }
        public double? SearchLongitude { get; set; }
    }
}
