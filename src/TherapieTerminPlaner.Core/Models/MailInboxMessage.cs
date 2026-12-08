namespace TherapieTerminPlaner
{
    public class MailInboxMessage
    {
        internal bool CanAssignToPractice { get; set; } = true;
        public string FromName { get; set; } = "";
        public string FromAddress { get; set; } = "";
        public string Subject { get; set; } = "";
        public string DateText { get; set; } = "";
        public string SortTimestamp { get; set; } = "";
        public string BodyText { get; set; } = "";
        public string MessageId { get; set; } = "";
        public string ImapUid { get; set; } = "";
        public string SourceFingerprint { get; set; } = "";
        public List<string> AttachmentFileNames { get; set; } = new();
        public List<string> AttachmentPaths { get; set; } = new();
    }
}
