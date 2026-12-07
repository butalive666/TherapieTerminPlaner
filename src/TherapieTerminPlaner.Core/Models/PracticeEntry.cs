namespace TherapieTerminPlaner
{
    public class PracticeEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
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
        public string SourceId { get; set; } = "";
        public string RawSourceData { get; set; } = "";
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public double? DistanceKm { get; set; }
        public int QualityScore { get; set; }

        public string Status { get; set; } = "Neu";
        public string ErsteAnfrageAm { get; set; } = "";
        public string LetzteAnfrageAm { get; set; } = "";
        public string HatAntwort { get; set; } = "Nein";
        public string LetzteAntwortAm { get; set; } = "";
        public string WartezeitOderTermin { get; set; } = "";
        public string NaechsteAktion { get; set; } = "";
        public string WiedervorlageAm { get; set; } = "";
        public string Notizen { get; set; } = "";

        public int Prioritaet { get; set; }
    }
}
