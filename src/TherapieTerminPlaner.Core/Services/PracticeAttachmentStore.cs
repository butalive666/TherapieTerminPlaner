using System.Security.Cryptography;
using System.Text;
using MimeKit;

namespace TherapieTerminPlaner
{
    internal sealed record SavedPracticeAttachment(string FileName, string Path);

    internal static class PracticeAttachmentStore
    {
        internal static List<SavedPracticeAttachment> Save(MimeMessage message, PracticeEntry practice, CancellationToken token)
        {
            var attachments = message.Attachments
                .Select(attachment => (Attachment: attachment, Name: SafeFileName(
                    attachment.ContentDisposition?.FileName ?? attachment.ContentType.Name)))
                .Where(item => AttachmentPolicy.IsAllowedAttachmentPath(item.Name))
                .ToArray();
            if (attachments.Length == 0) return [];

            string folder = AppPaths.GetPracticeDocumentsFolderPath(practice);
            string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(folder).ToUpperInvariant())));
            using Mutex folderLock = new(false, $"Local\\TherapieTerminPlaner-PracticeAttachments-{key}");
            while (true)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    if (folderLock.WaitOne(100)) break;
                }
                catch (AbandonedMutexException)
                {
                    break;
                }
            }

            try
            {
                Directory.CreateDirectory(folder);
                var existing = AttachmentPolicy.GetAllowedFilesFromFolder(folder).Select(path => new StoredFile(path)).ToList();
                List<SavedPracticeAttachment> saved = new();
                foreach (var (attachment, name) in attachments)
                {
                    token.ThrowIfCancellationRequested();
                    string temporaryPath = Path.Combine(folder, $".attachment-{Guid.NewGuid():N}.tmp");
                    try
                    {
                        using (FileStream stream = new(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            if (!WriteAttachment(attachment, stream, token)) continue;
                        }

                        StoredFile incoming = new(temporaryPath);
                        StoredFile? duplicate = existing.FirstOrDefault(file =>
                            file.Length == incoming.Length && file.Fingerprint == incoming.Fingerprint);
                        string path = duplicate?.Path ?? GetAvailableFilePath(folder, name);
                        if (duplicate == null)
                        {
                            File.Move(temporaryPath, path);
                            existing.Add(new StoredFile(path, incoming));
                        }
                        saved.Add(new SavedPracticeAttachment(name, path));
                    }
                    finally
                    {
                        File.Delete(temporaryPath);
                    }
                }
                return saved;
            }
            finally
            {
                folderLock.ReleaseMutex();
            }
        }

        internal static List<string> LoadUniquePaths(PracticeEntry practice)
        {
            List<string> paths = AttachmentPolicy.GetAllowedFilesFromFolder(AppPaths.GetPracticeDocumentsFolderPath(practice));
            return paths.Select(path => new StoredFile(path))
                .GroupBy(file => file.Length)
                .SelectMany(group => group.Count() == 1 ? group : group.DistinctBy(file => file.Fingerprint))
                .Select(file => file.Path)
                .OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private static bool WriteAttachment(MimeEntity attachment, Stream stream, CancellationToken token)
        {
            switch (attachment)
            {
                case MessagePart { Message: not null } messagePart:
                    messagePart.Message.WriteTo(stream, token);
                    return true;
                case MimePart { Content: not null } mimePart:
                    mimePart.Content.DecodeTo(stream, token);
                    return true;
                case MessagePart or MimePart:
                    return false;
                default:
                    attachment.WriteTo(stream, token);
                    return true;
            }
        }

        private static string SafeFileName(string? fileName)
        {
            string name = string.IsNullOrWhiteSpace(fileName) ? "anlage" : fileName.Trim();
            foreach (char invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
            string device = name.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (device is "CON" or "PRN" or "AUX" or "NUL" ||
                (device.Length == 4 && (device.StartsWith("COM", StringComparison.Ordinal) || device.StartsWith("LPT", StringComparison.Ordinal)) &&
                 "123456789¹²³".Contains(device[3])))
            {
                name = "_" + name;
            }
            return name.TrimEnd('.', ' ');
        }

        private static string GetAvailableFilePath(string folder, string fileName)
        {
            string stem = Path.GetFileNameWithoutExtension(fileName);
            string extension = Path.GetExtension(fileName);
            string path = Path.Combine(folder, fileName);
            for (int suffix = 1; File.Exists(path) || Directory.Exists(path); suffix++)
            {
                path = Path.Combine(folder, $"{stem}_{suffix}{extension}");
            }
            return path;
        }

        private sealed class StoredFile
        {
            private string? _fingerprint;
            internal string Path { get; }
            internal long Length { get; }

            internal StoredFile(string path)
            {
                Path = path;
                Length = new FileInfo(path).Length;
            }

            internal StoredFile(string path, StoredFile source)
            {
                Path = path;
                Length = source.Length;
                _fingerprint = source._fingerprint;
            }

            internal string Fingerprint
            {
                get
                {
                    if (_fingerprint != null) return _fingerprint;
                    using FileStream stream = File.OpenRead(Path);
                    return _fingerprint = Convert.ToHexString(SHA256.HashData(stream));
                }
            }
        }
    }
}
