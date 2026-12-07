using System.Globalization;

namespace TherapieTerminPlaner
{
    /// <summary>
    /// Sichert eine nicht mehr lesbare Datendatei, bevor die App mit leeren Standardwerten weiterarbeitet.
    /// Ohne diese Kopie würde das nächste Speichern die beschädigte, aber oft noch rettbare Datei überschreiben.
    /// </summary>
    internal static class CorruptFileBackup
    {
        internal static string BackupFolderPath => Path.Combine(AppPaths.LogsFolderPath, "Beschaedigte Dateien");

        internal static void Preserve(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return;
                }

                string parentName = Path.GetFileName(Path.GetDirectoryName(filePath)) ?? "";
                string stamp = File.GetLastWriteTime(filePath).ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string backupName = $"{parentName}_{Path.GetFileNameWithoutExtension(filePath)}_{stamp}{Path.GetExtension(filePath)}";
                string backupPath = Path.Combine(BackupFolderPath, backupName);
                if (File.Exists(backupPath))
                {
                    return;
                }

                Directory.CreateDirectory(BackupFolderPath);
                File.Copy(filePath, backupPath);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Die Sicherung ist eine Vorsichtsmaßnahme und darf den Programmstart nicht verhindern.
            }
        }
    }
}
