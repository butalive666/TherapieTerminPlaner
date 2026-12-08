namespace TherapieTerminPlaner
{
    public class AppSettings
    {
        public MailSettings Mail { get; set; } = new();
        public WorkflowSettings Workflow { get; set; } = new();
        public OnlineSearchSettings OnlineSearch { get; set; } = new();
        public MailTemplateSettings Templates { get; set; } = new();
        public bool ShowMailDebugWindow { get; set; }
        public bool FirstStartHelpAcknowledged { get; set; }

        /// <summary>Darstellung: "System", "Hell" oder "Dunkel".</summary>
        public string ThemeMode { get; set; } = "System";

        /// <summary>Verhalten beim Schließen des Hauptfensters: "Fragen", "Hintergrund" oder "Beenden".</summary>
        public string CloseBehavior { get; set; } = "Fragen";
    }

    public class MailSettings
    {
        internal const int DefaultMessageSizeMb = 10;
        internal const int MaximumMessageSizeMb = 1000;

        public string Provider { get; set; } = "GMX";

        /// <summary>Mails nicht per SMTP senden, sondern nach Bestätigung im lokalen Mailprogramm öffnen.</summary>
        public bool UseLocalMailClient { get; set; }

        public string DisplayName { get; set; } = "";
        public string EmailAddress { get; set; } = "";
        public string CalendarExportRecipient { get; set; } = "";
        public int MessageSizeLimitMb { get; set; } = DefaultMessageSizeMb;
        public string UserName { get; set; } = "";

        public string EncryptedPassword { get; set; } = "";

        public string ImapHost { get; set; } = "imap.gmx.net";
        public int ImapPort { get; set; } = 993;
        public bool ImapUseSsl { get; set; } = true;

        public string SmtpHost { get; set; } = "mail.gmx.net";
        public int SmtpPort { get; set; } = 587;
        public bool SmtpUseStartTls { get; set; } = true;

        public int DelayBetweenMailsSeconds { get; set; } = 10;
    }

    public class WorkflowSettings
    {
        public int NoResponseFollowUpDays { get; set; } = 14;
        public int WaitingListFollowUpDays { get; set; } = 30;
        public int CallbackWaitDays { get; set; } = 14;
        public int PauseUncheckedFirstContactMailDays { get; set; } = 7;
        public int PauseUncheckedMailFollowUpDays { get; set; } = 7;
        public int PhoneRetryDays { get; set; } = 3;

        public bool CheckMailOnStartup { get; set; } = false;
        public int MailCheckIntervalMinutes { get; set; }

        public string DefaultAttachmentFolderPath { get; set; } = "";
    }

    public class OnlineSearchSettings
    {
        public string Bundesland { get; set; } = "";
        public bool EditSearchTerms { get; set; }
        public bool EditSpecialty { get; set; }
        public bool EnableOpenStreetMap { get; set; }
        public bool EnableWebSearch { get; set; }
        public bool EnableKvRegister { get; set; }
        public bool EnableClinicSources { get; set; }
        public bool ShowDebugPanel { get; set; } = false;
        public bool DebugElevenSixteenSearch { get; set; } = false;
        public bool DebugOpenStreetMapSearch { get; set; } = false;
        public bool DebugWebSearch { get; set; } = false;
        public bool DebugKvRegisterSearch { get; set; } = false;
        public bool DebugClinicSourcesSearch { get; set; } = false;
        public string LastSearchLocationText { get; set; } = "";
        public string WebSearchProvider { get; set; } = "";
        public string WebSearchApiKey { get; set; } = "";
        public string WebSearchEngineId { get; set; } = "";
        public int WebSearchMaxResults { get; set; } = 10;
    }

    public class MailTemplateSettings
    {
        public string FirstContactSubject { get; set; } = "Anfrage ADHS-Diagnostik und Behandlung";

        public string FirstContactBody { get; set; } =
            "Sehr geehrte Damen und Herren,\r\n\r\n" +
            "ich suche eine Möglichkeit zur ADHS-Diagnostik im Erwachsenenalter sowie gegebenenfalls eine anschließende ärztliche Behandlung.\r\n\r\n" +
            "Können Sie mir mitteilen, ob Ihre Praxis aktuell entsprechende Diagnostik anbietet und ob eine Aufnahme neuer Patientinnen und Patienten möglich ist?\r\n\r\n" +
            "Falls ja, würde mich interessieren:\r\n" +
            "- mit welcher Wartezeit ungefähr zu rechnen ist\r\n" +
            "- ob gesetzlich Versicherte, privat Versicherte oder Selbstzahler aufgenommen werden\r\n" +
            "- ob vorab Unterlagen benötigt werden\r\n\r\n" +
            "Mit freundlichen Grüßen\r\n" + MailTemplateService.OwnNamePlaceholder;

        public string WaitingListFollowUpSubject { get; set; } = "Nachfrage zur Warteliste ADHS-Diagnostik";

        public string WaitingListFollowUpBody { get; set; } =
            "Sehr geehrte Damen und Herren,\r\n\r\n" +
            "ich hatte Sie zuletzt am {LetzteAnfrageAm} bezüglich einer ADHS-Diagnostik im Erwachsenenalter kontaktiert.\r\n\r\n" +
            "Da mir mitgeteilt wurde, dass es eine Warteliste bzw. längere Wartezeit gibt, wollte ich freundlich nachfragen, ob sich inzwischen eine Möglichkeit für einen Termin oder eine Aufnahme ergeben hat.\r\n\r\n" +
            "Der bisherige Stand war:\r\n" +
            "{WartezeitOderTermin}\r\n\r\n" +
            "Ich würde mich über eine kurze Rückmeldung freuen.\r\n\r\n" +
            "Mit freundlichen Grüßen\r\n" + MailTemplateService.OwnNamePlaceholder;

        public string NoResponseFollowUpSubject { get; set; } = "Nachfrage zu meiner Anfrage zur ADHS-Diagnostik";

        public string NoResponseFollowUpBody { get; set; } =
            "Sehr geehrte Damen und Herren,\r\n\r\n" +
            "ich hatte Sie am {LetzteAnfrageAm} bezüglich einer ADHS-Diagnostik im Erwachsenenalter kontaktiert.\r\n\r\n" +
            "Da ich bisher keine Rückmeldung erhalten habe, wollte ich freundlich nachfragen, ob meine Anfrage bei Ihnen eingegangen ist und ob grundsätzlich eine Diagnostik bzw. Aufnahme möglich wäre.\r\n\r\n" +
            "Ich würde mich über eine kurze Rückmeldung freuen.\r\n\r\n" +
            "Mit freundlichen Grüßen\r\n" + MailTemplateService.OwnNamePlaceholder;

        public string AppointmentConfirmationSubject { get; set; } = "Bestätigung des Termins";

        public string AppointmentConfirmationBody { get; set; } =
            "Sehr geehrte Damen und Herren,\r\n\r\n" +
            "vielen Dank für Ihre Nachricht und das Terminangebot.\r\n\r\n" +
            "Hiermit bestätige ich den Termin am {Termin}.\r\n\r\n" +
            "Mit freundlichen Grüßen\r\n" + MailTemplateService.OwnNamePlaceholder;
    }
}
