using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    public enum MailActionKind
    {
        Review, Decline, Ineligible, WaitingList, Recontact, Appointment, AppointmentDeadline,
        Call, SendDocuments, OptionalDocuments, DocumentReceipt, Question, Acknowledgement, DeliveryFailure,
        AppointmentPhoneConfirmation
    }

    public sealed record MailActionFinding(
        MailActionKind Kind, int Weight, string Evidence, DateTime? Date, bool WaitForDocuments);

    public sealed class MailActionRule
    {
        public MailActionKind Kind { get; set; }
        public string Pattern { get; set; } = "";
        public int Weight { get; set; } = 8;
    }

    internal static class MailActionRecognition
    {
        private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(200);
        private static readonly Regex QuotedSection = new(
            @"^(?:\s*[-_ ]*(?:urspr[üu]ngliche nachricht|original message|weitergeleitete nachricht)[-_ ]*|\s*am .{0,180} schrieb.{0,100}:|\s*on .{0,180} wrote:)\s*$",
            RegexOptions.IgnoreCase, RegexTimeout);
        private static readonly Regex Signature = new(
            @"^\s*(?:mit freundlichen gr[üu][ßs]en|freundliche gr[üu][ßs]e|viele gr[üu][ßs]e|mit freundlichem gru[ßs]|--\s*$)",
            RegexOptions.IgnoreCase, RegexTimeout);
        private static readonly Regex ClauseBreak = new(@"(?<=[!?;])\s+|(?<=[.])(?<!\d[.])\s+|\n+", RegexOptions.None, RegexTimeout);
        private static readonly Regex Deadline = new(@"\bbis\s+(?:zum\s+)?(?<date>\d{1,2}\.\d{1,2}\.(?:\d{4})?)(?!\d)", RegexOptions.None, RegexTimeout);
        private static readonly Regex DocumentConfirmation = new(
            @"(?:eingang.{0,60}(?:befund|unterlagen|fragebogen).{0,60}bestaetig|eingangsbestaetigung.{0,60}(?:befund|unterlagen|fragebogen)|(?:befund|unterlagen|fragebogen).{0,35}(?:vorliegt|vorliegen)|dokument.{0,40}eingegangen)",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex NoWaitingList = new(
            @"\b(?:keine .{0,18}(?:warte|vormerk)liste|(?:warte|vormerk)liste.{0,35}nicht|nicht.{0,20}auf.{0,15}(?:warte|vormerk)liste)\b",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex NoAppointment = new(
            @"\b(?:kein(?:en)?|nicht).{0,20}(?:termin|erstgespraech|gespraech)\b",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex NoDocumentRequest = new(
            @"\b(?:(?:benoetigen|brauchen|senden|schicken).{0,24}keine.{0,15}(?:unterlagen|befunde?|fragebogen)|(?:unterlagen|befunde?|fragebogen).{0,25}nicht (?:erforderlich|noetig|notwendig))\b",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex NoCallRequest = new(
            @"\b(?:rufen sie uns nicht an|(?:bitte )?nicht anrufen|melden sie sich nicht telefonisch)\b",
            RegexOptions.None, RegexTimeout);
        private const string PhoneMethod = @"telefonisch\w*|per telefon|anruf\w*|rufen sie";
        private const string MailMethod = @"per (?:email|mail)|schriftlich";
        private static readonly Regex PhoneInstruction = new($@"\b(?:{PhoneMethod})\b", RegexOptions.None, RegexTimeout);
        private static readonly Regex AppointmentConfirmation = new(
            @"\b(?:terminbestaetig\w*|verbindliche zusage|zur bestaetigung|(?:bestaetig\w*|bescheid|zusage).{0,60}?(?:termin|erstgespraech)|(?:termin|erstgespraech).{0,60}?(?:bestaetig\w*|zusage|verbindlich eintragen))\b",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex ReferencesConfirmation = new(@"\b(?:dafuer|dazu|hierfuer|zu diesem zweck)\b", RegexOptions.None, RegexTimeout);
        private static readonly Regex OffersAReply = new(
            @"\b(?:bescheid|rueckmeldung|zusage|bestaetigen sie (?:ihn|diesen|das|den vorschlag))\b",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex ConfirmationRequest = new(
            @"\b(?:bitte|bitten|erwarten|bestaetigen sie|rufen sie|melden sie sich|geben sie|teilen sie|muss|muessen|soll(?:en|te[n]?)?|noetig|erforderlich|notwendig|zu bestaetigen|nur telefonisch)\b",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex AlternativeConfirmationChannel = new(
            $@"\b(?:(?:{PhoneMethod}).{{0,45}}?(?:oder|wahlweise|alternativ|als auch)\s+(?:auch\s+)?(?:{MailMethod})|(?:{MailMethod}).{{0,45}}?(?:oder|wahlweise|alternativ|als auch)\s+(?:auch\s+)?(?:{PhoneMethod}))\b",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex NoPhoneConfirmation = new(
            @"\b(?:nicht (?:telefonisch|per telefon)|keine telefonische (?:termin)?bestaetigung|(?:telefonisch\w* (?:termin)?bestaetigung|anruf).{0,22}?nicht (?:noetig|erforderlich|notwendig))\b",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex IndependentCall = new(
            @"\b(?:wegen|bezueglich|betreffend|zur klaerung|zur bestaetigung|rueckmeldung zu)\s+(?:der |des |ihrer |ihres |den |die )?(?:unterlagen|befund\w*|fragebogen|kosten|versicherung|rueckfragen)|\b(?:unterlagen|befund\w*|versicherung|kosten).{0,30}?(?:besprechen|klaeren)\b",
            RegexOptions.None, RegexTimeout);
        private static readonly Regex SeparateInstructions = new(
            @"(?:\s*,\s*|\s+(?:und|sowie)\s+)(?=(?:ausserdem |zusaetzlich |unabhaengig davon |bitte )*(?:rufen sie|melden sie sich|bestaetigen sie|senden sie|schicken sie)\b)",
            RegexOptions.None, RegexTimeout);

        public static string GetCurrentMessage(MailInboxMessage mail)
        {
            List<string> body = new();
            foreach (string line in GetUnquotedLines(mail.BodyText))
            {
                if (Signature.IsMatch(line))
                {
                    break;
                }

                body.Add(line);
            }

            string subject = (mail.Subject ?? "").Trim();
            if (Regex.IsMatch(subject, @"^(?:re|aw|wg|fw|fwd)\s*:", RegexOptions.IgnoreCase, RegexTimeout))
            {
                subject = "";
            }
            return string.Join("\n", body.Prepend(subject)).Trim();
        }

        internal static IEnumerable<string> GetUnquotedLines(string? body)
        {
            foreach (string line in (body ?? "").ReplaceLineEndings("\n").Split('\n'))
            {
                if (QuotedSection.IsMatch(line))
                {
                    yield break;
                }

                if (!line.TrimStart().StartsWith('>'))
                {
                    yield return line;
                }
            }
        }

        public static List<MailActionFinding> FindActions(string text, MailInboxMessage mail, MailAnalysisRuleSet rules)
        {
            List<MailActionFinding> findings = new();
            List<MailActionFinding> confirmationCalls = new();
            DateTime reference = GetMailDate(mail);
            string previous = "";
            bool previousWasOffer = false;
            foreach (string original in ClauseBreak.Split(text).Where(part => !string.IsNullOrWhiteSpace(part)))
            {
                string clause = Regex.Replace(original.Trim().ToLowerInvariant()
                    .Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss")
                    .Replace("e-mail", "email"), @"\s+", " ", RegexOptions.None, RegexTimeout);

                List<string> confirmationInstructions = new();
                int phoneInstructions = 0;
                string context = previous;
                foreach (string instruction in SeparateInstructions.Split(clause))
                {
                    if (PhoneInstruction.IsMatch(instruction))
                    {
                        phoneInstructions++;
                        if (!IndependentCall.IsMatch(instruction) && (AppointmentConfirmation.IsMatch(instruction) ||
                            (ReferencesConfirmation.IsMatch(instruction) && (AppointmentConfirmation.IsMatch(context) || previousWasOffer)) ||
                            (previousWasOffer && OffersAReply.IsMatch(instruction))))
                        {
                            confirmationInstructions.Add(instruction);
                        }
                    }
                    context = instruction;
                }
                var requiredPhone = confirmationInstructions.Where(instruction =>
                    (ConfirmationRequest.IsMatch(instruction) || Deadline.IsMatch(instruction)) &&
                    !NoPhoneConfirmation.IsMatch(instruction) && !NoCallRequest.IsMatch(instruction) &&
                    !AlternativeConfirmationChannel.IsMatch(instruction)).ToList();
                if (requiredPhone.Count > 0 && rules.MinimumScoreForAction <= 11)
                {
                    DateTime? confirmationDeadline = requiredPhone.Select(instruction =>
                        ExtractDate(Deadline.Match(instruction), reference)).FirstOrDefault(date => date.HasValue);
                    findings.Add(new MailActionFinding(MailActionKind.AppointmentPhoneConfirmation, 11,
                        original.Trim(), confirmationDeadline, false));
                }

                bool currentIsOffer = false;
                foreach (MailActionRule rule in rules.ActionRules ?? Enumerable.Empty<MailActionRule>())
                {
                    if (rule.Weight < rules.MinimumScoreForAction || string.IsNullOrWhiteSpace(rule.Pattern))
                    {
                        continue;
                    }
                    try
                    {
                        if ((rule.Kind == MailActionKind.WaitingList && NoWaitingList.IsMatch(clause)) ||
                            (rule.Kind == MailActionKind.Appointment && NoAppointment.IsMatch(clause)) ||
                            (rule.Kind == MailActionKind.SendDocuments && NoDocumentRequest.IsMatch(clause)) ||
                            (rule.Kind == MailActionKind.Call && NoCallRequest.IsMatch(clause)) ||
                            (rule.Kind == MailActionKind.DocumentReceipt &&
                             Regex.IsMatch(clause, @"\b(?:wenn|falls|sobald|bestaetigung.{0,30}abwarten)\b", RegexOptions.None, RegexTimeout)))
                        {
                            continue;
                        }

                        foreach (Match match in Regex.Matches(clause, rule.Pattern, RegexOptions.CultureInvariant, RegexTimeout))
                        {
                            bool wait = rule.Kind == MailActionKind.Call &&
                                (DocumentConfirmation.IsMatch(clause) ||
                                 (clause.Contains("danach", StringComparison.Ordinal) && DocumentConfirmation.IsMatch(previous)));
                            DateTime? date = ExtractDate(match, reference);
                            if (rule.Kind is MailActionKind.SendDocuments or MailActionKind.Question)
                            {
                                date ??= ExtractDate(Deadline.Match(clause), reference);
                            }
                            var finding = new MailActionFinding(rule.Kind, rule.Weight, original.Trim(), date, wait);
                            currentIsOffer |= rule.Kind == MailActionKind.Appointment;
                            if (rule.Kind == MailActionKind.Call && confirmationInstructions.Count > 0 &&
                                phoneInstructions == confirmationInstructions.Count)
                            {
                                confirmationCalls.Add(finding);
                            }
                            else
                            {
                                findings.Add(finding);
                            }
                        }
                    }
                    catch (ArgumentException)
                    {
                        // Eine fehlerhafte eigene Regel darf andere Regeln nicht am Auswerten hindern.
                    }
                    catch (RegexMatchTimeoutException)
                    {
                        // Weitere Regeln können auch bei einer aufwendigen Eingabe ausgewertet werden.
                    }
                }
                previous = clause;
                previousWasOffer = currentIsOffer;
            }

            if (!findings.Any(item => item.Kind == MailActionKind.Appointment))
            {
                findings.RemoveAll(item => item.Kind == MailActionKind.AppointmentPhoneConfirmation);
                findings.AddRange(confirmationCalls);
            }

            return findings.GroupBy(item => (item.Kind, Date: item.Kind == MailActionKind.Appointment ? item.Date : null))
                .Select(group => group.OrderByDescending(item => item.WaitForDocuments)
                    .ThenByDescending(item => item.Date.HasValue).ThenByDescending(item => item.Weight).First())
                .OrderByDescending(item => item.Weight).ToList();
        }

        public static DateTime GetMailDate(MailInboxMessage mail) =>
            (DateTextFormatter.ParseSortTimestamp(mail.SortTimestamp) ??
             (DateTime.TryParse(mail.DateText, CultureInfo.GetCultureInfo("de-DE"), out DateTime parsed) ? parsed : DateTime.Today)).Date;

        private static DateTime? ExtractDate(Match match, DateTime reference)
        {
            if (!match.Success) return null;

            string duration = match.Groups["amount"].Value;
            if (duration.Length > 0)
            {
                int amount = int.TryParse(duration, out int numeric) ? numeric : duration switch
                {
                    "ein" or "eine" or "einer" or "einem" => 1, "zwei" => 2, "drei" => 3,
                    "vier" => 4, "fuenf" => 5, "sechs" => 6, "sieben" => 7, "acht" => 8,
                    "neun" => 9, "zehn" => 10, "elf" => 11, "zwoelf" => 12, _ => 0
                };
                if (amount is < 1 or > 365) return null;
                string unit = match.Groups["unit"].Value;
                if (unit.StartsWith("monat", StringComparison.Ordinal) && amount <= 24) return reference.AddMonths(amount);
                if (unit.StartsWith("woch", StringComparison.Ordinal) && amount <= 104) return reference.AddDays(7 * amount);
                return unit.StartsWith("tag", StringComparison.Ordinal) ? reference.AddDays(amount) : null;
            }

            string dateText = match.Groups["date"].Value;
            string[] parts = dateText.TrimEnd('.').Split('.');
            if (parts.Length is < 2 or > 3 ||
                !int.TryParse(parts[0], out int day) || !int.TryParse(parts[1], out int month)) return null;
            int year = reference.Year;
            if (parts.Length == 3 && !int.TryParse(parts[2], out year)) return null;
            if (year is < 1900 or > 9999 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return null;
            DateTime date = new(year, month, day);
            if (parts.Length == 2 && date < reference && reference.Month == 12 && month == 1) date = date.AddYears(1);
            string time = match.Groups["time"].Value.Replace('.', ':');
            if (time.Length > 0 && TimeSpan.TryParseExact(time, new[] { @"h\:mm", @"hh\:mm" },
                    CultureInfo.InvariantCulture, out TimeSpan appointmentTime))
            {
                date = date.Add(appointmentTime);
            }
            return date;
        }

        public static void UseBundledActionsIfMissing(MailAnalysisRuleSet rules, string localPath, JsonSerializerOptions options)
        {
            if (rules.ActionRules != null) return;
            string bundled = Path.Combine(AppContext.BaseDirectory, "Rules", "MailAnalysisRules.json");
            if (!File.Exists(bundled) || string.Equals(Path.GetFullPath(localPath), bundled, StringComparison.OrdinalIgnoreCase)) return;
            rules.ActionRules = JsonSerializer.Deserialize<MailAnalysisRuleSet>(File.ReadAllText(bundled), options)?.ActionRules;
        }
    }
}
