namespace TherapiePlanner
{
    public static class AppPaths
    {
        public static string DataFolderPath => Path.Combine(GetBaseFolder(), "TherapiePlanner");

        /// <summary>Ordner der WinForms-Version und der Versionen bis 2.0.3.</summary>
        public static string LegacyDataFolderPath => Path.Combine(GetBaseFolder(), "TherapieTerminPlaner");

        private const string LegacyDatabaseFileName = "therapie-termin-planer.db";

        /// <summary>
        /// Übernimmt beim ersten Start nach der Umbenennung den alten Datenordner und die alte Datenbankdatei.
        /// Gibt einen Hinweis zurück, wenn etwas übernommen wurde, sonst null.
        /// </summary>
        public static string? MigrateLegacyData()
        {
            string? note = null;
            if (!Directory.Exists(DataFolderPath) && Directory.Exists(LegacyDataFolderPath))
            {
                try
                {
                    Directory.Move(LegacyDataFolderPath, DataFolderPath);
                }
                catch (IOException)
                {
                    // Ordner gesperrt oder auf einem anderen Laufwerk: kopieren, das Original bleibt erhalten.
                    CopyFolder(LegacyDataFolderPath, DataFolderPath);
                }
                catch (UnauthorizedAccessException)
                {
                    CopyFolder(LegacyDataFolderPath, DataFolderPath);
                }
                note = $"Daten aus {LegacyDataFolderPath} übernommen.";
            }

            string legacyDatabase = Path.Combine(DatabaseFolderPath, LegacyDatabaseFileName);
            if (File.Exists(legacyDatabase) && !File.Exists(DatabaseFilePath))
            {
                foreach (string suffix in new[] { "", "-wal", "-shm", "-journal" })
                {
                    if (File.Exists(legacyDatabase + suffix)) File.Move(legacyDatabase + suffix, DatabaseFilePath + suffix);
                }
                note ??= "Datenbank auf den neuen Dateinamen umgestellt.";
            }
            return note;
        }

        private static void CopyFolder(string source, string target)
        {
            Directory.CreateDirectory(target);
            foreach (string file in Directory.EnumerateFiles(source))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: false);
            }
            foreach (string folder in Directory.EnumerateDirectories(source))
            {
                CopyFolder(folder, Path.Combine(target, Path.GetFileName(folder)));
            }
        }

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

        public static string DatabaseFilePath => Path.Combine(DatabaseFolderPath, "therapie-planner.db");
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
