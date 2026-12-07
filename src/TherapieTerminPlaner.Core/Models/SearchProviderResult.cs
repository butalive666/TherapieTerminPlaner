namespace TherapieTerminPlaner
{
    public class SearchProviderResult
    {
        public string ProviderName { get; set; } = "";
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = "";
        public List<SearchResultCandidate> Candidates { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
        public List<string> DebugMessages { get; set; } = new();

        public static SearchProviderResult Successful(string providerName, IEnumerable<SearchResultCandidate> candidates)
        {
            return new SearchProviderResult
            {
                ProviderName = providerName,
                Success = true,
                Candidates = candidates.ToList()
            };
        }

        public static SearchProviderResult Warning(string providerName, string warning)
        {
            return new SearchProviderResult
            {
                ProviderName = providerName,
                Success = true,
                Warnings = new List<string> { warning }
            };
        }

        public static SearchProviderResult Failed(string providerName, string errorMessage)
        {
            return new SearchProviderResult
            {
                ProviderName = providerName,
                Success = false,
                ErrorMessage = errorMessage
            };
        }
    }
}
