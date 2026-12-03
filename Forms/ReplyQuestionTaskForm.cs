namespace TherapieTerminPlaner
{
    public class ReplyQuestionTaskForm : GuidedTaskFormBase
    {
        public ReplyQuestionTaskForm(string? initialTaskId = null)
            : base(
                "Antworten und Rückfragen",
                Color.FromArgb(238, 204, 92),
                new[]
                {
                    PracticeTaskTypes.ReviewReply,
                    PracticeTaskTypes.AnswerQuestion
                },
                new[]
                {
                    "Antwort lesen",
                    "Rückfrage beantworten",
                    "Terminangebot prüfen",
                    "Unterlagen gefordert",
                    "Warteliste",
                    "Absage",
                    "Ungeeignet",
                    "Unklar"
                },
                showContactHistory: true, initialTaskId: initialTaskId)
        {
        }
    }
}
