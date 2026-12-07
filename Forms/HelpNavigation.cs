namespace TherapieTerminPlaner
{
    internal sealed class HelpNavigation : IMessageFilter
    {
        public bool PreFilterMessage(ref Message message)
        {
            const int keyDown = 0x0100;
            if (message.Msg != keyDown || message.WParam != (nint)Keys.F1 || Control.ModifierKeys != Keys.None)
            {
                return false;
            }

            Form? source = Control.FromChildHandle(message.HWnd)?.FindForm() ?? Form.ActiveForm;
            Form? owner = source;
            while (owner is { TopLevel: false }) owner = owner.Parent?.FindForm();
            owner ??= Form.ActiveForm;
            if (owner == null || owner.IsDisposed) return false;
            if (owner is not HelpForm && owner.Owner is not HelpForm)
            {
                Open(owner, TopicFor(source ?? owner));
            }
            return true;
        }

        internal static void Open(Form owner, HelpTopic topic)
        {
            HelpForm? help = owner.OwnedForms.OfType<HelpForm>().FirstOrDefault(form => !form.IsDisposed);
            if (help != null)
            {
                help.SelectTopic(topic);
                if (help.WindowState == FormWindowState.Minimized) help.WindowState = FormWindowState.Normal;
                help.Activate();
                return;
            }

            help = new HelpForm(topic) { ShowInTaskbar = false };
            help.Show(owner);
        }

        internal static HelpTopic TopicFor(Form form) => form switch
        {
            MainForm main => main.CurrentHelpTopic,
            SettingsForm settings => settings.CurrentHelpTopic,
            FirstStartHelpForm => HelpTopic.QuickStart,
            OnlineSearchForm or OnlineSearchProgressForm or ElevenSixteenBrowserSearchForm or ElevenSixteenWebViewForm => HelpTopic.Search,
            PracticeDetailsForm or PracticeEditForm => HelpTopic.Practices,
            FeedbackContactForm or VersionHistoryForm => HelpTopic.FeedbackAndVersions,
            MailReplyDraftForm or MailHistoryViewForm or MailDebugForm => HelpTopic.Mail,
            TaskWorkFormBase taskForm when HelpCatalog.TopicForTask(taskForm.CurrentHelpTaskType) is { } topic => topic,
            MailPreparationForm or FirstContactMailTaskForm => HelpTopic.FirstContactMail,
            MailFollowUpTaskForm => HelpTopic.MailFollowUp,
            FirstContactPhoneTaskForm => HelpTopic.FirstContactPhone,
            AppointmentConfirmationTaskForm or AppointmentPhoneQuestionsForm => HelpTopic.AppointmentConfirmation,
            PhoneGuideForm when form.Owner is { } guideOwner => TopicFor(guideOwner),
            PhoneGuideForm => HelpTopic.AppointmentConfirmation,
            AppointmentAttendanceTaskForm => HelpTopic.AppointmentAttendance,
            DocumentRequestTaskForm => HelpTopic.Documents,
            PostalDocumentTaskForm => HelpTopic.Postal,
            PracticeWaitingTaskForm => HelpTopic.AwaitMail,
            CallbackWaitingTaskForm => HelpTopic.AwaitCallback,
            ReplyQuestionTaskForm => HelpTopic.Review,
            PhoneCallbackTaskForm => HelpTopic.PhoneCallback,
            ContactResearchTaskForm => HelpTopic.Research,
            DocumentSelectionForm { Text: "Per Post senden" } => HelpTopic.Postal,
            DocumentSelectionForm { Text: "Dateien der Praxis" } => HelpTopic.Practices,
            DocumentSelectionForm when form.Owner != null => TopicFor(form.Owner),
            _ => HelpTopic.Overview
        };
    }
}
