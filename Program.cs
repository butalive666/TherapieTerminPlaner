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
            try
            {
                AppDataInitializer.EnsureInitialized();
                Application.AddMessageFilter(helpNavigation);
                Application.Run(new MainForm());
            }
            finally
            {
                Application.RemoveMessageFilter(helpNavigation);
                LocalDataReset.CloseSession();
            }
        }
    }
}
