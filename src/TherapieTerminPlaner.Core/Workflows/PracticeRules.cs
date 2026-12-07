using System.Globalization;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    /// <summary>
    /// Aus dem WinForms-Hauptfenster herausgelöste, UI-unabhängige Hilfsregeln für Praxisdaten.
    /// </summary>
    public static class PracticeRules
    {
        public static readonly string[] Statuses =
        {
            "Neu", "Ausgewählt", "Angefragt", "Antwort erhalten", "Termin möglich", "Warteliste",
            "Rückruf nötig", "Unterlagen nötig", "Absage", "Ungeeignet", "Wiedervorlage"
        };

        public static DateTime? TryParseDate(string? dateText)
        {
            if (string.IsNullOrWhiteSpace(dateText))
            {
                return null;
            }

            string trimmedDate = dateText.Trim();
            string[] formats = { "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd", "dd.MM.yy", "d.M.yy" };
            CultureInfo german = CultureInfo.GetCultureInfo("de-DE");

            if (DateTime.TryParseExact(trimmedDate, formats, german, DateTimeStyles.None, out DateTime parsedDate))
            {
                return parsedDate;
            }

            if (DateTime.TryParse(trimmedDate, german, DateTimeStyles.None, out parsedDate))
            {
                return parsedDate;
            }

            return null;
        }

        public static string NormalizeDateText(string? dateText)
        {
            if (string.IsNullOrWhiteSpace(dateText))
            {
                return "";
            }

            DateTime? parsedDate = TryParseDate(dateText);
            return parsedDate.HasValue ? parsedDate.Value.ToString("dd.MM.yyyy") : dateText.Trim();
        }

        public static void NormalizePracticeDates(PracticeEntry practice)
        {
            practice.ErsteAnfrageAm = NormalizeDateText(practice.ErsteAnfrageAm);
            practice.LetzteAnfrageAm = NormalizeDateText(practice.LetzteAnfrageAm);
            practice.LetzteAntwortAm = NormalizeDateText(practice.LetzteAntwortAm);
            practice.WiedervorlageAm = NormalizeDateText(practice.WiedervorlageAm);
        }

        public static string NormalizeEmailAddress(string? emailAddress)
        {
            string value = (emailAddress ?? "").Trim();
            Match angleMatch = Regex.Match(value, "<(?<email>[^>]+)>");
            if (angleMatch.Success)
            {
                value = angleMatch.Groups["email"].Value;
            }

            return value.Trim().ToLowerInvariant();
        }

        public static int CalculatePriority(PracticeEntry practice)
        {
            int priority = 0;
            string status = practice.Status?.Trim() ?? "";

            priority += status switch
            {
                "Neu" => 1000,
                "Ausgewählt" => 950,
                "Termin möglich" => 900,
                "Rückruf nötig" => 850,
                "Unterlagen nötig" => 800,
                "Antwort erhalten" => 700,
                "Warteliste" => 600,
                "Wiedervorlage" => 550,
                "Angefragt" => 400,
                "Absage" => -500,
                "Ungeeignet" => -800,
                _ => 0
            };

            if (string.Equals(practice.HatAntwort, "Ja", StringComparison.OrdinalIgnoreCase))
            {
                priority += 50;
            }

            DateTime today = DateTime.Today;
            DateTime? followUpDate = TryParseDate(practice.WiedervorlageAm);
            if (followUpDate.HasValue)
            {
                if (followUpDate.Value.Date <= today)
                {
                    priority += 250;
                }
                else if ((followUpDate.Value.Date - today).Days <= 7)
                {
                    priority += 100;
                }
            }

            DateTime? lastRequestDate = TryParseDate(practice.LetzteAnfrageAm);
            if (status == "Angefragt" && lastRequestDate.HasValue &&
                (today - lastRequestDate.Value.Date).Days >= 14 &&
                !string.Equals(practice.HatAntwort, "Ja", StringComparison.OrdinalIgnoreCase))
            {
                priority += 300;
            }

            return priority;
        }

        public static PracticeEntry ConvertSearchCandidateToPractice(SearchResultCandidate candidate)
        {
            string sources = candidate.SourcesText;
            List<string> notes = new();
            if (!candidate.HasEmail)
            {
                notes.Add("Ohne E-Mail übernommen.");
            }

            notes.Add(candidate.DistanceKm.HasValue
                ? $"Entfernung laut Online-Suche: {candidate.DistanceKm.Value:0.0} km."
                : "Keine sichere Distanzprüfung möglich.");
            if (!string.IsNullOrWhiteSpace(candidate.Notes))
            {
                notes.Add(candidate.Notes);
            }

            return new PracticeEntry
            {
                Name = candidate.Name,
                Typ = candidate.Typ,
                Email = candidate.Email,
                Telefon = candidate.Telefon,
                Website = candidate.Website,
                Strasse = candidate.Strasse,
                PLZ = candidate.PLZ,
                Ort = candidate.Ort,
                OpeningHours = candidate.OpeningHours,
                SourceId = candidate.SourceId,
                RawSourceData = candidate.RawSourceData,
                Latitude = candidate.Latitude,
                Longitude = candidate.Longitude,
                DistanceKm = candidate.DistanceKm,
                QualityScore = candidate.QualityScore,
                Quelle = string.IsNullOrWhiteSpace(sources) ? "Online-Suche" : "Online-Suche: " + sources,
                Status = "Neu",
                HatAntwort = "Nein",
                Notizen = string.Join("\r\n", notes)
            };
        }
    }
}
