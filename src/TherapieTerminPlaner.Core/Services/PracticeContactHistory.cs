using System.Globalization;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    internal sealed record PracticeContact(DateTime? Timestamp, string DateText, string Channel, string Title, string Details);

    internal static class PracticeContactHistory
    {
        private const string PhoneNotePrefix = "Telefonnotiz:";
        private const string PhoneConfirmation = "Termin telefonisch bestätigt.";
        private static readonly Regex NoteHeader = new(
            @"^(?<date>\d{2}\.\d{2}\.\d{4} \d{2}:\d{2}):[ \t]*", RegexOptions.Multiline);

        public static List<PracticeContact> Build(IEnumerable<MailHistoryEntry> mails, string? notes)
        {
            return mails.Where(mail => !mail.IsQueuedForSend && mail.Direction is not null &&
                        (mail.Direction.Equals("Eingehend", StringComparison.OrdinalIgnoreCase) ||
                         mail.Direction.Equals("Ausgehend", StringComparison.OrdinalIgnoreCase)))
                .Select(CreateMailContact)
                .Concat(ReadPhoneNotes(notes ?? ""))
                .OrderBy(contact => contact.Timestamp ?? DateTime.MinValue)
                .ToList();
        }

        private static PracticeContact CreateMailContact(MailHistoryEntry mail)
        {
            DateTime? date = DateTextFormatter.ParseSortTimestamp(mail.SortTimestamp);
            string dateText = date is { } time
                ? time.TimeOfDay == TimeSpan.Zero || time.TimeOfDay == TimeSpan.FromDays(1) - TimeSpan.FromTicks(1)
                    ? time.ToString("dd.MM.yyyy")
                    : time.ToString("dd.MM.yyyy HH:mm")
                : mail.SentOrReceivedAt;
            bool incoming = mail.Direction.Equals("Eingehend", StringComparison.OrdinalIgnoreCase);
            string title = string.IsNullOrWhiteSpace(mail.Subject) ? "(Ohne Betreff)" : mail.Subject;
            List<string> details = new() { title };
            if (!string.IsNullOrWhiteSpace(mail.From)) details.Add($"Von: {mail.From}");
            if (!string.IsNullOrWhiteSpace(mail.To)) details.Add($"An: {mail.To}");
            if (mail.AttachmentFileNames is { Count: > 0 }) details.Add($"Anhänge: {string.Join(", ", mail.AttachmentFileNames)}");
            details.Add("");
            details.Add(string.IsNullOrWhiteSpace(mail.BodyText) ? "Kein Mailtext gespeichert." : mail.BodyText);
            return new(date, dateText, incoming ? "Mail erhalten" : "Mail gesendet", title, string.Join("\r\n", details));
        }

        private static IEnumerable<PracticeContact> ReadPhoneNotes(string notes)
        {
            MatchCollection headers = NoteHeader.Matches(notes);
            HashSet<(DateTime, string)> seen = new();
            for (int i = 0; i < headers.Count; i++)
            {
                Match header = headers[i];
                int start = header.Index + header.Length;
                int end = i + 1 < headers.Count ? headers[i + 1].Index : notes.Length;
                string note = notes[start..end].Trim();
                bool confirmation = note.StartsWith(PhoneConfirmation, StringComparison.OrdinalIgnoreCase);
                if (!confirmation && !note.StartsWith(PhoneNotePrefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (!DateTime.TryParseExact(header.Groups["date"].Value, "dd.MM.yyyy HH:mm",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date)) continue;

                // Older confirmations could include a copy of the practice notes.
                int copyStart = note.IndexOf("\nGespeicherte Praxisnotizen:", StringComparison.OrdinalIgnoreCase);
                if (copyStart < 0) copyStart = note.IndexOf("\nAufgabennotizen:", StringComparison.OrdinalIgnoreCase);
                if (copyStart >= 0) note = note[..copyStart].TrimEnd();
                if (!confirmation) note = note[PhoneNotePrefix.Length..].Trim();
                if (!seen.Add((date, note))) continue;

                int firstLine = note.IndexOfAny(['\r', '\n']);
                string title = confirmation ? "Termin telefonisch bestätigt" :
                    note.Length == 0 ? "Gesprächsnotiz" : firstLine < 0 ? note : note[..firstLine];
                yield return new(date, header.Groups["date"].Value, "Telefon", title,
                    string.IsNullOrWhiteSpace(note) ? "Keine Gesprächsnotiz gespeichert." : note);
            }
        }
    }
}
