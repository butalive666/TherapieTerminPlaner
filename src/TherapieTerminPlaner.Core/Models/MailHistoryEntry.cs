namespace TherapieTerminPlaner
{
    public class MailHistoryEntry
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string PracticeKey { get; set; } = "";
        public string PracticeName { get; set; } = "";
        public string PracticeEmail { get; set; } = "";
        public string Direction { get; set; } = "";
        public string MailType { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public string Subject { get; set; } = "";
        public string BodyText { get; set; } = "";
        public string SentOrReceivedAt { get; set; } = "";
        public string SortTimestamp { get; set; } = "";
        public List<string> AttachmentFileNames { get; set; } = new();
        public List<string> AttachmentPaths { get; set; } = new();
        public string AnalysisSummary { get; set; } = "";
        public int TaskAnalysisVersion { get; set; }
        public string SourceMessageId { get; set; } = "";
        public string SourceImapUid { get; set; } = "";
        public string SourceFingerprint { get; set; } = "";
        public string ReplyToHistoryEntryId { get; set; } = "";
        public string InReplyToMessageId { get; set; } = "";
        public bool IsQueuedForSend { get; set; }
        public bool RequiresManualRetry { get; set; }
        public string OutboxStatus { get; set; } = "";
        public DateTime? ConfirmedAppointmentAt { get; set; }
        public bool AppointmentCalendarExportPending { get; set; }
    }
}
