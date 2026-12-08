namespace TherapieTerminPlaner
{
    public class SearchResultCandidate
    {
        public bool IsSelected { get; set; }
        public string Name { get; set; } = "";
        public string Typ { get; set; } = "";
        public string Email { get; set; } = "";
        public string Telefon { get; set; } = "";
        public string Website { get; set; } = "";
        public string OpeningHours { get; set; } = "";
        public string Strasse { get; set; } = "";
        public string PLZ { get; set; } = "";
        public string Ort { get; set; } = "";
        public string Quelle { get; set; } = "";
        public List<string> Sources { get; set; } = new();
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public double? DistanceKm { get; set; }
        public string Notes { get; set; } = "";
        public List<string> MatchedKeywords { get; set; } = new();
        public int QualityScore { get; set; }
        public bool HasEmail => !string.IsNullOrWhiteSpace(Email);
        public bool HasWebsite => !string.IsNullOrWhiteSpace(Website);
        public string SourceId { get; set; } = "";
        public string RawSourceData { get; set; } = "";
        public string SourcesText => Sources.Count == 0 ? Quelle : string.Join(", ", Sources.Distinct(StringComparer.OrdinalIgnoreCase));
        public string DistanceText => DistanceKm.HasValue ? $"{DistanceKm.Value:0.0} km" : "ohne Distanzprüfung";
        public string EmailDisplay => HasEmail ? Email : "ohne E-Mail";
    }
}
