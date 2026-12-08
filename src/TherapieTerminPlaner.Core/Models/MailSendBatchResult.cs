namespace TherapieTerminPlaner
{
    public class MailSendBatchResult
    {
        public int SuccessCount { get; set; }

        public List<MailSendFailure> Failures { get; set; } = new();

        public int FailureCount => Failures.Count;

        public List<MailSendFailure> RecordingFailures { get; } = new();

        public bool StoppedEarly { get; set; }

        public string StopReason { get; set; } = "";

        public string FormatSummary()
        {
            List<string> lines = new()
            {
                $"Erfolgreich gesendet: {SuccessCount}",
                $"Fehlgeschlagen oder unklar: {FailureCount}"
            };

            if (StoppedEarly)
            {
                lines.Add(StopReason);
            }

            lines.AddRange(Failures.Take(10).Select(failure => $"{failure.PracticeName}: {failure.ErrorMessage}"));
            lines.AddRange(RecordingFailures.Take(10).Select(failure =>
                $"{failure.PracticeName}: Gesendet, aber lokal nicht vollständig gespeichert. {failure.ErrorMessage}"));
            return string.Join(Environment.NewLine, lines);
        }
    }

    public class MailSendFailure
    {
        public int ItemIndex { get; set; }
        public bool CanRetryAutomatically { get; set; }
        internal bool DeliveryUncertain { get; set; }
        public string PracticeName { get; set; } = "";
        public string Email { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
    }

    public sealed record MailSendItem(
        string RecipientName,
        string RecipientAddress,
        Func<MimeKit.MimeMessage> CreateMessage,
        Action<MimeKit.MimeMessage> RecordSent,
        Action? BeforeSend = null);

    public enum MailSendPhase
    {
        Sending,
        Sent,
        Failed,
        Waiting
    }

    public sealed record MailSendProgress(int Index, string RecipientName, MailSendPhase Phase, int SecondsUntilNext = 0);
}
