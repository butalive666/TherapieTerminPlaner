using MailKit;

namespace TherapiePlanner
{
    public sealed record MailboxInboxItem(
        UniqueId Uid, uint UidValidity, string FromName, string FromAddress,
        string Subject, DateTimeOffset Date, bool IsRead);
}
