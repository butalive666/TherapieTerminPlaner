using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace TherapieTerminPlaner
{
    /// <summary>CSV-Import und -Export der Rohdaten (aus RawDataControl der WinForms-Version).</summary>
    public static class PracticeCsv
    {
        public static List<PracticeEntry> Read(string filePath)
        {
            using TextFieldParser parser = new(filePath, Encoding.UTF8)
            {
                TextFieldType = FieldType.Delimited,
                HasFieldsEnclosedInQuotes = true
            };
            parser.SetDelimiters(";");
            if (parser.EndOfData) return new List<PracticeEntry>();

            string[]? headers = parser.ReadFields();
            if (headers == null || headers.Length == 0) return new List<PracticeEntry>();

            Dictionary<string, int> headerIndex = new(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < headers.Length; i++)
            {
                string normalizedHeader = NormalizeCsvHeader(headers[i]);
                if (!headerIndex.ContainsKey(normalizedHeader)) headerIndex.Add(normalizedHeader, i);
            }

            List<PracticeEntry> practices = new();
            while (!parser.EndOfData)
            {
                string[]? fields = parser.ReadFields();
                if (fields == null) continue;
                PracticeEntry practice = CreatePracticeFromCsvRow(fields, headerIndex);
                if (!string.IsNullOrWhiteSpace(practice.Name + practice.Email + practice.Telefon + practice.Website +
                                               practice.Strasse + practice.PLZ + practice.Ort))
                {
                    practices.Add(practice);
                }
            }

            return practices;
        }

        private static PracticeEntry CreatePracticeFromCsvRow(string[] fields, Dictionary<string, int> headerIndex)
        {
            string Get(string column) => GetCsvValue(fields, headerIndex, column);
            PracticeEntry practice = new()
            {
                Name = Get("Name"),
                Typ = Get("Typ"),
                Email = Get("Email"),
                Telefon = Get("Telefon"),
                Website = Get("Website"),
                OpeningHours = Get("OpeningHours"),
                Strasse = Get("Strasse"),
                PLZ = Get("PLZ"),
                Ort = Get("Ort"),
                Quelle = Get("Quelle"),
                SourceId = Get("SourceId"),
                RawSourceData = Get("RawSourceData"),
                Status = Get("Status"),
                ErsteAnfrageAm = Get("ErsteAnfrageAm"),
                LetzteAnfrageAm = Get("LetzteAnfrageAm"),
                HatAntwort = Get("HatAntwort"),
                LetzteAntwortAm = Get("LetzteAntwortAm"),
                WartezeitOderTermin = Get("WartezeitOderTermin"),
                NaechsteAktion = Get("NaechsteAktion"),
                WiedervorlageAm = Get("WiedervorlageAm"),
                Notizen = Get("Notizen")
            };

            practice.Latitude = ParseNullableDouble(Get("Latitude"));
            practice.Longitude = ParseNullableDouble(Get("Longitude"));
            practice.DistanceKm = ParseNullableDouble(Get("DistanceKm"));
            practice.QualityScore = int.TryParse(Get("QualityScore"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int score) ? score : 0;

            if (string.IsNullOrWhiteSpace(practice.Status)) practice.Status = "Neu";
            if (string.IsNullOrWhiteSpace(practice.HatAntwort)) practice.HatAntwort = "Nein";
            if (string.IsNullOrWhiteSpace(practice.Quelle)) practice.Quelle = "CSV";
            return practice;
        }

        private static string GetCsvValue(string[] fields, Dictionary<string, int> headerIndex, string columnName)
        {
            string normalizedColumnName = NormalizeCsvHeader(columnName);
            if (!headerIndex.TryGetValue(normalizedColumnName, out int index) || index < 0 || index >= fields.Length) return "";
            string value = fields[index]?.Trim() ?? "";
            // Beim Export vorangestelltes Hochkomma (Schutz vor Formeln) wieder entfernen.
            return value.Length > 1 && value[0] == '\'' && FormulaStart(value[1]) ? value[1..] : value;
        }

        private static string NormalizeCsvHeader(string header)
        {
            string value = (header ?? "").Trim().ToLowerInvariant();
            value = value.Replace(" ", "").Replace("_", "").Replace("-", "").Replace(".", "");
            value = value.Replace("emailadresse", "email");
            value = value.Replace("telefonnummer", "telefon");
            value = value.Replace("straße", "strasse");
            value = value.Replace("oeffnungszeiten", "openinghours");
            value = value.Replace("öffnungszeiten", "openinghours");
            value = value.Replace("fachrichtung", "typ");
            value = value.Replace("source", "quelle");
            value = value.Replace("sources", "quelle");
            return value;
        }

        public static void Write(string filePath, IEnumerable<PracticeEntry> practices)
        {
            List<string> lines = new()
            {
                "Name;Typ;Email;Telefon;Website;OpeningHours;Strasse;PLZ;Ort;Quelle;SourceId;Latitude;Longitude;DistanceKm;QualityScore;Status;ErsteAnfrageAm;LetzteAnfrageAm;HatAntwort;LetzteAntwortAm;WartezeitOderTermin;NaechsteAktion;WiedervorlageAm;Notizen"
            };

            foreach (PracticeEntry practice in practices)
            {
                lines.Add(string.Join(";",
                    EscapeCsv(practice.Name), EscapeCsv(practice.Typ), EscapeCsv(practice.Email), EscapeCsv(practice.Telefon),
                    EscapeCsv(practice.Website), EscapeCsv(practice.OpeningHours), EscapeCsv(practice.Strasse), EscapeCsv(practice.PLZ),
                    EscapeCsv(practice.Ort), EscapeCsv(practice.Quelle), EscapeCsv(practice.SourceId),
                    EscapeCsv(FormatDouble(practice.Latitude)), EscapeCsv(FormatDouble(practice.Longitude)),
                    EscapeCsv(FormatDouble(practice.DistanceKm)), EscapeCsv(practice.QualityScore.ToString(CultureInfo.InvariantCulture)),
                    EscapeCsv(practice.Status), EscapeCsv(practice.ErsteAnfrageAm), EscapeCsv(practice.LetzteAnfrageAm),
                    EscapeCsv(practice.HatAntwort), EscapeCsv(practice.LetzteAntwortAm), EscapeCsv(practice.WartezeitOderTermin),
                    EscapeCsv(practice.NaechsteAktion), EscapeCsv(practice.WiedervorlageAm), EscapeCsv(practice.Notizen)));
            }

            File.WriteAllLines(filePath, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }

        private static bool FormulaStart(char c) => c is '=' or '+' or '-' or '@' or '\t' or '\r';

        private static string EscapeCsv(string value)
        {
            value ??= "";
            // Schutz vor CSV-/Formel-Injection: Daten aus Websuchen könnten sonst in Excel oder LibreOffice
            // als Formel ausgeführt werden (z. B. "=HYPERLINK(...)"). Ein Hochkomma macht sie zu Text.
            if (value.Length > 0 && FormulaStart(value[0]) && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            {
                value = "'" + value;
            }
            bool mustQuote = value.Contains(';') || value.Contains('"') || value.Contains('\r') || value.Contains('\n');
            value = value.Replace("\"", "\"\"");
            return mustQuote ? "\"" + value + "\"" : value;
        }

        private static double? ParseNullableDouble(string value) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ||
            double.TryParse(value, NumberStyles.Float, CultureInfo.GetCultureInfo("de-DE"), out parsed)
                ? parsed
                : null;

        private static string FormatDouble(double? value) =>
            value.HasValue ? value.Value.ToString("0.########", CultureInfo.InvariantCulture) : "";
    }
}
