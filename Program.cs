namespace TherapieTerminPlaner
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();
            try
            {
                LocalDataReset.OpenSession();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
            {
                MessageBox.Show(error.Message, "TherapieTerminPlaner", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            HelpNavigation helpNavigation = new();
            UpdateInstallation? update = null;
            try
            {
                AppDataInitializer.EnsureInitialized();
                Application.AddMessageFilter(helpNavigation);
                MainForm mainForm = new();
                Application.Run(mainForm);
                update = mainForm.PendingUpdate;
            }
            finally
            {
                Application.RemoveMessageFilter(helpNavigation);
                LocalDataReset.CloseSession();
            }

            if (update != null)
            {
                try
                {
                    update.Start();
                }
                catch (Exception error) when (error is IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    update.Discard();
                    MessageBox.Show("Das Update konnte nicht gestartet werden.\n\n" + error.Message,
                        "TherapieTerminPlaner", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
