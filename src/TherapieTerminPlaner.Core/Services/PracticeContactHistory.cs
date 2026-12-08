using System.Globalization;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    internal sealed record PracticeContact(DateTime? Timestamp, string DateText, string Channel, string Title, string Details);

    internal static class PracticeContactHistory
    {
        internal const string PhoneNotePrefix = "Telefonnotiz:";
        internal const string PhoneAttemptPrefix = "Anrufversuch:";
        private const string PhoneConfirmation = "Termin telefonisch bestätigt.";
        private const string CallbackNote = "Telefonischer Rückruf.";
        private static readonly CultureInfo GermanCulture = CultureInfo.GetCultureInfo("de-DE");
        private static readonly Regex ReplyPrefixes = new(@"^(?:(?:Re|Aw|Fw|Fwd|Wg)\s*:\s*)+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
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

        internal static string CallbackReference(IEnumerable<MailHistoryEntry> mails, string? practiceNotes, string taskNotes)
        {
            PracticeContact? latest = Build(mails, practiceNotes).LastOrDefault(contact => contact.Channel != "Anrufversuch");
            string when = latest?.Timestamp is { } date ? $" vom {DateTextFormatter.FormatDate(date)}" : "";
            if (latest?.Channel == "Telefon")
            {
                return $"Ich melde mich zu unserem letzten Telefonat{when}.";
            }

            const string mailNotePrefix = "Mail:";
            string subject = latest?.Title ?? (taskNotes.StartsWith(mailNotePrefix, StringComparison.OrdinalIgnoreCase)
                ? taskNotes[mailNotePrefix.Length..].Split(['\r', '\n'], 2)[0] : "");
            subject = ReplyPrefixes.Replace(subject.Trim(), "").Trim();
            if (latest == null && subject.Length == 0) return "Ich rufe bei Ihnen zurück.";
            string whose = latest?.Channel == "Mail gesendet" ? "meiner" : "Ihrer";
            string topic = subject.Length == 0 || subject == "(Ohne Betreff)" ? "" : $" mit dem Betreff „{subject}“";
            return $"Ich rufe zu {whose} E-Mail{when}{topic} zurück.";
        }

        private static PracticeContact CreateMailContact(MailHistoryEntry mail)
        {
            DateTime? date = DateTextFormatter.ParseSortTimestamp(mail.SortTimestamp);
            if (date == null && DateTime.TryParse(mail.SentOrReceivedAt, GermanCulture, DateTimeStyles.None, out DateTime received))
                date = received;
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
                bool phoneNote = note.StartsWith(PhoneNotePrefix, StringComparison.OrdinalIgnoreCase);
                bool attemptNote = note.StartsWith(PhoneAttemptPrefix, StringComparison.OrdinalIgnoreCase);
                bool legacyCallback = note.StartsWith(CallbackNote, StringComparison.OrdinalIgnoreCase);
                if (!confirmation && !phoneNote && !attemptNote && !legacyCallback) continue;
                if (!DateTime.TryParseExact(header.Groups["date"].Value, "dd.MM.yyyy HH:mm",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date)) continue;

                // Older confirmations could include a copy of the practice notes.
                int copyStart = note.IndexOf("\nGespeicherte Praxisnotizen:", StringComparison.OrdinalIgnoreCase);
                if (copyStart < 0) copyStart = note.IndexOf("\nAufgabennotizen:", StringComparison.OrdinalIgnoreCase);
                if (copyStart >= 0) note = note[..copyStart].TrimEnd();
                if (phoneNote) note = note[PhoneNotePrefix.Length..].Trim();
                if (attemptNote) note = note[PhoneAttemptPrefix.Length..].Trim();
                if (!seen.Add((date, note))) continue;

                bool attempt = attemptNote || note.StartsWith(CallbackNote + " Erneut anrufen", StringComparison.OrdinalIgnoreCase) ||
                    note.StartsWith("Nicht erreicht", StringComparison.OrdinalIgnoreCase);
                int firstLine = note.IndexOfAny(['\r', '\n']);
                string title = confirmation ? "Termin telefonisch bestätigt" :
                    note.Length == 0 ? "Gesprächsnotiz" : firstLine < 0 ? note : note[..firstLine];
                yield return new(date, header.Groups["date"].Value, attempt ? "Anrufversuch" : "Telefon", title,
                    string.IsNullOrWhiteSpace(note) ? "Keine Gesprächsnotiz gespeichert." : note);
            }
        }
    }
}
