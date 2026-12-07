namespace TherapieTerminPlaner
{
    public class PhoneCallbackTaskForm : GuidedTaskFormBase
    {
        private static readonly Color CallbackColor = Color.FromArgb(231, 126, 55);
        private const string GuideAction = "Leitfaden anzeigen";
        private const string ResetAction = "Zurücksetzen";
        private const string QuestionTopic = "Rückfragen";
        private const string AppointmentTopic = "Termin";
        private const string QuestionPrompt = "Ich habe dazu noch eine Frage. Passt es gerade, wenn ich sie stelle?";
        private const string Paragraph = "\r\n\r\n";
        private static readonly (string Title, string Prompt)[] Topics =
        [
            (QuestionTopic, QuestionPrompt),
            (AppointmentTopic, "Welche Termine können Sie mir anbieten? Anschließend Datum, Uhrzeit und Praxisstandort abgleichen."),
            ("Unterlagen", "Welche Unterlagen benötigen Sie? Bis wann und auf welchem Weg darf ich sie Ihnen schicken?"),
            ("Warteliste", "Ist eine Aufnahme auf die Warteliste möglich? Wann darf ich wieder nachfragen?"),
            ("Erreichbarkeit", "Unter welcher Nummer und zu welchen Zeiten kann ich Sie am besten erreichen?"),
            ("Eignung", "Passt mein Anliegen zu Ihrem Angebot? Welche Voraussetzungen gibt es für die Aufnahme?"),
            ("Rückmeldung", "Wer meldet sich als Nächstes, bis wann und auf welchem Weg?"),
        ];

        private readonly AppSettingsStore _settings = new();
        private readonly PracticeTaskStore _tasks = new();
        private readonly MailHistoryStore _history = new();
        private readonly Dictionary<string, CallbackDraft> _drafts = new(StringComparer.OrdinalIgnoreCase);
        private readonly DateTimePicker _date = new()
        {
            Dock = DockStyle.Fill, Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yy",
            MinDate = DateTime.Today, AccessibleName = "Datum für den Terminvorschlag"
        };
        private readonly ComboBox _period = new()
        {
            Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Tageszeit"
        };
        private readonly Button _addDate = new()
        {
            Text = "+", Dock = DockStyle.Fill, AccessibleName = "Terminvorschlag hinzufügen"
        };
        private CallbackDraft? _shownDraft;
        private string _questionTail = "";
        private string _reference = "";

        public PhoneCallbackTaskForm(string? initialTaskId = null)
            : base("Telefonischer Rückruf", CallbackColor, [PracticeTaskTypes.PhoneCallback],
                [.. Topics.Select(topic => topic.Title), ResetAction, "", "", "", GuideAction],
                showContactHistory: true, initialTaskId: initialTaskId, taskCardHeightPercent: 33f, actionRowHeight: 39)
        {
            foreach (Button button in ActionButtons)
            {
                if (button.Text == GuideAction)
                    button.Click += (_, _) => OpenGuide();
                else if (button.Text == ResetAction)
                    button.Click += (_, _) => ResetDraft();
                else
                    button.Click += (_, _) => ToggleTopic(button.Text);
            }
            _period.Items.AddRange(["Vormittags", "Nachmittags"]);
            AddTaskTile(ActionTiles, _date, 0, 2);
            AddTaskTile(ActionTiles, _period, 1, 2);
            AddTaskTile(ActionTiles, _addDate, 2, 2);
            _addDate.Click += (_, _) => AddAppointment();
            ActionEditor.AccessibleName = "Vorschau des Gesprächsleitfadens";
            CurrentTaskChanging += (_, _) => SaveQuestion();
            CurrentTaskChanged += (_, _) => ShowCurrentDraft();
            ShowCurrentDraft();
        }

        private void ShowCurrentDraft()
        {
            _reference = CurrentTask is { } task
                ? GuideReference(task, CurrentPractice is { } practice
                    ? _history.LoadForPractice(practice, includeLegacy: true)
                    : [], CurrentPractice?.Notizen)
                : "";
            ResetDatePicker();
        }

        private void ResetDatePicker()
        {
            _date.Value = DateTime.Today;
            _period.SelectedIndex = 0;
            ShowPreview();
        }

        private CallbackDraft GetDraft(PracticeTask task)
        {
            if (!_drafts.TryGetValue(task.Id, out CallbackDraft? draft))
            {
                draft = new CallbackDraft();
                _drafts.Add(task.Id, draft);
            }
            return draft;
        }

        private void ToggleTopic(string topic)
        {
            if (CurrentTask is not { } task || !CanWorkOnTask(task)) return;
            SaveQuestion();
            CallbackDraft draft = GetDraft(task);
            bool added = draft.Topics.Add(topic);
            if (!added) draft.Topics.Remove(topic);
            ShowPreview(focusQuestion: added && topic == QuestionTopic);
        }

        private void AddAppointment()
        {
            if (CurrentTask is not { } task || !CanWorkOnTask(task)) return;
            CallbackDraft draft = GetDraft(task);
            if (!draft.Topics.Contains(AppointmentTopic)) return;
            string slot = $"{_date.Value:dddd, dd.MM.yyyy} {_period.Text.ToLowerInvariant()}";
            if (draft.Appointments.Contains(slot, StringComparer.Ordinal)) return;
            SaveQuestion();
            draft.Appointments.Add(slot);
            ShowPreview();
        }

        private void ResetDraft()
        {
            if (CurrentTask is not { } task || !CanWorkOnTask(task)) return;
            _drafts.Remove(task.Id);
            ResetDatePicker();
        }

        private void SaveQuestion()
        {
            if (_shownDraft is not { } draft || !draft.Topics.Contains(QuestionTopic)) return;
            string marker = QuestionPrompt + Paragraph;
            string text = ActionEditor.Text;
            int start = text.IndexOf(marker, StringComparison.Ordinal);
            int end = text.Length - _questionTail.Length;
            if (start >= 0 && end >= start + marker.Length && text.EndsWith(_questionTail, StringComparison.Ordinal))
            {
                draft.Question = text[(start + marker.Length)..end];
            }
        }

        private void ShowPreview(bool focusQuestion = false)
        {
            ActionEditor.ReadOnly = true;
            _date.Visible = _period.Visible = _addDate.Visible = false;
            _shownDraft = null;
            _questionTail = "";
            if (CurrentTask is not { } task)
            {
                SelectActions();
                return;
            }
            CallbackDraft draft = GetDraft(task);
            _shownDraft = draft;
            bool canWork = CanWorkOnTask(task);
            _date.Visible = _period.Visible = _addDate.Visible = canWork && draft.Topics.Contains(AppointmentTopic);
            SelectActions(draft.Topics.ToArray());
            string notes = task.Notes.Trim();
            if (notes.StartsWith("Mail:", StringComparison.OrdinalIgnoreCase))
            {
                int nextLine = notes.IndexOf('\n');
                notes = nextLine < 0 ? "" : notes[(nextLine + 1)..].TrimStart();
            }
            string prefix = notes.Length == 0 ? "" : notes + Paragraph;
            string guide = BuildGuide(draft, "", _reference, out int questionStart);
            ActionEditor.Text = prefix + guide;
            if (questionStart >= 0)
            {
                ActionEditor.ReadOnly = !canWork;
                _questionTail = guide[(questionStart + draft.Question.Length)..];
            }
            ActionEditor.Select(focusQuestion && questionStart >= 0 ? prefix.Length + questionStart : 0, 0);
            if (focusQuestion) ActionEditor.Focus();
            ActionEditor.ScrollToCaret();
        }

        private static string BuildGuide(CallbackDraft draft, string displayName, string reference, out int questionStart)
        {
            string name = string.IsNullOrWhiteSpace(displayName) ? "[dein Name]" : displayName.Trim();
            questionStart = -1;
            List<string> paragraphs = [$"Guten Tag, mein Name ist {name}. {reference} Haben Sie gerade einen Moment?"];
            foreach ((string title, string prompt) in Topics)
            {
                if (!draft.Topics.Contains(title)) continue;
                string section = $"{title}\r\n{prompt}";
                if (title == QuestionTopic)
                {
                    section += Paragraph + draft.Question;
                    questionStart = string.Join(Paragraph, paragraphs).Length + Paragraph.Length + section.Length - draft.Question.Length;
                }
                if (title == AppointmentTopic && draft.Appointments.Count > 0)
                {
                    section += Paragraph + "Diese Termine kann ich anbieten:" + "\r\n" +
                        string.Join("\r\n", draft.Appointments.Select(slot => "• " + slot));
                }
                paragraphs.Add(section);
            }
            paragraphs.Add("Zum Abschluss die Vereinbarungen kurz wiederholen. Vielen Dank für Ihre Hilfe. Auf Wiederhören.");
            return string.Join(Paragraph, paragraphs);
        }

        private void OpenGuide()
        {
            if (CurrentTask is not { } task || !CanWorkOnTask(task)) return;
            if (CurrentPractice is not { } practice)
            {
                MessageBox.Show(this, "Für diese Aufgabe wurde keine Praxis gefunden.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                AppSettings settings = _settings.Load();
                MailHistoryEntry? source = _history.FindIncomingForTask(task, practice);
                List<MailHistoryEntry> mails = _history.LoadForPractice(practice, includeLegacy: true);
                List<MailHistoryEntry> inbound = mails.Where(entry => entry.Direction.Equals("Eingehend", StringComparison.OrdinalIgnoreCase)).ToList();
                AppointmentPhoneContact contact = AppointmentPhoneContact.Find(source, inbound, practice.Telefon);
                SaveQuestion();
                _reference = GuideReference(task, mails, practice.Notizen);
                string guide = BuildGuide(GetDraft(task), settings.Mail.DisplayName, _reference, out _);
                string savedNote = _tasks.LoadPhoneGuideNote(task.Id);
                using var outcomes = new PhoneCallbackOutcomeControl(CallbackColor, settings.Workflow.PhoneRetryDays);
                using var form = new PhoneGuideForm(Text, practice.Name, contact, guide, savedNote,
                    text => _tasks.SavePhoneGuideNote(task.Id, text), CallbackColor, outcomes,
                    note => _tasks.CompletePhoneCallback(task, PhoneCallbackWorkflow.Finish(
                        task, practice, source, outcomes.GetSelection(), settings.Workflow, note, DateTime.Now)));
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    _shownDraft = null;
                    _drafts.Remove(task.Id);
                    LoadData();
                }
                else
                {
                    ShowPreview();
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static string GuideReference(PracticeTask task, IEnumerable<MailHistoryEntry> mails, string? practiceNotes) =>
            task.Source == CallbackWaitWorkflow.ExpiredSource
                ? CallbackWaitWorkflow.GuideReference(task.CreatedAt)
                : PracticeContactHistory.CallbackReference(mails, practiceNotes, task.Notes);

        private sealed class CallbackDraft
        {
            internal HashSet<string> Topics { get; } = new(StringComparer.Ordinal);
            internal List<string> Appointments { get; } = [];
            internal string Question { get; set; } = "";
        }
    }
}
