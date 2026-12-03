namespace TherapieTerminPlaner
{
    public partial class AppointmentConfirmationTaskForm
    {
        private const string PhoneConfirmAction = "Bestätigen";
        private const string PhoneDeclineAction = "Absage";
        private const string PhoneQuestionAction = "Rückfrage";
        private const string PhoneContinueAction = "Zum Leitfaden";
        private readonly List<string> _phoneAlternatives = new();
        private readonly TextBox _phoneAlternativePreview = new()
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
            AccessibleName = "Ausgewählte Ausweichtermine"
        };
        private IReadOnlyList<MailHistoryEntry> _inboundHistory = [];
        private bool _phoneRescheduleSelected;

        private void ChoosePhoneQuestions()
        {
            using var form = new AppointmentPhoneQuestionsForm();
            if (ShowOverContactArea(form) == DialogResult.OK)
            {
                OpenPhoneGuide(ReplyMode.Question, form.Selection);
            }
        }

        private void OpenPhoneGuide(ReplyMode mode, AppointmentPhoneQuestions? questions = null)
        {
            if (_rows.Count == 0 || !rbConfirmByPhone.Checked || !CanWorkOnTask(_rows[_currentIndex].Task) ||
                (mode == ReplyMode.Reschedule && _phoneAlternatives.Count == 0))
            {
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];
            AppointmentPhoneContact contact = AppointmentPhoneContact.Find(_incomingMail, _inboundHistory, row.Practice?.Telefon);
            string title = mode switch
            {
                ReplyMode.Confirm => "Termin telefonisch bestätigen",
                ReplyMode.Reschedule => "Termin telefonisch verschieben",
                ReplyMode.Question => "Telefonische Rückfrage",
                _ => "Termin telefonisch absagen"
            };
            string guide = BuildPhoneGuide(mode, questions);
            string note = _taskStore.LoadPhoneGuideNote(row.Task.Id);
            using var form = new AppointmentPhoneGuideForm(title, GetPracticeName(row), contact, guide,
                note, text => _taskStore.SavePhoneGuideNote(row.Task.Id, text),
                mode == ReplyMode.Confirm, row.Task.CalendarExportedAt.HasValue,
                (calendar, text) => CompletePhoneGuideAsync(row, mode, questions, calendar, text));
            if (ShowTaskSideDialog(form, contactHistoryCard) == DialogResult.OK)
            {
                LoadData();
            }
        }

        private DialogResult ShowOverContactArea(Form form)
        {
            Rectangle area = Rectangle.Union(replyLayout.RectangleToScreen(replyLayout.ClientRectangle),
                _contactHistory.RectangleToScreen(_contactHistory.ClientRectangle));
            Rectangle work = Screen.FromControl(this).WorkingArea;
            form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, work.Width), Math.Min(form.MinimumSize.Height, work.Height));
            int width = Math.Clamp(area.Width, form.MinimumSize.Width, work.Width);
            int height = Math.Clamp(Math.Max(area.Height, form.Height), form.MinimumSize.Height, work.Height);
            form.StartPosition = FormStartPosition.Manual;
            form.Bounds = new Rectangle(Math.Clamp(area.Right - width, work.Left, work.Right - width),
                Math.Clamp(area.Top - 32, work.Top, work.Bottom - height), width, height);
            return form.ShowDialog(this);
        }

        private string BuildPhoneGuide(ReplyMode mode, AppointmentPhoneQuestions? questions)
        {
            MailSettings settings = _settingsStore.Load().Mail;
            string ownName = string.IsNullOrWhiteSpace(settings.DisplayName) ? "[dein Name]" : settings.DisplayName;
            string offered = dtpAppointment.Value.ToString("dd.MM.yyyy 'um' HH:mm 'Uhr'");
            string opening = $"Guten Tag, mein Name ist {ownName}. Ich rufe wegen Ihres Terminangebots am {offered} an.";
            string purpose = mode switch
            {
                ReplyMode.Confirm => "Den vorgeschlagenen Termin möchte ich gerne bestätigen.\r\n\r\n" +
                    "Datum, Uhrzeit und Praxisstandort noch einmal gemeinsam abgleichen. Nachfragen, ob Unterlagen mitzubringen sind.",
                ReplyMode.Decline => "Leider kann ich den vorgeschlagenen Termin nicht wahrnehmen und möchte ihn absagen.\r\n\r\n" +
                    "Kurz rückfragen, ob die Absage eingetragen ist.",
                ReplyMode.Reschedule => "Den vorgeschlagenen Termin kann ich leider nicht wahrnehmen. Ist ein Ausweichtermin möglich?\r\n\r\n" +
                    "Diese Termine kann ich anbieten:\r\n" + string.Join("\r\n", _phoneAlternatives.Select(date => "• " + date)) +
                    "\r\n\r\nVereinbarte Rückmeldung oder einen neuen Terminvorschlag in der Gesprächsnotiz festhalten.",
                _ => BuildPhoneQuestionGuide(questions, settings.EmailAddress)
            };
            return opening + "\r\n\r\n" + purpose + "\r\n\r\nVielen Dank für Ihre Hilfe. Auf Wiederhören.";
        }

        private static string BuildPhoneQuestionGuide(AppointmentPhoneQuestions? questions, string ownEmail)
        {
            List<string> steps =
            [
                "Bevor ich mich zum Termin festlege, würde ich gern noch etwas klären. Haben Sie gerade einen Moment dafür?"
            ];
            if (questions is { Questions.Count: > 0 })
            {
                steps.Add("Meine erste Frage wäre: " + questions.Questions[0]);
                foreach (string question in questions.Questions.Skip(1))
                {
                    steps.Add("Darf ich noch etwas fragen? " + question);
                }
            }
            if (questions?.RequestCall == true)
            {
                steps.Add("Wenn wir das gerade nicht klären können: Könnten Sie mich bitte zurückrufen? " +
                    "Meine Telefonnummer ist [deine Telefonnummer].");
            }
            if (questions?.RequestMail == true)
            {
                string transition = questions.RequestCall ? "Wenn eine schriftliche Rückmeldung einfacher ist" :
                    "Wenn es für Sie einfacher ist, mir die Informationen schriftlich zu geben";
                string address = string.IsNullOrWhiteSpace(ownEmail) ? "[deine E-Mail-Adresse]" : ownEmail;
                steps.Add($"{transition}: Könnten Sie mir bitte per Mail an {address} antworten?");
            }
            steps.Add("Zum Abschluss die Vereinbarung kurz wiederholen. Wenn ein Rückruf oder eine Mail vereinbart wurde, " +
                "nachfragen, wann ich mit einer Rückmeldung rechnen kann.");
            return string.Join("\r\n\r\n", steps);
        }

        private async Task CompletePhoneGuideAsync(TaskPracticeRow row, ReplyMode mode, AppointmentPhoneQuestions? questions,
            bool calendar, string guideNote)
        {
            if (row.Practice == null && !string.IsNullOrWhiteSpace(guideNote))
            {
                throw new InvalidOperationException("Die Gesprächsnotiz bleibt in dieser Aufgabe gespeichert. Die zugehörige Praxis fehlt.");
            }

            if (mode == ReplyMode.Confirm)
            {
                if (calendar && !row.Task.CalendarExportedAt.HasValue)
                {
                    MailSettings settings = _settingsStore.Load().Mail;
                    using var message = CreateCalendarMessage(settings, row, dtpAppointment.Value);
                    string password = MailService.GetConfiguredSmtpPassword(settings);
                    await _mailService.SendMessageAsync(settings, password, message);
                    row.Task.CalendarExportedAt = DateTime.Now;
                    _taskStore.Save(row.Task);
                    _mailHistoryStore.RecordSentMail(null, message, "Kalenderexport", DateTime.Now);
                }

                CreateOrUpdateAppointmentTask(row);
                SavePracticeAppointmentState(row, guideNote);
            }
            else
            {
                SavePhoneAlternative(row, mode, questions, guideNote);
            }

            CompleteCurrentConfirmationTask(row);
        }

        private void SavePhoneAlternative(TaskPracticeRow row, ReplyMode mode, AppointmentPhoneQuestions? questions, string guideNote)
        {
            string questionsText = questions == null ? "" : string.Join("\r\n", questions.Questions);
            const string source = "Telefonat zum Terminangebot";
            DateTime now = DateTime.Now;
            if (questions?.RequestCall == true)
            {
                AddWaitingTask(row, PracticeTaskTypes.AwaitPracticeCall, "Die Praxis wurde um einen Rückruf gebeten.",
                    source, now, questionsText);
            }
            if (questions?.RequestMail == true)
            {
                AddWaitingTask(row, PracticeTaskTypes.AwaitPracticeMail, "Die Praxis wurde um eine Antwort per Mail gebeten.",
                    source, now, questionsText);
            }

            if (row.Practice == null) return;
            (string next, string note) = mode switch
            {
                ReplyMode.Reschedule => ("Rückmeldung zum Ausweichtermin abwarten",
                    "Telefonisch um einen Ausweichtermin gebeten.\r\n" + string.Join("\r\n", _phoneAlternatives)),
                ReplyMode.Question => (questions switch
                {
                    { RequestCall: true, RequestMail: true } => "Auf Rückruf oder Mailantwort warten",
                    { RequestCall: true } => "Auf Rückruf warten",
                    { RequestMail: true } => "Auf Mailantwort warten",
                    _ => "Telefonische Rückfrage gestellt"
                }, "Rückfrage zum Terminangebot gestellt." +
                    (questions?.RequestCall == true ? "\r\nUm Rückruf gebeten." : "") +
                    (questions?.RequestMail == true ? "\r\nUm Antwort per Mail gebeten." : "") +
                    (questionsText.Length > 0 ? "\r\n" + questionsText : "")),
                _ => ("Terminangebot abgesagt", "Den angebotenen Termin telefonisch abgesagt.")
            };
            if (!GetOpenPracticeTasks(row.Task.PracticeId).Any(task => task.Type == PracticeTaskTypes.AttendAppointment))
            {
                row.Practice.NaechsteAktion = next;
                if (mode != ReplyMode.Question && row.Practice.Status == "Termin möglich") row.Practice.Status = "Antwort erhalten";
            }
            string written = CombinePhoneNotes(guideNote);
            SavePracticeNote(row.Practice, "Telefonnotiz: " + note.TrimEnd() +
                (written.Length > 0 ? "\r\n" + written : ""));
        }

        private string GetWrittenPhoneNotes()
        {
            string editor = txtTopEditor.Text.ReplaceLineEndings("\r\n");
            return editor.StartsWith(_prefilledPhoneNotes, StringComparison.Ordinal)
                ? editor[_prefilledPhoneNotes.Length..].Trim() : editor.Trim();
        }

        private string CombinePhoneNotes(string guideNote) =>
            string.Join("\r\n\r\n", new[] { GetWrittenPhoneNotes(), guideNote.Trim() }
                .Where(note => note.Length > 0).Distinct(StringComparer.Ordinal));
    }
}
