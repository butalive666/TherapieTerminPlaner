namespace TherapieTerminPlaner
{
    public partial class MainForm
    {
        internal HelpTopic CurrentHelpTopic => tabWorkspace.SelectedTab?.Name switch
        {
            "Rohdaten" => HelpTopic.Practices,
            "Posteingang" or "Postausgang" => HelpTopic.Mail,
            "Einstellungen" => tabWorkspace.SelectedTab.Controls.OfType<SettingsForm>().FirstOrDefault()?.CurrentHelpTopic
                ?? HelpTopic.MailSettings,
            _ => HelpTopic.Overview
        };

        private void ShowFirstStartGuide()
        {
            AppSettingsStore store = new();
            if (store.Load().FirstStartHelpAcknowledged) return;
            using FirstStartHelpForm guide = new(() =>
            {
                AppSettings settings = store.Load();
                settings.FirstStartHelpAcknowledged = true;
                store.Save(settings);
            });
            guide.ShowDialog(this);
        }
    }
}
