namespace TherapieTerminPlaner
{
    public static class AppPaths
    {
        public static string DataFolderPath => Path.Combine(GetBaseFolder(), "TherapieTerminPlaner");

        private static string GetBaseFolder()
        {
            // Unter macOS/Linux liefert GetFolderPath einen leeren Pfad, wenn der Ordner noch nicht
            // existiert. Deshalb wird er bei Bedarf angelegt bzw. über HOME ermittelt.
            if (OperatingSystem.IsMacOS())
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(home, "Library", "Application Support");
            }

            string folder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create);
            if (!string.IsNullOrWhiteSpace(folder))
            {
                return folder;
            }

            string xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? "";
            return !string.IsNullOrWhiteSpace(xdg)
                ? xdg
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        }

        public static string DatabaseFolderPath => Path.Combine(DataFolderPath, "Data");
        public static string RulesFolderPath => Path.Combine(DataFolderPath, "Rules");
        public static string TemplateFolderPath => Path.Combine(DataFolderPath, "Templates");
        public static string PracticeDataRootPath => Path.Combine(DataFolderPath, "Practices");
        public static string LogsFolderPath => Path.Combine(DataFolderPath, "Logs");

        public static string DatabaseFilePath => Path.Combine(DatabaseFolderPath, "therapie-termin-planer.db");
        public static string SettingsFilePath => Path.Combine(DataFolderPath, "settings.json");
        public static string MailHistoryFilePath => Path.Combine(DataFolderPath, "mailhistory.json");
        internal static string GeocodingCacheFilePath => Path.Combine(DataFolderPath, "geocoding-cache.json");
        public static string MailAnalysisRulesFilePath => Path.Combine(RulesFolderPath, "MailAnalysisRules.json");

        public static string GetPracticeFolderPath(PracticeEntry practice)
        {
            return Path.Combine(PracticeDataRootPath, SanitizePathSegment(practice.Id));
        }

        public static string GetPracticeMailHistoryFilePath(PracticeEntry practice)
        {
            return Path.Combine(GetPracticeFolderPath(practice), "mailhistory.json");
        }

        public static string GetPracticeDocumentsFolderPath(PracticeEntry practice)
        {
            return Path.Combine(GetPracticeFolderPath(practice), "Documents");
        }

        private static string SanitizePathSegment(string value)
        {
            string safeValue = string.IsNullOrWhiteSpace(value)
                ? Guid.NewGuid().ToString("N")
                : value.Trim();

            foreach (char invalidChar in Path.GetInvalidFileNameChars())
            {
                safeValue = safeValue.Replace(invalidChar, '_');
            }

            return safeValue;
        }
    }
}
