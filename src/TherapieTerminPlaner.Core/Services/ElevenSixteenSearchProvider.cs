namespace TherapieTerminPlaner
{
    public class ElevenSixteenSearchProvider : ISearchProvider
    {
        public string Name => "116117";

        private static readonly string[] Fachrichtungen =
        {
            "Psychiatrie",
            "Psychiatrie und Psychotherapie",
            "Neurologie",
            "Neurologie und Psychiatrie",
            "Nervenarzt",
            "Psychotherapie",
            "Psychosomatik",
            "Institutsambulanz",
            "Ambulanz",
            "MVZ Psychiatrie",
            "MVZ Neurologie"
        };

        public Task<SearchProviderResult> SearchAsync(OnlineSearchRequest request, CancellationToken cancellationToken)
        {
            SearchProviderResult result = SearchProviderResult.Warning(
                Name,
                "116117 ist als Provider vorbereitet, aber es ist keine stabile öffentliche Hintergrund-Schnittstelle konfiguriert. Die Suche wurde übersprungen.");

            IReadOnlyList<string> fachrichtungen = request.SpecialtySearchTerms.Count > 0
                ? request.SpecialtySearchTerms
                : Fachrichtungen;

            result.DebugMessages.Add("Vorbereitete Fachrichtungen: " + string.Join(", ", fachrichtungen));
            result.DebugMessages.Add("116117 sollte später fachrichtungsbasiert abgefragt werden, nicht nur mit freien ADHS-Schlagwörtern.");

            return Task.FromResult(result);
        }
    }
}
