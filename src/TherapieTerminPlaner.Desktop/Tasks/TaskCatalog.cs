using Avalonia.Media;

namespace TherapieTerminPlaner
{
    internal sealed record TaskSummaryDefinition(string Title, Color Color, params string[] TaskTypes)
    {
        public bool Matches(string type) => TaskTypes.Contains(type, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Aufgabengruppen des Dashboards (aus DashboardOverviewControl.GetSummaryDefinitions).</summary>
    internal static class TaskCatalog
    {
        public static readonly Color DocumentsColor = Ui.Rgb(156, 119, 210);

        public static readonly IReadOnlyList<TaskSummaryDefinition> SummaryDefinitions = new List<TaskSummaryDefinition>
        {
            new("Termin wahrnehmen", Ui.Rgb(83, 176, 112), PracticeTaskTypes.AttendAppointment),
            new("Termin / Bestätigung", Ui.Rgb(83, 176, 112), PracticeTaskTypes.ConfirmAppointment),
            new("Unterlagen", DocumentsColor, PracticeTaskTypes.SendDocuments),
            new(PostalDocumentReminder.Title, DocumentsColor, PracticeTaskTypes.ReviewPostalDocuments),
            new("Antwort / Rückfrage", Ui.Rgb(238, 204, 92), PracticeTaskTypes.ReviewReply, PracticeTaskTypes.AnswerQuestion),
            new("Telefonischer Rückruf", Ui.Rgb(231, 126, 55), PracticeTaskTypes.PhoneCallback),
            new("Auf Rückruf warten", Ui.Rgb(218, 147, 104), PracticeTaskTypes.AwaitPracticeCall),
            new("Auf Mailantwort warten", Ui.Rgb(121, 152, 206), PracticeTaskTypes.AwaitPracticeMail),
            new("Mail-Nachfassen", Ui.Rgb(79, 119, 196), PracticeTaskTypes.FollowUpNoResponse, PracticeTaskTypes.FollowUpWaitingList, PracticeTaskTypes.Recontact),
            new("Erstkontakt Mail", Ui.Rgb(142, 182, 231), PracticeTaskTypes.FirstContactMail),
            new("Erstkontakt Telefon", Ui.Rgb(244, 173, 104), PracticeTaskTypes.FirstContactPhone),
            new("Recherche", Ui.Rgb(174, 178, 184), PracticeTaskTypes.ResearchContactPath, PracticeTaskTypes.ResearchContactData)
        };

        public static TaskSummaryDefinition? FindDefinition(string type) =>
            SummaryDefinitions.FirstOrDefault(definition => definition.Matches(type));

        public static Color GetColor(PracticeTask task) => FindDefinition(task.Type)?.Color ?? Ui.Rgb(95, 100, 108);
    }

    /// <summary>Wählt das passende Aufgabenfenster (DashboardOverviewControl.CreateTaskForm).</summary>
    internal static class TaskWindows
    {
        public static TaskWorkWindowBase Create(TaskSummaryDefinition definition, string? taskId = null)
        {
            if (definition.Matches(PracticeTaskTypes.AwaitPracticeCall))
                return new CallbackWaitingTaskWindow(definition.Title, definition.Color, taskId);
            string? waitingType = definition.TaskTypes.FirstOrDefault(PracticeTaskTypes.IsWaitingForPractice);
            if (waitingType != null) return new PracticeWaitingTaskWindow(definition.Title, definition.Color, waitingType, taskId);
            if (definition.Matches(PracticeTaskTypes.FirstContactMail)) return new FirstContactMailTaskWindow(taskId);
            if (definition.Matches(PracticeTaskTypes.ConfirmAppointment)) return new AppointmentConfirmationTaskWindow(taskId);
            if (definition.Matches(PracticeTaskTypes.AttendAppointment)) return new AppointmentAttendanceTaskWindow(taskId);
            if (definition.Matches(PracticeTaskTypes.SendDocuments)) return new DocumentRequestTaskWindow(taskId);
            if (definition.Matches(PracticeTaskTypes.ReviewPostalDocuments)) return new PostalDocumentTaskWindow(taskId);
            if (definition.Matches(PracticeTaskTypes.ReviewReply) || definition.Matches(PracticeTaskTypes.AnswerQuestion))
                return new ReplyQuestionTaskWindow(taskId);
            if (definition.Matches(PracticeTaskTypes.PhoneCallback)) return new PhoneCallbackTaskWindow(taskId);
            if (definition.Matches(PracticeTaskTypes.FollowUpNoResponse) || definition.Matches(PracticeTaskTypes.FollowUpWaitingList) ||
                definition.Matches(PracticeTaskTypes.Recontact))
                return new MailFollowUpTaskWindow(taskId);
            if (definition.Matches(PracticeTaskTypes.FirstContactPhone)) return new FirstContactPhoneTaskWindow(taskId);
            return new ContactResearchTaskWindow(taskId);
        }

        public static TaskWorkWindowBase Create(PracticeTask task)
        {
            if (string.Equals(task.Type, PracticeTaskTypes.CalendarExport, StringComparison.OrdinalIgnoreCase))
                return new AppointmentConfirmationTaskWindow(task.Id);
            TaskSummaryDefinition? definition = TaskCatalog.FindDefinition(task.Type);
            return definition == null ? new ContactResearchTaskWindow(task.Id) : Create(definition, task.Id);
        }
    }
}
