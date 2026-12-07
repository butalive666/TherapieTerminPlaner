namespace TherapieTerminPlaner
{
    internal sealed record AppointmentPreparation
    {
        public AppointmentFormat Format { get; init; }
        public Dictionary<string, AppointmentPreparationItem> Items { get; init; } = new();
    }

    internal sealed record AppointmentPreparationItem(bool Done, string Details);

    internal enum AppointmentFormat
    {
        Undecided,
        InPerson,
        Online
    }
}
