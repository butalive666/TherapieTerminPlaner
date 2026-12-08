using Avalonia;

namespace TherapiePlanner
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            // Die Suchauswertung nutzt viele verschiedene Regex-Muster; der Standard-Cache (15) reicht dafür nicht.
            System.Text.RegularExpressions.Regex.CacheSize = 128;
            try
            {
                // Bis Version 2.0.3 hieß der Datenordner "TherapieTerminPlaner".
                AppPaths.MigrateLegacyData();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine("TherapiePlanner: Alte Daten konnten nicht übernommen werden: " + error.Message);
            }
            try
            {
                LocalDataReset.OpenSession();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
            {
                Console.Error.WriteLine("TherapiePlanner: " + error.Message);
                App.StartupError = error.Message;
            }

            int exitCode;
            try
            {
                if (App.StartupError == null)
                {
                    AppDataInitializer.EnsureInitialized();
                }

                exitCode = BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            }
            finally
            {
                if (App.StartupError == null)
                {
                    try { LocalDataReset.CloseSession(); } catch { }
                }
            }

            // Hintergrund-Threads (Mailabruf, Browser-Automatisierung) dürfen den Prozess nicht offen halten.
            Environment.Exit(exitCode);
            return exitCode;
        }

        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
    }
}
