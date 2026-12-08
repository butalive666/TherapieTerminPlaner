namespace TherapieTerminPlaner
{
    internal static class CallbackWaitWorkflow
    {
        internal const string ExpiredSource = "Rückruf ausgeblieben";

        internal static DateTime Deadline(DateTime requestedAt, int days) =>
            requestedAt.AddDays(Math.Clamp(days, 1, 365));

        internal static string Describe(DateTime requestedAt, DateTime deadline) =>
            $"Seit dem {requestedAt:dd.MM.yyyy} wurde auf einen Rückruf der Praxis gewartet. " +
            $"Bis zum Ablauf der Frist am {deadline:dd.MM.yyyy} ist kein Rückruf eingegangen.";

        internal static string GuideReference(DateTime requestedAt) =>
            $"Ich hatte am {requestedAt:dd.MM.yyyy} um einen Rückruf gebeten. Da mich bisher kein Rückruf erreicht hat, melde ich mich noch einmal.";
    }
}
