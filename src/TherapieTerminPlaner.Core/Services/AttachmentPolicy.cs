using System.Diagnostics;

namespace TherapieTerminPlaner
{
    public static class AttachmentPolicy
    {
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf",
            ".doc",
            ".docx",
            ".odt",
            ".rtf",
            ".txt",
            ".csv",
            ".xls",
            ".xlsx",
            ".ods",
            ".ppt",
            ".pptx",
            ".jpg",
            ".jpeg",
            ".png",
            ".gif",
            ".bmp",
            ".tif",
            ".tiff"
        };

        public static bool IsAllowedAttachmentPath(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                return false;
            }

            return AllowedExtensions.Contains(Path.GetExtension(filePath));
        }

        public static List<string> GetAllowedFilesFromFolder(string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            {
                return new List<string>();
            }

            return Directory.GetFiles(folderPath)
                .Where(IsAllowedAttachmentPath)
                .OrderBy(Path.GetFileName)
                .ToList();
        }

        public static string BuildOpenFileDialogFilter()
        {
            return "Dokumente und Bilder|*.pdf;*.doc;*.docx;*.odt;*.rtf;*.txt;*.csv;*.xls;*.xlsx;*.ods;*.ppt;*.pptx;*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.tif;*.tiff";
        }

        public static void OpenAllowedFile(string filePath)
        {
            if (!File.Exists(filePath) || !IsAllowedAttachmentPath(filePath))
            {
                throw new InvalidOperationException("Diese Datei kann aus Sicherheitsgründen nicht geöffnet werden.");
            }

            OpenWithDefaultApplication(filePath);
        }

        internal static void OpenWithDefaultApplication(string filePath)
        {
            if (OperatingSystem.IsWindows())
            {
                using Process? process = Process.Start(new ProcessStartInfo
                {
                    FileName = filePath,
                    UseShellExecute = true
                });
                return;
            }

            // macOS: "open", Linux/BSD: "xdg-open" – jeweils mit dem Standardprogramm des Systems.
            ProcessStartInfo info = new(OperatingSystem.IsMacOS() ? "open" : "xdg-open") { UseShellExecute = false };
            info.ArgumentList.Add(filePath);
            using Process? started = Process.Start(info);
        }
    }
}
