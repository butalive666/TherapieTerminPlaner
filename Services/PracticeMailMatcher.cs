using System.Text.RegularExpressions;
using MimeKit;

namespace TherapieTerminPlaner
{
    internal sealed record PracticeMailMatch(PracticeEntry Practice, bool RequiresAttachment = false);

    internal sealed class PracticeMailMatcher
    {
        private readonly Dictionary<string, HashSet<PracticeEntry>> _addresses = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, HashSet<PracticeEntry>> _domains = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, HashSet<PracticeEntry>> _messageIds = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<PracticeEntry> _contacted = new();
        private readonly HashSet<string> _ownAddresses;

        public PracticeMailMatcher(IEnumerable<PracticeEntry> practices, IEnumerable<MailHistoryEntry> history, MailSettings settings)
        {
            _ownAddresses = new([ParseAddress(settings.EmailAddress), ParseAddress(settings.UserName)], StringComparer.OrdinalIgnoreCase);
            Dictionary<string, HashSet<PracticeEntry>> byKey = new(StringComparer.OrdinalIgnoreCase);
            foreach (PracticeEntry practice in practices)
            {
                Add(byKey, practice.Id, practice);
                Add(byKey, MailHistoryStore.CreateLegacyPracticeKey(practice), practice);
                AddAddress(practice.Email, practice);
                Add(_domains, WebsiteDomain(practice.Website), practice);
                if (!string.IsNullOrWhiteSpace(practice.ErsteAnfrageAm) || !string.IsNullOrWhiteSpace(practice.LetzteAnfrageAm))
                    _contacted.Add(practice);
            }

            foreach (MailHistoryEntry entry in history.Where(entry => !entry.IsQueuedForSend))
            {
                if (string.IsNullOrWhiteSpace(entry.PracticeKey) ||
                    !byKey.TryGetValue(entry.PracticeKey, out var matches) || matches.Count != 1) continue;
                PracticeEntry practice = matches.Single();
                if (string.Equals(entry.Direction, "Ausgehend", StringComparison.OrdinalIgnoreCase))
                {
                    _contacted.Add(practice);
                    Add(_messageIds, NormalizeMessageId(entry.SourceMessageId), practice);
                    if (!string.IsNullOrWhiteSpace(entry.To) &&
                        InternetAddressList.TryParse(entry.To, out InternetAddressList? recipients))
                    {
                        MailboxAddress[] mailboxes = recipients.Mailboxes.Take(2).ToArray();
                        if (mailboxes.Length == 1) AddAddress(mailboxes[0].Address, practice);
                    }
                }
                else if (string.Equals(entry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase) &&
                         !string.Equals(entry.MailType, nameof(MailAnalysisCategory.Unzustellbar), StringComparison.OrdinalIgnoreCase) &&
                         !IsDeliveryReport(entry.From, entry.Subject))
                {
                    RememberIncoming(entry.SourceMessageId, entry.From, practice);
                }
            }
        }

        public PracticeMailMatch? Find(MimeMessage message, string fromAddress, string body, bool deliveryReport)
        {
            string searchableText = (message.Subject ?? "") + "\n" + body;
            if (deliveryReport) return FindDeliveryReport(searchableText);

            string sender = ParseAddress(fromAddress);
            if (sender.Length == 0 || _ownAddresses.Contains(sender)) return null;
            _addresses.TryGetValue(sender, out var senderMatches);

            HashSet<PracticeEntry> threadMatches = new();
            foreach (string reference in message.References.Append(message.InReplyTo ?? ""))
            {
                if (_messageIds.TryGetValue(NormalizeMessageId(reference), out var matches))
                    threadMatches.UnionWith(matches);
            }

            if (threadMatches.Count > 0)
            {
                if (threadMatches.Count != 1) return null;
                PracticeEntry practice = threadMatches.Single();
                return senderMatches == null || senderMatches.Contains(practice) ? new(practice) : null;
            }

            if (senderMatches != null)
            {
                PracticeEntry? practice = senderMatches.Count == 1
                    ? senderMatches.Single()
                    : Unique(senderMatches.Where(candidate =>
                        !string.IsNullOrWhiteSpace(candidate.Name) &&
                        searchableText.Contains(candidate.Name.Trim(), StringComparison.OrdinalIgnoreCase)));
                return practice == null ? null : new(practice, RequiresAttachment: !_contacted.Contains(practice));
            }

            string domain = AddressDomain(sender);
            if (_domains.TryGetValue(domain, out var domainMatches) && domainMatches.Count == 1)
            {
                PracticeEntry practice = domainMatches.Single();
                if (_contacted.Contains(practice) &&
                    domain.Equals(WebsiteDomain(practice.Website), StringComparison.OrdinalIgnoreCase) &&
                    domain.Equals(AddressDomain(ParseAddress(practice.Email)), StringComparison.OrdinalIgnoreCase))
                {
                    return new(practice);
                }
            }
            return null;
        }

        public PracticeEntry? FindRecordedPractice(string? messageId) =>
            _messageIds.TryGetValue(NormalizeMessageId(messageId), out var matches) && matches.Count == 1
                ? matches.Single() : null;

        public void RememberIncoming(string? messageId, string sender, PracticeEntry practice)
        {
            Add(_messageIds, NormalizeMessageId(messageId), practice);
            AddAddress(sender, practice);
            _contacted.Add(practice);
        }

        public static bool IsDeliveryReport(MimeMessage message, string from) =>
            (message.Body is MultipartReport report &&
             string.Equals(report.ContentType.Parameters["report-type"], "delivery-status", StringComparison.OrdinalIgnoreCase)) ||
            IsDeliveryReport(from, message.Subject);

        private static bool IsDeliveryReport(string? from, string? subject)
        {
            string sender = ParseAddress(from).ToLowerInvariant();
            string title = (subject ?? "").ToLowerInvariant();
            return (sender.Contains("mailer-daemon") || sender.Contains("postmaster") ||
                    sender.Contains("mail delivery") || sender.Contains("delivery-status")) &&
                   (title.Contains("undelivered") || title.Contains("unzustellbar") || title.Contains("delivery status") ||
                    title.Contains("mail delivery failed") || title.Contains("zustellung fehlgeschlagen"));
        }

        private PracticeMailMatch? FindDeliveryReport(string text)
        {
            HashSet<PracticeEntry> matches = new();
            foreach (Match address in Regex.Matches(text, """[^\s<>()\[\],;:"]+@[^\s<>()\[\],;:"]+"""))
            {
                if (_addresses.TryGetValue(address.Value.TrimEnd('.'), out var candidates))
                    matches.UnionWith(candidates.Where(_contacted.Contains));
            }
            return matches.Count == 1 ? new(matches.Single()) : null;
        }

        private void AddAddress(string value, PracticeEntry practice)
        {
            string address = ParseAddress(value);
            Add(_addresses, address, practice);
            Add(_domains, AddressDomain(address), practice);
        }

        private static void Add(Dictionary<string, HashSet<PracticeEntry>> index, string key, PracticeEntry practice)
        {
            if (key.Length == 0) return;
            if (!index.TryGetValue(key, out var matches)) index[key] = matches = new();
            matches.Add(practice);
        }

        private static PracticeEntry? Unique(IEnumerable<PracticeEntry> practices)
        {
            using IEnumerator<PracticeEntry> matches = practices.GetEnumerator();
            if (!matches.MoveNext()) return null;
            PracticeEntry first = matches.Current;
            return matches.MoveNext() ? null : first;
        }

        private static string ParseAddress(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            if (MailboxAddress.TryParse(value, out MailboxAddress? address)) return address.Address;

            // Older histories store the display name without quoting.
            Match mailbox = Regex.Match(value, """<([^<>]+)>\s*$""");
            return mailbox.Success && MailboxAddress.TryParse(mailbox.Groups[1].Value, out address) ? address.Address : "";
        }

        private static string AddressDomain(string address)
        {
            int at = address.LastIndexOf('@');
            return at >= 0 ? address[(at + 1)..].TrimEnd('.') : "";
        }

        private static string WebsiteDomain(string? value)
        {
            string url = value?.Trim() ?? "";
            if (url.Length == 0) return "";
            if (!url.Contains("://", StringComparison.Ordinal)) url = "https://" + url;
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("http" or "https")) return "";
            return uri.IdnHost.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? uri.IdnHost[4..] : uri.IdnHost;
        }

        private static string NormalizeMessageId(string? value) => (value ?? "").Trim().Trim('<', '>');
    }
}
