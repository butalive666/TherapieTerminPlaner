namespace TherapieTerminPlaner
{
    public class PracticeTaskGenerationService
    {
        private readonly PracticeTaskStore _taskStore;

        public PracticeTaskGenerationService()
            : this(new PracticeTaskStore())
        {
        }

        public PracticeTaskGenerationService(PracticeTaskStore taskStore)
        {
            _taskStore = taskStore;
        }

        public int EnsureInitialTasks(IEnumerable<PracticeEntry> practices)
        {
            int created = 0;
            _taskStore.CancelOpenFirstContactMailTasksForContactedPractices();

            foreach (PracticeEntry practice in practices)
            {
                PracticeTask? task = CreateInitialTask(practice);

                if (task == null)
                {
                    continue;
                }

                if (_taskStore.AddIfNoOpenTask(task))
                {
                    created++;
                }
            }

            return created;
        }

        private static PracticeTask? CreateInitialTask(PracticeEntry practice)
        {
            if (string.IsNullOrWhiteSpace(practice.Id) ||
                BlocksContactTasks(practice) ||
                HasContactAlreadyStarted(practice))
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(practice.Email))
            {
                return CreateTask(
                    practice,
                    PracticeTaskTypes.FirstContactMail,
                    "Erstkontakt per Mail",
                    "Erstkontaktmail vorbereiten oder später automatisiert versenden.",
                    "Mail",
                    dueInDays: 0,
                    priorityBase: 55,
                    displayLane: 6,
                    colorKey: "MailFirstContact",
                    isAutomated: true,
                    isFollowUp: false);
            }

            if (!string.IsNullOrWhiteSpace(practice.Telefon))
            {
                return CreateTask(
                    practice,
                    PracticeTaskTypes.FirstContactPhone,
                    "Erstkontakt telefonisch",
                    "Praxis telefonisch kontaktieren, weil keine E-Mail-Adresse vorliegt.",
                    "Telefon",
                    dueInDays: 0,
                    priorityBase: 50,
                    displayLane: 7,
                    colorKey: "PhoneFirstContact",
                    isAutomated: false,
                    isFollowUp: false);
            }

            if (!string.IsNullOrWhiteSpace(practice.Website))
            {
                return CreateTask(
                    practice,
                    PracticeTaskTypes.ResearchContactPath,
                    "Kontaktweg prüfen",
                    "Website prüfen und geeigneten Kontaktweg ermitteln.",
                    "Recherche",
                    dueInDays: 1,
                    priorityBase: 40,
                    displayLane: 8,
                    colorKey: "Research",
                    isAutomated: false,
                    isFollowUp: false);
            }

            return CreateTask(
                practice,
                PracticeTaskTypes.ResearchContactData,
                "Kontaktdaten recherchieren",
                "Kontaktdaten ergänzen, bevor ein Erstkontakt möglich ist.",
                "Recherche",
                dueInDays: 1,
                priorityBase: 35,
                displayLane: 8,
                colorKey: "Research",
                isAutomated: false,
                isFollowUp: false);
        }

        private static PracticeTask CreateTask(
            PracticeEntry practice,
            string type,
            string title,
            string description,
            string channel,
            int dueInDays,
            int priorityBase,
            int displayLane,
            string colorKey,
            bool isAutomated,
            bool isFollowUp)
        {
            return new PracticeTask
            {
                PracticeId = practice.Id,
                PracticeName = practice.Name,
                Type = type,
                Title = title,
                Description = description,
                Status = PracticeTaskStatus.Open,
                Channel = channel,
                DueAt = DateTime.Today.AddDays(dueInDays),
                CreatedAt = DateTime.Now,
                PriorityBase = priorityBase,
                DisplayLane = displayLane,
                ColorKey = colorKey,
                IsAutomated = isAutomated,
                IsFollowUp = isFollowUp,
                Source = "Rohdaten",
                CalendarExportEnabled = true,
                DurationMinutes = 30,
                CalendarTitle = title,
                CalendarDescription = string.IsNullOrWhiteSpace(practice.Name)
                    ? description
                    : practice.Name + "\r\n" + description
            };
        }

        private static bool BlocksContactTasks(PracticeEntry practice)
        {
            string status = practice.Status?.Trim() ?? "";

            return status.Equals("Absage", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Ungeeignet", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Archiv", StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasContactAlreadyStarted(PracticeEntry practice)
        {
            if (!string.IsNullOrWhiteSpace(practice.ErsteAnfrageAm) ||
                !string.IsNullOrWhiteSpace(practice.LetzteAnfrageAm) ||
                !string.IsNullOrWhiteSpace(practice.LetzteAntwortAm))
            {
                return true;
            }

            string status = practice.Status?.Trim() ?? "";

            return status.Equals("Angefragt", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Warteliste", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Antwort erhalten", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Termin möglich", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Unterlagen nötig", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Rückruf nötig", StringComparison.OrdinalIgnoreCase) ||
                status.Equals("Wiedervorlage", StringComparison.OrdinalIgnoreCase);
        }
    }
}
