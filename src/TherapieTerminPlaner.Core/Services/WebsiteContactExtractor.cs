namespace TherapieTerminPlaner
{
    public class WebsiteContactExtractor
    {
        public Task<SearchResultCandidate> TryEnrichAsync(SearchResultCandidate candidate, CancellationToken cancellationToken)
        {
            return Task.FromResult(candidate);
        }
    }
}
