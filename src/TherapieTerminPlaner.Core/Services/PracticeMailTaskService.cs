namespace TherapieTerminPlaner
{
    public sealed class PracticeMailTaskService
    {
        public const string Source = "Mailanalyse";
        internal const string PhoneConfirmationTitle = "Termin telefonisch bestätigen";
        private readonly PracticeTaskStore _tasks;

        public PracticeMailTaskService(PracticeTaskStore tasks)
        {
            _tasks = tasks;
        }

        internal bool CorrectExistingPhoneConfirmation(PracticeEntry practice, MailAnalysisResult result, string historyId, DateTime now)
        {
            if (!result.Actions.Any(action => action.Kind == MailActionKind.AppointmentPhoneConfirmation) ||
                !result.Actions.Any(action => action.Kind == MailActionKind.Appointment && action.Date.HasValue) ||
                result.Actions.Any(action => action.Kind is MailActionKind.Decline or MailActionKind.Ineligible or MailActionKind.DeliveryFailure))
            {
                return false;
            }

            bool separateCall = result.Actions.Any(action => action.Kind == MailActionKind.Call);
            var (updated, cancelledCallback) = _tasks.CorrectPhoneConfirmation(practice.Id, historyId, !separateCall, now);
            if (!updated) return false;

            result.Category = MailAnalysisCategory.Terminangebot;
            result.AssignedTasks.Add(PhoneConfirmationTitle + " (Kanal korrigiert)");
            if (cancelledCallback) result.AssignedTasks.Add("Doppelten Rückruf abgebrochen");
            string reference = MailDiagnostics.Reference(result.Mail.MessageId, result.Mail.ImapUid);
            MailDiagnostics.Write(MailDebugArea.Aufgaben, string.Join(". ", result.AssignedTasks) + "." + reference);
            return true;
        }

        public void Apply(PracticeEntry practice, MailAnalysisResult result, string historyId, int waitingListDays, DateTime now)
        {
            string reference = MailDiagnostics.Reference(result.Mail.MessageId, result.Mail.ImapUid);
            MailActionFinding? Find(MailActionKind kind) => result.Actions.FirstOrDefault(action => action.Kind == kind);

            MailActionFinding? decline = Find(MailActionKind.Decline);
            MailActionFinding? ineligible = Find(MailActionKind.Ineligible);
            MailActionFinding? revisit = Find(MailActionKind.Recontact);
            MailActionFinding? waiting = Find(MailActionKind.WaitingList);
            MailActionFinding? call = Find(MailActionKind.Call);
            MailActionFinding? phoneConfirmation = Find(MailActionKind.AppointmentPhoneConfirmation);
            MailActionFinding? required = Find(MailActionKind.SendDocuments);
            MailActionFinding? optional = Find(MailActionKind.OptionalDocuments);
            MailActionFinding? question = Find(MailActionKind.Question);
            MailActionFinding? documentReceipt = Find(MailActionKind.DocumentReceipt);
            MailActionFinding? acknowledgement = Find(MailActionKind.Acknowledgement);
            MailActionFinding? deliveryFailure = Find(MailActionKind.DeliveryFailure);
            var appointments = result.Actions.Where(action => action.Kind == MailActionKind.Appointment && action.Date.HasValue).ToList();
            bool hasAppointment = Find(MailActionKind.Appointment) != null;
            bool sameOptionalRequest = required != null && optional != null && required.Evidence == optional.Evidence;
            if (sameOptionalRequest) required = null;

            DateTime received = MailActionRecognition.GetMailDate(result.Mail);
            practice.LetzteAntwortAm = DateTextFormatter.FormatDate(received);
            practice.HatAntwort = "Ja";

            if (deliveryFailure != null || result.Category == MailAnalysisCategory.Unzustellbar)
            {
                practice.HatAntwort = "Nein";
                SetStatus("Wiedervorlage", "E-Mail-Adresse prüfen", now.Date);
                Assign(PracticeTaskTypes.ResearchContactPath, "E-Mail-Adresse prüfen", "Die letzte Mail konnte nicht zugestellt werden.",
                    "Recherche", now.Date, 70, 8, "ContactResearch", evidence: deliveryFailure);
                CancelNoResponseTasks();
                return;
            }

            if (hasAppointment && (decline != null || ineligible != null))
            {
                Review("Die Praxis nennt einen Termin und zugleich eine Absage. Bitte prüfe die vollständige Mail.");
                CancelNoResponseTasks();
                return;
            }

            bool callbackReleased = documentReceipt != null && _tasks.OpenCallbackAfterDocumentReceipt(practice.Id, now);
            if (callbackReleased)
            {
                result.AssignedTasks.Add("Telefonisch Kontakt aufnehmen (jetzt offen)");
                MailDiagnostics.Write(MailDebugArea.Aufgaben,
                    $"Telefonisch Kontakt aufnehmen – durch Unterlagenbestätigung geöffnet, fällig am {now:dd.MM.yyyy}.{reference}");
            }

            if (revisit?.Date is { } revisitDate && !hasAppointment && ineligible == null)
            {
                if (decline != null) result.Category = MailAnalysisCategory.Absage;
                SetStatus("Wiedervorlage", "Erneut Kontakt aufnehmen", revisitDate);
                Assign(PracticeTaskTypes.Recontact, "Erneut Kontakt aufnehmen",
                    "Die Praxis bittet um eine spätere Anfrage, falls noch Bedarf besteht.",
                    "Mail", revisitDate, 50, 5, "MailFollowUp", isFollowUp: true, evidence: revisit);
            }
            else if (ineligible != null || (result.Actions.Count == 0 && result.Category == MailAnalysisCategory.Ungeeignet))
            {
                result.Category = MailAnalysisCategory.Ungeeignet;
                SetStatus("Ungeeignet", "Kontakt abgeschlossen");
            }
            else if (waiting != null && !hasAppointment)
            {
                result.Category = MailAnalysisCategory.Warteliste;
                DateTime followUp = waiting.Date ?? received.AddDays(Math.Clamp(waitingListDays, 1, 365));
                SetStatus("Warteliste", "Warteliste später prüfen", followUp);
                Assign(PracticeTaskTypes.FollowUpWaitingList, "Warteliste nachfragen",
                    "Nachfragen, falls bis dahin keine Rückmeldung der Praxis eingegangen ist.",
                    "Mail", followUp, 48, 5, "MailFollowUp", isFollowUp: true, evidence: waiting);
            }
            else if (!hasAppointment && (decline != null ||
                     (result.Actions.Count == 0 && result.Category == MailAnalysisCategory.Absage && !result.IsAmbiguous)))
            {
                result.Category = MailAnalysisCategory.Absage;
                SetStatus("Absage", "Kontakt abgeschlossen");
            }
            else if (hasAppointment)
            {
                DateTime? deadline = phoneConfirmation?.Date ?? Find(MailActionKind.AppointmentDeadline)?.Date;
                if (appointments.Count == 1 && appointments[0].Date is { } appointment &&
                    appointment > now && appointment.TimeOfDay != TimeSpan.Zero &&
                    (deadline == null || (deadline >= now.Date && deadline <= appointment.Date)))
                {
                    result.Category = MailAnalysisCategory.Terminangebot;
                    practice.WartezeitOderTermin = appointment.ToString("dd.MM.yyyy HH:mm");
                    string title = phoneConfirmation != null ? PhoneConfirmationTitle : "Termin bestätigen";
                    SetStatus("Termin möglich", phoneConfirmation != null ? PhoneConfirmationTitle : "Terminangebot prüfen", deadline);
                    Assign(PracticeTaskTypes.ConfirmAppointment, title,
                        $"Angebotenes Erstgespräch am {practice.WartezeitOderTermin} Uhr." +
                        (phoneConfirmation != null ? " Die Praxis bittet um telefonische Bestätigung." : ""),
                        phoneConfirmation != null ? "Telefon" : "Mail", deadline ?? now.Date, 84, 1, "Appointment",
                        evidence: phoneConfirmation ?? appointments[0]);
                }
                else
                {
                    Review("Bitte prüfe Termin, Uhrzeit oder Rückmeldefrist in der Originalmail.");
                }
            }
            else if (required != null)
            {
                result.Category = MailAnalysisCategory.Unterlagen_erforderlich;
                SetStatus("Unterlagen nötig", "Unterlagen prüfen oder senden", required.Date);
            }
            else if (call != null)
            {
                result.Category = MailAnalysisCategory.Telefonische_Kontaktaufnahme;
                SetStatus("Rückruf nötig", call.WaitForDocuments ? "Eingangsbestätigung der Unterlagen abwarten" : "Telefonisch Kontakt aufnehmen");
            }
            else if (question != null)
            {
                result.Category = MailAnalysisCategory.Rueckfrage;
                SetStatus("Antwort erhalten", "Rückfrage beantworten", question.Date);
            }
            else if (documentReceipt != null)
            {
                if (callbackReleased)
                {
                    SetStatus("Rückruf nötig", "Telefonisch Kontakt aufnehmen", now.Date);
                }
            }
            else if (acknowledgement != null || result.Category == MailAnalysisCategory.Eingangsbestaetigung)
            {
                if (string.IsNullOrWhiteSpace(practice.Status) || practice.Status is "Neu" or "Angefragt" or "Antwort erhalten")
                {
                    practice.Status = "Antwort erhalten";
                    practice.NaechsteAktion = "Inhaltliche Antwort abwarten";
                }
                result.Category = MailAnalysisCategory.Eingangsbestaetigung;
                result.IsSafeForAutomaticApply = true;
                return;
            }
            else if (optional == null)
            {
                Review("Die Antwort lässt sich keiner eindeutigen Aufgabe zuordnen.");
            }
            else
            {
                SetStatus("Antwort erhalten", "Freiwillige Unterlagen prüfen");
            }

            if (required != null || optional != null)
            {
                Assign(PracticeTaskTypes.SendDocuments, required != null ? "Unterlagen senden" : "Unterlagen senden (optional)",
                    required != null ? "Die Praxis bittet um Unterlagen." : "Freiwillig, falls passende Unterlagen vorliegen.",
                    "Mail", required != null ? required.Date ?? now.Date : null, required != null ? 68 : 30, 2, "Documents",
                    evidence: required ?? optional);
            }

            if (call != null)
            {
                bool waitForDocuments = call.WaitForDocuments && documentReceipt == null;
                Assign(PracticeTaskTypes.PhoneCallback, "Telefonisch Kontakt aufnehmen",
                    waitForDocuments
                        ? "Auf die Eingangsbestätigung der Unterlagen warten. Danach bei der Praxis anrufen."
                        : "Bei der Praxis anrufen und das weitere Vorgehen besprechen.",
                    "Telefon", waitForDocuments ? null : call.Date ?? now.Date, 64, 4, "PhoneCallback",
                    status: waitForDocuments ? PracticeTaskStatus.Waiting : PracticeTaskStatus.Open, evidence: call);
            }

            if (question != null)
            {
                Assign(PracticeTaskTypes.AnswerQuestion, "Rückfrage beantworten", "Die Praxis bittet um eine Rückmeldung.",
                    "Mail", question.Date ?? now.Date, 63, 3, "MailReply", evidence: question);
            }

            CancelNoResponseTasks();

            void CancelNoResponseTasks()
            {
                int cancelled = _tasks.CancelAutomaticNoResponseTask(practice.Id, now);
                if (cancelled > 0)
                {
                    MailDiagnostics.Write(MailDebugArea.Aufgaben,
                        $"{cancelled} automatische Nachfrage(n) bei ausbleibender Antwort erledigen sich durch die Rückmeldung.{reference}");
                }
            }

            void SetStatus(string status, string next, DateTime? due = null)
            {
                practice.Status = status;
                practice.NaechsteAktion = next;
                practice.WiedervorlageAm = due.HasValue ? DateTextFormatter.FormatDate(due.Value) : "";
                result.IsSafeForAutomaticApply = true;
            }

            void Review(string description)
            {
                SetStatus("Antwort erhalten", "Antwort prüfen");
                Assign(PracticeTaskTypes.ReviewReply, "Antwort prüfen", description,
                    "Mail", now.Date, 57, 3, "MailReply");
            }

            void Assign(string type, string title, string description, string channel, DateTime? dueAt,
                int priority, int lane, string color, bool isFollowUp = false,
                string status = PracticeTaskStatus.Open, MailActionFinding? evidence = null)
            {
                string text = evidence == null ? description :
                    $"{description}\r\n\r\nAussage der Praxis: {evidence.Evidence}";
                if (type == PracticeTaskTypes.PhoneCallback && result.DetectedOfficeHours.Count > 0)
                {
                    text += "\r\n" + string.Join("\r\n", result.DetectedOfficeHours);
                }
                bool added = _tasks.AddIfNoOpenTask(new PracticeTask
                {
                    Id = $"{historyId}-{type}",
                    PracticeId = practice.Id,
                    PracticeName = practice.Name,
                    Type = type,
                    Title = title,
                    Description = text,
                    Channel = channel,
                    Status = status,
                    DueAt = dueAt,
                    CreatedAt = now,
                    PriorityBase = priority,
                    DisplayLane = lane,
                    ColorKey = color,
                    Source = Source,
                    IsFollowUp = isFollowUp,
                    CalendarExportEnabled = dueAt.HasValue,
                    Notes = string.IsNullOrWhiteSpace(result.Mail.Subject) ? "" : $"Mail: {result.Mail.Subject}"
                });
                result.AssignedTasks.Add(added ? title : $"{title} (bereits berücksichtigt)");
                string due = dueAt is { } date ? $", fällig am {date:dd.MM.yyyy}" : ", ohne Fälligkeit";
                MailDiagnostics.Write(MailDebugArea.Aufgaben,
                    (added ? $"Aufgabe angelegt – {title}, Status {status}, Kanal {channel}{due}."
                           : $"Aufgabe bereits berücksichtigt – {title}.") + reference);
            }
        }
    }
}
