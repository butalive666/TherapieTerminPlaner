namespace TherapieTerminPlaner
{
    /// <summary>Name, Version und Projektangaben, wie sie in der Oberfläche erscheinen.</summary>
    internal static class AppInfo
    {
        public const string Name = "Therapie Planner";
        public const string Authors = "butalive666 et al.";
        public const string RepositoryUrl = "https://github.com/butalive666/TherapieTerminPlaner";

        public static string Version => typeof(AppInfo).Assembly.GetName().Version?.ToString(3) ?? "";
    }
}
