namespace TherapieTerminPlaner
{
    public static class AppDataInitializer
    {
        public static void EnsureInitialized()
        {
            Directory.CreateDirectory(AppPaths.DataFolderPath);
            Directory.CreateDirectory(AppPaths.DatabaseFolderPath);
            Directory.CreateDirectory(AppPaths.RulesFolderPath);
            Directory.CreateDirectory(AppPaths.TemplateFolderPath);
            Directory.CreateDirectory(AppPaths.PracticeDataRootPath);
            Directory.CreateDirectory(AppPaths.LogsFolderPath);
            RestrictToCurrentUser(AppPaths.DataFolderPath);

            CopyIfMissing(AppPaths.SettingsFilePath, FindLegacyFile("settings.json"));
            CopyIfMissing(AppPaths.MailAnalysisRulesFilePath, FindLegacyFile(Path.Combine("Rules", "MailAnalysisRules.json")));
            CopyIfMissing(AppPaths.MailAnalysisRulesFilePath, FindLegacyFile("MailAnalysisRules.json"));
            CopyTemplateFilesIfMissing();
        }

        /// <summary>
        /// Unter macOS und Linux ist der Datenordner nur für den eigenen Benutzer lesbar (700).
        /// Er enthält Praxisdaten, Mailverläufe und Gesundheitsbezüge. Windows schützt %APPDATA% bereits pro Benutzer.
        /// </summary>
        private static void RestrictToCurrentUser(string folder)
        {
            if (OperatingSystem.IsWindows()) return;
            try
            {
                File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Rechte konnten nicht gesetzt werden (z. B. Netzlaufwerk); der Start wird nicht verhindert.
            }
        }

        private static void CopyIfMissing(string targetPath, string legacyPath)
        {
            if (File.Exists(targetPath) || string.IsNullOrWhiteSpace(legacyPath) || !File.Exists(legacyPath))
            {
                return;
            }

            string? folderPath = Path.GetDirectoryName(targetPath);

            if (!string.IsNullOrWhiteSpace(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            File.Copy(legacyPath, targetPath, overwrite: false);
        }

        private static string FindLegacyFile(string relativePath)
        {
            string baseDirectoryPath = AppContext.BaseDirectory;
            string currentDirectoryPath = Directory.GetCurrentDirectory();

            string[] candidates =
            {
                Path.Combine(currentDirectoryPath, relativePath),
                Path.Combine(baseDirectoryPath, relativePath),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath)
            };

            return candidates.FirstOrDefault(File.Exists) ?? "";
        }

        private static void CopyTemplateFilesIfMissing()
        {
            if (Directory.EnumerateFiles(AppPaths.TemplateFolderPath, "*.txt", SearchOption.TopDirectoryOnly).Any())
            {
                return;
            }

            string legacyTemplateFolderPath = FindLegacyFolder("Mails");

            if (string.IsNullOrWhiteSpace(legacyTemplateFolderPath))
            {
                return;
            }

            foreach (string sourcePath in Directory.EnumerateFiles(legacyTemplateFolderPath, "*.txt", SearchOption.TopDirectoryOnly))
            {
                string targetPath = Path.Combine(AppPaths.TemplateFolderPath, Path.GetFileName(sourcePath));

                if (!File.Exists(targetPath))
                {
                    File.Copy(sourcePath, targetPath);
                }
            }
        }

        private static string FindLegacyFolder(string relativePath)
        {
            string baseDirectoryPath = AppContext.BaseDirectory;
            string currentDirectoryPath = Directory.GetCurrentDirectory();

            string[] candidates =
            {
                Path.Combine(currentDirectoryPath, relativePath),
                Path.Combine(baseDirectoryPath, relativePath),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, relativePath)
            };

            return candidates.FirstOrDefault(Directory.Exists) ?? "";
        }
    }
}
