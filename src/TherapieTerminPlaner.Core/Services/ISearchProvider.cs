namespace TherapieTerminPlaner
{
    public interface ISearchProvider
    {
        string Name { get; }
        Task<SearchProviderResult> SearchAsync(OnlineSearchRequest request, CancellationToken cancellationToken);
    }
}
