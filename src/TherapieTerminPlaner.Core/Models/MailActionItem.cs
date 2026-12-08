namespace TherapieTerminPlaner
{
    public class MailActionItem
    {
        public PracticeEntry? Practice { get; set; }

        public bool ShouldSend { get; set; } = true;
        public bool RequiresManualRetry { get; set; }

        public string Aktion { get; set; } = "";
        public string PraxisName { get; set; } = "";
        public string Ort { get; set; } = "";
        public string Email { get; set; } = "";
        public string Status { get; set; } = "";
        public string Mailart { get; set; } = "";
        public string Grund { get; set; } = "";
        public string FaelligSeit { get; set; } = "";
        public string SubjectOverride { get; set; } = "";
        public string BodyOverride { get; set; } = "";
        public List<string> AttachmentPaths { get; set; } = new();
        public string QueuedHistoryEntryId { get; set; } = "";
        public string ReplyToHistoryEntryId { get; set; } = "";
        public string InReplyToMessageId { get; set; } = "";

        public int Priority { get; set; }
    }
}
