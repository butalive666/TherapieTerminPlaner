namespace TherapieTerminPlaner
{
    public class PhoneCallbackTaskForm : GuidedTaskFormBase
    {
        public PhoneCallbackTaskForm(string? initialTaskId = null)
            : base(
                "Telefonischer Rückruf",
                Color.FromArgb(231, 126, 55),
                new[]
                {
                    PracticeTaskTypes.PhoneCallback
                },
                new[]
                {
                    "Rückruf durchgeführt",
                    "Nicht erreicht",
                    "Neuer Rückruf",
                    "Warteliste",
                    "Termin erhalten",
                    "Unterlagen nötig",
                    "Absage",
                    "Unklar"
                },
                showContactHistory: true, initialTaskId: initialTaskId)
        {
        }
    }
}
