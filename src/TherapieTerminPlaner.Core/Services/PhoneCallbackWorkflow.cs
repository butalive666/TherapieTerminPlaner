namespace TherapieTerminPlaner
{
    [Flags]
    internal enum PhoneCallbackOutcome
    {
        None = 0, Appointment = 1, Documents = 2, WaitingList = 4, Retry = 8, AwaitReply = 16, EndContact = 32
    }

    internal enum WaitingPeriodUnit { Days, Weeks, Months }

    internal sealed record PhoneCallbackWaitingPeriod(int Length, WaitingPeriodUnit Unit)
    {
        internal DateTime AddTo(DateTime date) => Unit switch
        {
            WaitingPeriodUnit.Months => date.AddMonths(Length),
            WaitingPeriodUnit.Weeks => date.AddDays(Length * 7),
            _ => date.AddDays(Length)
        };

        internal string ToDisplayText() => (Unit, Length) switch
        {
            (WaitingPeriodUnit.Months, 1) => "1 Monat",
            (WaitingPeriodUnit.Months, _) => $"{Length} Monate",
            (WaitingPeriodUnit.Weeks, 1) => "1 Woche",
            (WaitingPeriodUnit.Weeks, _) => $"{Length} Wochen",
            (_, 1) => "1 Tag",
            _ => $"{Length} Tage"
        };
    }

    internal sealed record PhoneCallbackSelection(
        PhoneCallbackOutcome Outcomes, DateTime Date, bool AwaitCall, bool Unsuitable, PhoneCallbackWaitingPeriod? WaitingPeriod);

    internal sealed record PhoneCallbackCompletion(
        IReadOnlyList<PracticeTask> FollowUps, string? Status, string NextAction, string Note, string? WaitingTime);

    internal static class PhoneCallbackWorkflow
    {
        private const string Source = "Telefonischer Rückruf";

        internal static PhoneCallbackCompletion Finish(PracticeTask original, PracticeEntry practice, MailHistoryEntry? source,
            PhoneCallbackSelection selection, WorkflowSettings settings, string note, DateTime now)
        {
            List<PracticeTask> followUps = [];
            List<string> summary = [];
            PhoneCallbackOutcome outcomes = selection.Outcomes;
            string? status = null;
            string? waitingTime = null;
            string nextAction = "Telefonat abgeschlossen";
            string writtenNote = note.Trim();

            PracticeTask CreateTask(string type, string title, string reason, string channel, DateTime? due,
                int priority, int lane, string color) => new()
            {
                PracticeId = original.PracticeId,
                PracticeName = practice.Name,
                Type = type,
                Title = title,
                Description = reason,
                Channel = channel,
                DueAt = due,
                CreatedAt = now,
                PriorityBase = priority,
                DisplayLane = lane,
                ColorKey = color,
                Source = Source,
                IsFollowUp = true,
                Notes = writtenNote
            };

            if (outcomes == PhoneCallbackOutcome.EndContact)
            {
                status = selection.Unsuitable ? "Ungeeignet" : "Absage";
                nextAction = "Kontakt abgeschlossen";
                summary.Add(status);
            }
            if (outcomes == PhoneCallbackOutcome.Retry)
            {
                DateTime retry = selection.Date.Date;
                if (retry < now.Date) throw new InvalidOperationException("Wähle ein gültiges Datum für den erneuten Anruf.");
                followUps.Add(CreateTask(PracticeTaskTypes.PhoneCallback, Source,
                    "Praxis nach dem Rückrufversuch erneut anrufen.", "Telefon", retry, 75, 4, "PhoneCallback"));
                summary.Add($"Erneut anrufen am {retry:dd.MM.yyyy}");
            }
            if (outcomes.HasFlag(PhoneCallbackOutcome.Appointment))
            {
                DateTime date = selection.Date;
                if (date.Date < now.Date) throw new InvalidOperationException("Wähle ein gültiges Termindatum.");
                PracticeTask task = CreateTask(PracticeTaskTypes.AttendAppointment, "Termin wahrnehmen",
                    "Der Termin wurde beim Rückruf vereinbart.", "Termin", date, 95, 1, "Appointment");
                task.CalendarExportEnabled = true;
                followUps.Add(task);
                status = "Termin möglich";
                summary.Add($"Termin am {date:dd.MM.yyyy 'um' HH:mm 'Uhr'}");
            }
            if (outcomes.HasFlag(PhoneCallbackOutcome.Documents))
            {
                PracticeTask task = CreateTask(PracticeTaskTypes.SendDocuments, "Unterlagen senden",
                    "Die Praxis hat beim Rückruf Unterlagen angefordert.", "Mail", now.Date, 82, 2, "Documents");
                if (source != null)
                {
                    task.Id = $"{source.Id}-{task.Type}";
                    task.Notes = string.IsNullOrWhiteSpace(source.Subject) ? "" : $"Mail: {source.Subject}";
                }
                followUps.Add(task);
                status ??= "Unterlagen nötig";
                summary.Add("Unterlagen angefordert");
            }
            if (outcomes.HasFlag(PhoneCallbackOutcome.WaitingList))
            {
                DateTime check = selection.WaitingPeriod?.AddTo(now.Date)
                    ?? now.Date.AddDays(Math.Clamp(settings.WaitingListFollowUpDays, 1, 365));
                if (selection.WaitingPeriod is { } period)
                {
                    waitingTime = "Wartezeit: " + period.ToDisplayText();
                }
                bool byMail = System.Net.Mail.MailAddress.TryCreate(practice.Email, out _);
                PracticeTask task = byMail
                    ? CreateTask(PracticeTaskTypes.FollowUpWaitingList, "Warteliste per Mail nachfassen",
                        "Warteliste telefonisch bestätigt. Per Mail nachfragen.", "Mail", check, 62, 5, "MailFollowUp")
                    : CreateTask(PracticeTaskTypes.PhoneCallback, "Warteliste telefonisch nachfragen",
                        "Warteliste telefonisch bestätigt. Erneut anrufen.", "Telefon", check, 70, 4, "PhoneCallback");
                task.IsAutomated = byMail;
                if (waitingTime != null) task.Description += "\r\n" + waitingTime;
                followUps.Add(task);
                status ??= "Warteliste";
                summary.Add(waitingTime is null ? $"Warteliste, Nachfrage am {check:dd.MM.yyyy}" :
                    $"Warteliste ({waitingTime}), Nachfrage am {check:dd.MM.yyyy}");
            }
            if (outcomes.HasFlag(PhoneCallbackOutcome.AwaitReply))
            {
                bool phone = selection.AwaitCall;
                string title = phone ? "Auf Rückruf warten" : "Auf Mailantwort warten";
                PracticeTask task = CreateTask(phone ? PracticeTaskTypes.AwaitPracticeCall : PracticeTaskTypes.AwaitPracticeMail,
                    title, $"Telefonisch vereinbart. {title}.", phone ? "Telefon" : "Mail", null, 0, 9, "MailReply");
                task.Status = PracticeTaskStatus.Waiting;
                if (writtenNote.Length > 0) task.Description += "\r\n\r\n" + writtenNote;
                followUps.Add(task);
                summary.Add(title);
            }

            string result = summary.Count > 0 ? string.Join(", ", summary) : nextAction;
            string prefix = outcomes == PhoneCallbackOutcome.Retry
                ? PracticeContactHistory.PhoneAttemptPrefix : PracticeContactHistory.PhoneNotePrefix;
            string contact = original.Type == PracticeTaskTypes.AwaitPracticeCall && outcomes != PhoneCallbackOutcome.Retry
                ? "Rückruf erhalten" : Source;
            string entry = $"{now:dd.MM.yyyy HH:mm}: {prefix} {contact}. {result}.";
            if (writtenNote.Length > 0) entry += "\r\n" + writtenNote;
            return new(followUps, status, nextAction, entry, waitingTime);
        }
    }
}
