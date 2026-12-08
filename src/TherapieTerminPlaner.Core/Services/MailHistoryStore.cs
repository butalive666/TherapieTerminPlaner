using System.Globalization;
using System.Text;
using System.Text.Json;
using MimeKit;

namespace TherapieTerminPlaner
{
    public class MailHistoryStore
    {
        private readonly string _legacyFilePath;

        public MailHistoryStore()
            : this(AppPaths.MailHistoryFilePath)
        {
        }

        public MailHistoryStore(string legacyFilePath)
        {
            _legacyFilePath = legacyFilePath;
        }

        public List<MailHistoryEntry> Load()
        {
            List<MailHistoryEntry> entries = new();

            entries.AddRange(LoadFromFile(_legacyFilePath));

            if (!Directory.Exists(AppPaths.PracticeDataRootPath))
            {
                return entries;
            }

            foreach (string historyFilePath in Directory.GetFiles(
                         AppPaths.PracticeDataRootPath,
                         "mailhistory.json",
                         SearchOption.AllDirectories))
            {
                if (string.Equals(historyFilePath, _legacyFilePath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                entries.AddRange(LoadFromFile(historyFilePath));
            }

            return entries;
        }

        internal MailHistoryEntry? FindIncomingForTask(PracticeTask task, PracticeEntry practice)
        {
            IEnumerable<MailHistoryEntry> incoming = LoadForPractice(practice, includeLegacy: true)
                .Where(entry => entry.Direction.Equals("Eingehend", StringComparison.OrdinalIgnoreCase));
            string suffix = "-" + task.Type;
            if (task.Id.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                string id = task.Id[..^suffix.Length];
                MailHistoryEntry? source = incoming.FirstOrDefault(entry => string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase));
                if (source != null) return source;
            }

            const string subjectPrefix = "Mail: ";
            if (!task.Notes.StartsWith(subjectPrefix, StringComparison.OrdinalIgnoreCase)) return null;
            string subject = task.Notes[subjectPrefix.Length..].Split(['\r', '\n'], 2)[0].Trim();
            return subject.Length == 0 ? null : incoming.FirstOrDefault(entry =>
                string.Equals(entry.Subject, subject, StringComparison.OrdinalIgnoreCase));
        }

        public List<MailHistoryEntry> LoadForPractice(PracticeEntry practice, bool includeLegacy = false)
        {
            EnsurePracticeId(practice);

            List<MailHistoryEntry> entries = LoadFromFile(AppPaths.GetPracticeMailHistoryFilePath(practice));
            if (includeLegacy)
            {
                string legacyKey = CreateLegacyPracticeKey(practice);
                HashSet<string> ids = new(entries.Select(entry => entry.Id).Where(id => !string.IsNullOrWhiteSpace(id)),
                    StringComparer.OrdinalIgnoreCase);
                entries.AddRange(LoadFromFile(_legacyFilePath).Where(entry =>
                    string.Equals(entry.PracticeKey, practice.Id, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(entry.PracticeKey, legacyKey, StringComparison.OrdinalIgnoreCase) ||
                    (string.IsNullOrWhiteSpace(entry.PracticeKey) &&
                     !string.IsNullOrWhiteSpace(practice.Email) &&
                     PracticeMatchesMail(entry, practice)))
                    .Where(entry => string.IsNullOrWhiteSpace(entry.Id) || ids.Add(entry.Id)));
            }

            return entries
                .OrderByDescending(entry => GetHistorySortDate(entry) ?? DateTime.MinValue)
                .ToList();
        }

        private static bool PracticeMatchesMail(MailHistoryEntry entry, PracticeEntry practice)
        {
            string address = practice.Email.Trim();
            return (string.IsNullOrWhiteSpace(entry.PracticeName) ||
                    string.Equals(entry.PracticeName, practice.Name, StringComparison.OrdinalIgnoreCase)) &&
                   (string.Equals(entry.PracticeEmail, address, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(string.Equals(entry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase)
                        ? entry.From : entry.To, address, StringComparison.OrdinalIgnoreCase));
        }

        public void SaveForPractice(PracticeEntry practice, IEnumerable<MailHistoryEntry> entries)
        {
            EnsurePracticeId(practice);
            SaveToFile(AppPaths.GetPracticeMailHistoryFilePath(practice), entries);
        }

        public void Save(IEnumerable<MailHistoryEntry> entries)
        {
            SaveToFile(_legacyFilePath, entries);
        }

        public void Append(MailHistoryEntry entry)
        {
            string filePath = GetFilePathForEntry(entry);
            List<MailHistoryEntry> entries = LoadFromFile(filePath);
            entries.Add(entry);
            SaveToFile(filePath, entries);
            if (entry.IsQueuedForSend)
            {
                MailDiagnostics.Write(MailDebugArea.Versand,
                    $"Im Postausgang vorgemerkt – {entry.MailType}, {entry.To} – {MailDiagnostics.OneLine(entry.Subject, 200)}.");
            }
        }

        public void RecordSentMail(
            PracticeEntry? practice, MimeMessage message, string mailType, DateTime sentAt,
            string? recordId = null, MailHistoryEntry? queuedEntry = null,
            IEnumerable<string>? attachmentPaths = null)
        {
            MailHistoryEntry entry = queuedEntry ?? new();
            entry.Id = recordId ?? entry.Id;
            if (practice != null)
            {
                entry.PracticeKey = CreatePracticeKey(practice);
                entry.PracticeName = practice.Name;
                entry.PracticeEmail = practice.Email;
            }
            entry.Direction = "Ausgehend";
            entry.IsQueuedForSend = false;
            entry.RequiresManualRetry = false;
            entry.OutboxStatus = "";
            entry.MailType = mailType;
            entry.From = string.Join(", ", message.From.Mailboxes.Select(mailbox => mailbox.Address));
            entry.To = string.Join(", ", message.To.Mailboxes.Select(mailbox => mailbox.Address));
            entry.Subject = message.Subject ?? "";
            entry.BodyText = message.TextBody ?? "";
            entry.SourceMessageId = message.MessageId ?? "";
            entry.SentOrReceivedAt = DateTextFormatter.FormatDate(sentAt);
            entry.SortTimestamp = DateTextFormatter.FormatSortTimestamp(sentAt);
            entry.AttachmentFileNames = message.Attachments.OfType<MimePart>()
                .Select(part => part.FileName)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!)
                .ToList();
            entry.AttachmentPaths = attachmentPaths?.ToList() ?? entry.AttachmentPaths;
            Update(entry);
        }

        public void Update(MailHistoryEntry updatedEntry)
        {
            string filePath = GetFilePathForEntry(updatedEntry);
            List<MailHistoryEntry> entries = LoadFromFile(filePath);
            int index = entries.FindIndex(entry => entry.Id == updatedEntry.Id);
            if (index < 0 && !string.Equals(filePath, _legacyFilePath, StringComparison.OrdinalIgnoreCase))
            {
                List<MailHistoryEntry> legacy = LoadFromFile(_legacyFilePath);
                int legacyIndex = legacy.FindIndex(entry => entry.Id == updatedEntry.Id);
                if (legacyIndex >= 0)
                {
                    filePath = _legacyFilePath;
                    entries = legacy;
                    index = legacyIndex;
                }
            }


            if (index >= 0)
            {
                entries[index] = updatedEntry;
            }
            else
            {
                entries.Add(updatedEntry);
            }

            SaveToFile(filePath, entries);
        }

        public void DeletePracticeData(PracticeEntry practice)
        {
            EnsurePracticeId(practice);

            string practiceFolderPath = AppPaths.GetPracticeFolderPath(practice);

            if (Directory.Exists(practiceFolderPath))
            {
                Directory.Delete(practiceFolderPath, recursive: true);
            }

            PurgeLegacyEntriesForPractice(practice);
        }

        public bool ContainsIncomingMail(string messageId, string imapUid, string sourceFingerprint)
        {
            return Load().Any(entry =>
                string.Equals(entry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase) &&
                ((!string.IsNullOrWhiteSpace(messageId) &&
                  string.Equals(entry.SourceMessageId, messageId, StringComparison.OrdinalIgnoreCase)) ||
                 (!string.IsNullOrWhiteSpace(imapUid) &&
                  string.Equals(entry.SourceImapUid, imapUid, StringComparison.OrdinalIgnoreCase)) ||
                 (!string.IsNullOrWhiteSpace(sourceFingerprint) &&
                  string.Equals(entry.SourceFingerprint, sourceFingerprint, StringComparison.OrdinalIgnoreCase))));
        }

        public List<MailHistoryEntry> LoadQueuedOutgoingReplies()
        {
            return Load()
                .Where(entry => entry.IsQueuedForSend)
                .OrderBy(entry => GetHistorySortDate(entry) ?? DateTime.MinValue)
                .ToList();
        }

        internal List<MailHistoryEntry> LoadSentMails() => Load()
            .Where(entry => !entry.IsQueuedForSend && entry.Direction == "Ausgehend")
            .OrderByDescending(entry => GetHistorySortDate(entry) ?? DateTime.MinValue)
            .ToList();

        public static string CreatePracticeKey(PracticeEntry practice)
        {
            EnsurePracticeId(practice);
            return practice.Id;
        }

        public static string CreateLegacyPracticeKey(PracticeEntry practice)
        {
            return $"{practice.Name}|{practice.Email}|{practice.PLZ}|{practice.Ort}".Trim().ToLowerInvariant();
        }

        private string GetFilePathForEntry(MailHistoryEntry entry)
        {
            if (!string.IsNullOrWhiteSpace(entry.PracticeKey))
            {
                return Path.Combine(
                    AppPaths.PracticeDataRootPath,
                    SanitizePathSegment(entry.PracticeKey),
                    "mailhistory.json"
                );
            }

            return _legacyFilePath;
        }

        private void PurgeLegacyEntriesForPractice(PracticeEntry practice)
        {
            List<MailHistoryEntry> legacyEntries = LoadFromFile(_legacyFilePath);

            if (legacyEntries.Count == 0)
            {
                return;
            }

            string practiceKey = CreatePracticeKey(practice);
            string legacyPracticeKey = CreateLegacyPracticeKey(practice);
            string email = practice.Email.Trim();

            List<MailHistoryEntry> remainingEntries = legacyEntries
                .Where(entry =>
                    !string.Equals(entry.PracticeKey, practiceKey, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(entry.PracticeKey, legacyPracticeKey, StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrWhiteSpace(email) ||
                     (!string.Equals(entry.PracticeEmail, email, StringComparison.OrdinalIgnoreCase) &&
                      !string.Equals(entry.To, email, StringComparison.OrdinalIgnoreCase))))
                .ToList();

            SaveToFile(_legacyFilePath, remainingEntries);
        }

        private List<MailHistoryEntry> LoadFromFile(string filePath)
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return new List<MailHistoryEntry>();
                }

                string json = File.ReadAllText(filePath, Encoding.UTF8);
                List<MailHistoryEntry>? entries = JsonSerializer.Deserialize<List<MailHistoryEntry>>(json);

                List<MailHistoryEntry> loadedEntries = entries ?? new List<MailHistoryEntry>();

                foreach (MailHistoryEntry entry in loadedEntries)
                {
                    string originalDateText = entry.SentOrReceivedAt;
                    entry.SentOrReceivedAt = DateTextFormatter.NormalizeDateText(entry.SentOrReceivedAt);

                    if (string.IsNullOrWhiteSpace(entry.SortTimestamp))
                    {
                        entry.SortTimestamp = CreateFallbackSortTimestamp(entry, originalDateText);
                    }
                }

                return loadedEntries;
            }
            catch (JsonException)
            {
                CorruptFileBackup.Preserve(filePath);
                return new List<MailHistoryEntry>();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return new List<MailHistoryEntry>();
            }
        }

        private void SaveToFile(string filePath, IEnumerable<MailHistoryEntry> entries)
        {
            string? folderPath = Path.GetDirectoryName(filePath);

            if (!string.IsNullOrWhiteSpace(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            JsonSerializerOptions options = new()
            {
                WriteIndented = true
            };

            string json = JsonSerializer.Serialize(entries.ToList(), options);
            string temporaryPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temporaryPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                File.Move(temporaryPath, filePath, overwrite: true);
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }

        private static void EnsurePracticeId(PracticeEntry practice)
        {
            if (string.IsNullOrWhiteSpace(practice.Id))
            {
                practice.Id = Guid.NewGuid().ToString("N");
            }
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

        private string CreateFallbackSortTimestamp(MailHistoryEntry entry, string originalDateText)
        {
            DateTime? parsedDate = TryParseHistoryDate(originalDateText) ??
                                   TryParseHistoryDate(entry.SentOrReceivedAt);

            if (!parsedDate.HasValue)
            {
                return "";
            }

            DateTime fallbackDate = parsedDate.Value;

            if (!LooksLikeDateTimeText(originalDateText))
            {
                fallbackDate = fallbackDate.Date;

                if (string.Equals(entry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase))
                {
                    fallbackDate = fallbackDate.AddDays(1).AddTicks(-1);
                }
            }

            return DateTextFormatter.FormatSortTimestamp(fallbackDate);
        }

        private static bool LooksLikeDateTimeText(string dateText)
        {
            return !string.IsNullOrWhiteSpace(dateText) &&
                   (dateText.Contains(':') || dateText.Contains('T'));
        }

        private DateTime? TryParseHistoryDate(string dateText)
        {
            if (DateTime.TryParse(
                    dateText,
                    CultureInfo.GetCultureInfo("de-DE"),
                    DateTimeStyles.None,
                    out DateTime parsedDate) ||
                DateTime.TryParse(
                    dateText,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out parsedDate))
            {
                return parsedDate;
            }

            return null;
        }

        private DateTime? GetHistorySortDate(MailHistoryEntry entry)
        {
            return DateTextFormatter.ParseSortTimestamp(entry.SortTimestamp) ??
                   TryParseHistoryDate(entry.SentOrReceivedAt);
        }
    }
}
