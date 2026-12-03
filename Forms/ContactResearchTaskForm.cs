namespace TherapieTerminPlaner
{
    public class ContactResearchTaskForm : GuidedTaskFormBase
    {
        public ContactResearchTaskForm(string? initialTaskId = null)
            : base(
                "Kontakt recherchieren",
                Color.FromArgb(174, 178, 184),
                new[]
                {
                    PracticeTaskTypes.ResearchContactPath,
                    PracticeTaskTypes.ResearchContactData
                },
                new[]
                {
                    "Website prüfen",
                    "E-Mail recherchieren",
                    "Telefon recherchieren",
                    "116117 erneut prüfen",
                    "Manuell anrufen",
                    "Keine Daten gefunden",
                    "Später prüfen",
                    "Recherche erledigt"
                },
                initialTaskId: initialTaskId)
        {
        }
    }
}
