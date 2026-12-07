namespace TherapieTerminPlaner
{
    public class PracticeTask
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string PracticeId { get; set; } = "";
        public string PracticeName { get; set; } = "";
        public string Type { get; set; } = "";
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string Status { get; set; } = "Offen";
        public string Channel { get; set; } = "";
        public DateTime? DueAt { get; set; }
        internal bool DueAtIncludesTime { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? CompletedAt { get; set; }
        public int PriorityBase { get; set; }
        public int PriorityComputed { get; set; }
        public int DisplayLane { get; set; }
        public string ColorKey { get; set; } = "";
        public bool IsAutomated { get; set; }
        public bool IsFollowUp { get; set; }
        public string Source { get; set; } = "";
        public bool CalendarExportEnabled { get; set; }
        public DateTime? CalendarExportedAt { get; set; }
        public string CalendarUid { get; set; } = "";
        public int CalendarSequence { get; set; }
        public int DurationMinutes { get; set; } = 30;
        public string CalendarTitle { get; set; } = "";
        public string CalendarDescription { get; set; } = "";
        public string Notes { get; set; } = "";

        public string DueDateText => DueAt.HasValue ? DueAt.Value.ToString("dd.MM.yyyy") : "";
        public string AutomationText => IsAutomated ? "Automatisierbar" : "Manuell";

        public bool IsActionableOn(DateTime day) =>
            (Status != PracticeTaskStatus.Waiting || DueAt.HasValue) &&
            (Type == PracticeTaskTypes.ConfirmAppointment || !DueAt.HasValue || DueAt.Value.Date <= day.Date);
    }

    public static class PracticeTaskTypes
    {
        public const string FirstContactMail = "Erstkontakt_Mail";
        public const string FirstContactPhone = "Erstkontakt_Telefon";
        public const string ResearchContactPath = "Kontaktweg_pruefen";
        public const string ResearchContactData = "Kontaktdaten_recherchieren";
        public const string FollowUpNoResponse = "Nachfrage_keine_Antwort";
        public const string FollowUpWaitingList = "Warteliste_nachfragen";
        public const string Recontact = "Erneut_Kontakt_aufnehmen";
        public const string PhoneCallback = "Telefonischer_Rueckruf";
        public const string ReviewReply = "Antwort_pruefen";
        public const string AnswerQuestion = "Rueckfrage_beantworten";
        public const string SendDocuments = "Unterlagen_senden";
        public const string ReviewPostalDocuments = "Unterlagen_Postversand_pruefen";
        public const string ConfirmAppointment = "Termin_bestaetigen";
        public const string AttendAppointment = "Termin_wahrnehmen";
        public const string CalendarExport = "Kalenderexport_erzeugen";
        public const string AwaitPracticeMail = "Praxis_Mailantwort_abwarten";
        public const string AwaitPracticeCall = "Praxis_Rueckruf_abwarten";

        internal static bool IsWaitingForPractice(string type) => type is AwaitPracticeMail or AwaitPracticeCall;
    }

    public static class PracticeTaskStatus
    {
        public const string Open = "Offen";
        public const string InProgress = "In Arbeit";
        public const string Waiting = "Wartet";
        public const string Done = "Erledigt";
        public const string Cancelled = "Abgebrochen";
    }
}
