using MailKit;

namespace TherapieTerminPlaner
{
    public sealed record MailboxInboxItem(
        UniqueId Uid, uint UidValidity, string FromName, string FromAddress,
        string Subject, DateTimeOffset Date, bool IsRead);
}
