namespace TherapieTerminPlaner
{
    public class OnlineSearchRequest
    {
        public string SearchText { get; set; } = "";
        public string LocationText { get; set; } = "";
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public int RadiusKm { get; set; } = 20;
        public bool IsNationwideSearch { get; set; }
        public string Bundesland { get; set; } = "";
        public bool UseElevenSixteen { get; set; } = true;
        public bool UseOpenStreetMap { get; set; } = true;
        public bool UseWebSearch { get; set; }
        public bool UseKvRegister { get; set; }
        public bool UseClinicSources { get; set; }
        public int MaxResultsPerProvider { get; set; } = 50;
        public List<string> SpecialtySearchTerms { get; set; } = new();
    }
}
