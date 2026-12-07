using System.Globalization;

namespace TherapieTerminPlaner
{
    public static class DateTextFormatter
    {
        private static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");

        public static string FormatDate(DateTime date)
        {
            return date.ToString("dd.MM.yyyy", GermanCulture);
        }

        public static string FormatSortTimestamp(DateTime date)
        {
            return date.ToString("O", CultureInfo.InvariantCulture);
        }

        public static string NormalizeDateText(string dateText)
        {
            if (string.IsNullOrWhiteSpace(dateText))
            {
                return "";
            }

            if (DateTime.TryParse(dateText, GermanCulture, DateTimeStyles.None, out DateTime parsedDate) ||
                DateTime.TryParse(dateText, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedDate))
            {
                return FormatDate(parsedDate);
            }

            return dateText.Trim();
        }

        public static DateTime? ParseSortTimestamp(string sortTimestamp)
        {
            if (DateTime.TryParse(
                    sortTimestamp,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind,
                    out DateTime parsedDate))
            {
                return parsedDate;
            }

            return null;
        }
    }
}
