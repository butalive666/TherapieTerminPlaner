namespace TherapieTerminPlaner
{
    public class WebSearchProvider : ISearchProvider
    {
        private readonly OnlineSearchSettings _settings;

        public string Name => "Internetsuche";

        public WebSearchProvider(OnlineSearchSettings settings)
        {
            _settings = settings;
        }

        public Task<SearchProviderResult> SearchAsync(OnlineSearchRequest request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(_settings.WebSearchProvider) ||
                string.IsNullOrWhiteSpace(_settings.WebSearchApiKey))
            {
                return Task.FromResult(SearchProviderResult.Warning(
                    Name,
                    "Internetsuche ist nicht konfiguriert."));
            }

            return Task.FromResult(SearchProviderResult.Warning(
                Name,
                "Internetsuche ist vorbereitet, aber für den gewählten API-Anbieter noch nicht implementiert."));
        }
    }
}
