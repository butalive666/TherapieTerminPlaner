using System.Text.RegularExpressions;
using MimeKit;

namespace TherapieTerminPlaner
{
    internal sealed record AppointmentPhoneNumber(string Number, string Source);

    internal sealed record AppointmentPhoneContact(string Name, IReadOnlyList<AppointmentPhoneNumber> Numbers)
    {
        private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(200);
        private const string Person = @"(?:(?:Frau|Herrn?|Prof\.|Dr\.)[ \t]+)*(?:\p{Lu}[\p{L}'’-]+)(?:[ \t]+\p{Lu}[\p{L}'’-]+){0,3}";
        private static readonly Regex ExplicitContact = new(
            @"(?i:\b(?:Ansprechperson|Ansprechpartner(?:in)?|Kontaktperson)\s*(?:[:–-]|\bist\b)\s*|\bbei\s+(?=Frau\b|Herrn?\b))(?<name>" + Person + ")",
            RegexOptions.None, MatchTimeout);
        private static readonly Regex Honourific = new(@"\b(?<name>(?:Frau|Herrn?)\s+" + Person + ")", RegexOptions.None, MatchTimeout);
        private static readonly Regex NameLine = new(@"^(?:(?i:i\.\s*a\.|i\.\s*v\.)\s*)?(?<name>" + Person + ")$", RegexOptions.None, MatchTimeout);
        private static readonly Regex GenericName = new(
            @"\b(?:Praxis\w*|Psychotherapie\w*|Team|Anmeldung|Empfang|Sekretariat|Info|Kontakt|Service|Terminvergabe|Zentrale|Zentrum|Gemeinschaftspraxis)\b",
            RegexOptions.IgnoreCase, MatchTimeout);
        private static readonly Regex Phone = new(
            @"(?<![\w+])(?:\+\d{1,3}|\(0\d{2,5}\)|0\d{1,5})[ \t\d()/\.\-–]{4,}\d(?!\w)", RegexOptions.None, MatchTimeout);
        private static readonly Regex Extension = new(@"\bDurchwahl\s*[:–-]?\s*(?<number>\d{1,5})\b(?![ \t/.\-–]*\d)",
            RegexOptions.IgnoreCase, MatchTimeout);
        private static readonly Regex Date = new(@"^\d{1,2}\.\d{1,2}\.\d{2,4}$", RegexOptions.None, MatchTimeout);
        private static readonly Regex DirectHint = new(@"\b(?:Durchwahl|direkt|persönlich|Mobil|Handy)\b", RegexOptions.IgnoreCase, MatchTimeout);
        private static readonly Regex PhoneHint = new(@"\b(?:Tel\.?|Telefon\w*|rufen|erreichen|Rückruf|unter)\b", RegexOptions.IgnoreCase, MatchTimeout);
        private static readonly Regex OtherLine = new(@"(?:\b(?:Fax(?:nummer|[- ]?Nr\.?)?|Telefax|IBAN|BIC)\s*[:.]?\s*)$",
            RegexOptions.IgnoreCase, MatchTimeout);
        private static readonly Regex Greeting = new(@"^\s*(?:sehr geehrt|guten tag|hallo|liebe[rs]?\s)", RegexOptions.IgnoreCase, MatchTimeout);
        private static readonly Regex Signature = new(@"^(?:mit freundlichen grüßen|freundliche grüße|viele grüße|beste grüße)[,!. ]*$",
            RegexOptions.IgnoreCase, MatchTimeout);

        internal static AppointmentPhoneContact Find(MailHistoryEntry? source, IReadOnlyList<MailHistoryEntry> history, string? practicePhone)
        {
            IEnumerable<MailHistoryEntry> related = history.Where(mail => mail.Id != source?.Id);
            if (source != null) related = related.Prepend(source);
            List<AppointmentPhoneNumber> numbers = new();
            HashSet<string> seen = new(StringComparer.Ordinal);
            string contact = "";
            var candidates = new List<(string Number, string Key, int Priority)>();

            foreach (MailHistoryEntry mail in related.Take(5))
            {
                string[] lines = MailActionRecognition.GetUnquotedLines(mail.BodyText).Take(350).ToArray();
                string name = FindName(lines, mail.From);
                if (contact.Length == 0) contact = name;

                foreach (string line in lines)
                {
                    foreach (Match match in Phone.Matches(line))
                    {
                        string number = match.Value.Trim();
                        string key = PhoneKey(number);
                        string preceding = line[..match.Index];
                        if (key.Length is < 7 or > 16 || Date.IsMatch(number) || OtherLine.IsMatch(preceding)) continue;

                        int priority = DirectHint.IsMatch(line) ? 5 : PhoneHint.IsMatch(line) ? 2 : 1;
                        if (Honourific.IsMatch(line) || Regex.IsMatch(number, @"[-–][ \t]*\d{1,5}$", RegexOptions.None, MatchTimeout)) priority += 2;
                        candidates.Add((number, key, priority));
                    }
                    foreach (Match extension in Extension.Matches(line))
                    {
                        string value = extension.Groups["number"].Value;
                        candidates.Add(($"Durchwahl {value}", "extension-" + value, 5));
                    }
                }

            }

            foreach (var candidate in candidates.OrderByDescending(item => item.Priority))
            {
                if (seen.Add(candidate.Key)) numbers.Add(new AppointmentPhoneNumber(candidate.Number, "Aus Praxismail"));
            }

            if (!string.IsNullOrWhiteSpace(practicePhone))
            {
                foreach (string number in practicePhone.Split(new[] { '\r', '\n', ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (seen.Add(PhoneKey(number))) numbers.Add(new AppointmentPhoneNumber(number, "Praxisdaten"));
                }
            }

            return new AppointmentPhoneContact(contact, numbers);
        }

        private static string FindName(string[] lines, string from)
        {
            foreach (Regex pattern in new[] { ExplicitContact, Honourific })
            {
                foreach (string line in lines)
                {
                    if (Greeting.IsMatch(line)) continue;
                    string name = pattern.Match(line).Groups["name"].Value;
                    if (IsPerson(name)) return name.StartsWith("Herrn ", StringComparison.Ordinal) ? "Herr " + name[6..] : name;
                }
            }

            int signature = Array.FindIndex(lines, line => Signature.IsMatch(line.Trim()));
            if (signature >= 0)
            {
                foreach (string line in lines.Skip(signature + 1).Where(line => !string.IsNullOrWhiteSpace(line)).Take(3))
                {
                    string name = NameLine.Match(line.Trim()).Groups["name"].Value;
                    if (IsPerson(name)) return name;
                }
            }

            string senderName = MailboxAddress.TryParse(from, out MailboxAddress? sender) ? sender.Name ?? "" : "";
            return IsPerson(senderName) ? senderName : "";
        }

        private static bool IsPerson(string? name) => !string.IsNullOrWhiteSpace(name) &&
            name.Contains(' ') && NameLine.IsMatch(name) && !GenericName.IsMatch(name);

        private static string PhoneKey(string number)
        {
            string digits = string.Concat(number.Where(char.IsDigit));
            if (number.StartsWith("+49", StringComparison.Ordinal)) return "0" + digits[2..].TrimStart('0');
            if (number.StartsWith("0049", StringComparison.Ordinal)) return "0" + digits[4..].TrimStart('0');
            return digits;
        }
    }
}
