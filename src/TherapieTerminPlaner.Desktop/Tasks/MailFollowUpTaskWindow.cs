using Avalonia;
using Avalonia.Controls;

namespace TherapieTerminPlaner
{
    /// <summary>Nachfass-Mails bei keiner Antwort, Warteliste und erneuter Kontaktaufnahme (MailFollowUpTaskForm).</summary>
    internal sealed class MailFollowUpTaskWindow : TaskWorkWindowBase
    {
        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly DataGrid lvTasks = Ui.DataGrid();
        private readonly TextBox txtSubjectPreview = new() { IsReadOnly = true };
        private readonly TextBox txtBodyPreview = Ui.MultiLineBox(readOnly: true);
        private readonly TextBlock lblTaskReason = Ui.Text(foreground: Ui.GrayText, ellipsis: true);
        private readonly TextBlock lblSelectedPractice = Ui.Text(foreground: Ui.GrayText, wrap: false, ellipsis: true);
        private readonly Button btnPauseUnchecked = new() { MinWidth = 205 };
        private readonly Button btnSendMails = new() { MinWidth = 150, IsEnabled = false };

        private List<TaskRow> _rows = new();
        private MailTemplateSettings _templates = new();
        private string _ownName = "";
        private bool _isLoadingList;

        public MailFollowUpTaskWindow(string? initialTaskId = null) : base("Mail-Nachfassen", initialTaskId)
        {
            lvTasks.Columns.Add(TaskRow.CheckColumn());
            lvTasks.Columns.Add(Ui.Column("Fällig", nameof(TaskRow.DueText), 82));
            lvTasks.Columns.Add(Ui.Column("Status", nameof(TaskRow.Extra2), 95));
            lvTasks.Columns.Add(Ui.Column("Grund", nameof(TaskRow.Extra1), 155));
            lvTasks.Columns.Add(Ui.Column("Praxis / Arzt", nameof(TaskRow.PracticeName), 230));
            lvTasks.Columns.Add(Ui.Column("Ort", nameof(TaskRow.Location), 130));
            lvTasks.Columns.Add(Ui.Column("E-Mail", nameof(TaskRow.Email), 220));
            lvTasks.Columns.Add(Ui.Column("Quelle", nameof(TaskRow.Source), 110));
            lvTasks.Columns.Add(Ui.Column("Prio", nameof(TaskRow.Priority), 55));
            lvTasks.CanUserSortColumns = false;
            lvTasks.SelectionChanged += (_, _) => UpdatePreview(lvTasks.SelectedItem as TaskRow);
            TaskRow.EnableHighlight(lvTasks, Ui.Rgb(255, 247, 230));

            btnPauseUnchecked.Click += async (_, _) => await PauseUncheckedTasksAsync(showResultMessage: true);
            btnSendMails.Click += async (_, _) => await SendSelectedMailsAsync();
            AddBottomActionButton(btnPauseUnchecked);
            AddBottomActionButton(btnSendMails);
            UpdateActionButtonTexts(0, 0);

            Grid preview = Ui.Grid("30,38,26,34,26,*,112");
            txtBodyPreview.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            preview.Add(lblSelectedPractice);
            preview.Add(lblTaskReason, 1);
            preview.Add(Ui.Text("Betreff"), 2);
            preview.Add(txtSubjectPreview, 3);
            preview.Add(Ui.Text("Mailtext"), 4);
            preview.Add(txtBodyPreview, 5);
            preview.Add(CreatePracticeTaskLinks(), 6);

            Grid split = Ui.Grid("*", "620*,Auto,430*");
            split.Add(CreateTaskCard("Mail-Nachfass-Aufgaben", Ui.Rgb(79, 119, 196), lvTasks, emphasized: true));
            split.Add(new GridSplitter { Width = TaskSectionGap, Background = Avalonia.Media.Brushes.Transparent }, 0, 1);
            split.Add(CreateTaskCard("Vorlage für ausgewählte Nachfass-Mail", Ui.Rgb(210, 214, 220), preview), 0, 2);
            ContentPanel.Children.Add(split);
            LoadData();
        }

        private void LoadData()
        {
            AppSettings settings = _settingsStore.Load();
            _templates = settings.Templates;
            _ownName = settings.Mail.DisplayName;
            Dictionary<string, PracticeEntry> practicesById = _practiceDataStore.LoadPractices()
                .ToDictionary(practice => practice.Id, StringComparer.OrdinalIgnoreCase);

            _isLoadingList = true;
            DateTime today = DateTime.Today;
            _rows = LoadTasksForWorkList(_taskStore,
                    task => task.Status != PracticeTaskStatus.Waiting || task.IsActionableOn(today))
                .Where(IsFollowUpTask)
                .Select(task =>
                {
                    practicesById.TryGetValue(task.PracticeId, out PracticeEntry? practice);
                    bool canCheck = task.IsActionableOn(today);
                    return new TaskRow(task, practice)
                    {
                        Extra1 = GetFollowUpKind(task),
                        Extra2 = canCheck ? "Fällig" : task.Status == PracticeTaskStatus.Waiting ? "Pausiert" : "Geplant",
                        CanCheck = canCheck,
                        IsChecked = canCheck,
                        Highlight = canCheck && !FirstContactMailTaskWindow.IsValidMail(practice?.Email)
                    };
                })
                .OrderByDescending(row => row.CanCheck)
                .ThenByDescending(row => row.Task.PriorityComputed)
                .ThenBy(row => row.Task.DueAt ?? DateTime.MaxValue)
                .ThenBy(row => row.Practice?.Name ?? row.Task.PracticeName)
                .ToList();

            foreach (TaskRow row in _rows)
                row.CheckedChanged += (_, _) => UpdateSelectedCount();

            lvTasks.ItemsSource = _rows;
            _isLoadingList = false;
            if (_rows.Count > 0) lvTasks.SelectedItem = _rows[0];
            else UpdatePreview(null);
            UpdateSelectedCount();
        }

        private void UpdatePreview(TaskRow? row)
        {
            ShowPracticeTasks(row?.Task);
            if (row == null)
            {
                lblSelectedPractice.Text = "Keine Aufgabe ausgewählt.";
                lblTaskReason.Text = "";
                txtSubjectPreview.Text = "";
                txtBodyPreview.Text = "";
                btnSendMails.IsEnabled = false;
                return;
            }

            lblSelectedPractice.Text = row.PracticeName;
            lblTaskReason.Text = string.IsNullOrWhiteSpace(row.Task.Description) ? GetFollowUpKind(row.Task) : row.Task.Description;
            txtSubjectPreview.Text = ReplacePlaceholders(GetSubjectTemplate(row.Task), row, _ownName);
            txtBodyPreview.Text = ReplacePlaceholders(GetBodyTemplate(row.Task), row, _ownName);
            btnSendMails.IsEnabled = GetCheckedRows().Any();
        }

        private void UpdateSelectedCount()
        {
            if (_isLoadingList) return;
            int selectedCount = GetCheckedRows().Count;
            int uncheckedCount = GetUncheckedRows().Count;
            UpdateActionButtonTexts(selectedCount, uncheckedCount);
            btnSendMails.IsEnabled = selectedCount > 0;
            btnPauseUnchecked.IsEnabled = uncheckedCount > 0;
        }

        private void UpdateActionButtonTexts(int selectedCount, int uncheckedCount)
        {
            btnPauseUnchecked.Content = $"Abgewählte pausieren ({uncheckedCount})";
            btnSendMails.Content = $"Mails senden ({selectedCount})";
        }

        private async Task<bool> PauseUncheckedTasksAsync(bool showResultMessage)
        {
            List<TaskRow> uncheckedRows = GetUncheckedRows();
            if (uncheckedRows.Count == 0)
            {
                if (showResultMessage) await Dialogs.ShowAsync(this, "Es sind keine Aufgaben abgewählt.", "Nichts zu pausieren");
                return false;
            }

            AppSettings settings = _settingsStore.Load();
            int pauseDays = Math.Clamp(settings.Workflow.PauseUncheckedMailFollowUpDays, 1, 365);
            DateTime pausedUntil = DateTime.Today.AddDays(pauseDays);
            foreach (TaskRow row in uncheckedRows)
            {
                row.Task.DueAt = pausedUntil;
                row.Task.Status = PracticeTaskStatus.Waiting;
                row.Task.Notes = FirstContactMailTaskWindow.AppendNote(row.Task.Notes, $"Nachfass-Mail pausiert bis {pausedUntil:dd.MM.yyyy}.");
                _taskStore.Save(row.Task);
            }

            if (showResultMessage)
            {
                await Dialogs.ShowAsync(this,
                    $"{uncheckedRows.Count} abgewählte Nachfass-Aufgabe(n) wurden bis {pausedUntil:dd.MM.yyyy} pausiert.", "Aufgaben pausiert");
            }

            LoadData();
            return true;
        }

        private async Task SendSelectedMailsAsync()
        {
            List<TaskRow> checkedRows = GetCheckedRows();
            if (checkedRows.Count == 0)
            {
                await Dialogs.ShowAsync(this, "Bitte wähle mindestens eine Aufgabe aus.", "Keine Auswahl");
                return;
            }

            if (checkedRows.Any(row => !FirstContactMailTaskWindow.IsValidMail(row.Practice?.Email)))
            {
                await Dialogs.ShowAsync(this,
                    "Mindestens eine ausgewählte Aufgabe hat keine gültige E-Mail-Adresse. Bitte wähle diese Aufgabe ab oder korrigiere die Rohdaten.",
                    "E-Mail-Adresse prüfen", DialogIcon.Warning);
                return;
            }

            AppSettings settings = _settingsStore.Load();
            string? password = await ConfirmTaskMailSendAsync(settings.Mail, checkedRows.Count);
            if (password == null) return;

            List<TaskRow> uncheckedRows = GetUncheckedRows();
            if (uncheckedRows.Count > 0)
            {
                int pauseDays = Math.Clamp(settings.Workflow.PauseUncheckedMailFollowUpDays, 1, 365);
                DialogResult pauseDecision = await Dialogs.ShowAsync(this,
                    $"{uncheckedRows.Count} Aufgabe(n) sind abgewählt.\n\nSollen diese Nachfass-Aufgaben um {pauseDays} Tage pausiert werden?",
                    "Abgewählte Aufgaben pausieren?", DialogIcon.Question, DialogButtons.YesNoCancel);
                if (pauseDecision is DialogResult.Cancel or DialogResult.None) return;
                if (pauseDecision == DialogResult.Yes) await PauseUncheckedTasksAsync(showResultMessage: false);
            }

            await SendTaskMailsAsync(settings.Mail, password, btnSendMails, checkedRows.Count,
                () => checkedRows.Select(row => CreateTaskMailItem(
                    settings.Mail, row.Task, row.Practice!,
                    row.Task.Type == PracticeTaskTypes.Recontact ? "Erneute Kontaktaufnahme" :
                        IsWaitingListFollowUp(row.Task) ? "Nachfrage wegen Warteliste" : "Nachfrage bei keiner Antwort",
                    ReplacePlaceholders(GetSubjectTemplate(row.Task), row, settings.Mail.DisplayName),
                    ReplacePlaceholders(GetBodyTemplate(row.Task), row, settings.Mail.DisplayName),
                    sentAt => ContinueSentFollowUp(row, settings, sentAt))).OfType<MailSendItem>().ToList(), LoadData);
        }

        private void ContinueSentFollowUp(TaskRow row, AppSettings settings, DateTime sentAt)
        {
            DateTime nextDueDate = sentAt.Date.AddDays(GetNextDelayDays(row.Task, settings));
            PracticeEntry practice = row.Practice!;
            practice.LetzteAnfrageAm = DateTextFormatter.FormatDate(sentAt);
            practice.NaechsteAktion = "Nachfassen prüfen";
            practice.WiedervorlageAm = DateTextFormatter.FormatDate(nextDueDate);
            if (IsWaitingListFollowUp(row.Task))
            {
                practice.Status = "Warteliste";
            }
            else if (row.Task.Type == PracticeTaskTypes.Recontact)
            {
                practice.Status = "Angefragt";
                practice.HatAntwort = "Nein";
                if (_taskStore.HasOpenTask(practice.Id, PracticeTaskTypes.FollowUpNoResponse))
                {
                    _practiceDataStore.SavePractices(new[] { practice });
                    row.Task.Status = PracticeTaskStatus.Done;
                    row.Task.CompletedAt = sentAt;
                    _taskStore.Save(row.Task);
                    MailDiagnostics.Write(MailDebugArea.Aufgaben,
                        $"{practice.Name} – Wiedervorlage abgeschlossen, eine Nachfrage bei keiner Antwort ist bereits offen.");
                    return;
                }

                row.Task.Type = PracticeTaskTypes.FollowUpNoResponse;
                row.Task.Title = "Nachfrage bei keiner Antwort";
                row.Task.Description = "Nachfragen, falls auf die erneute Kontaktaufnahme keine Antwort kommt.";
                row.Task.IsAutomated = true;
                row.Task.CalendarTitle = row.Task.Title;
                row.Task.CalendarDescription = row.Task.Description;
            }
            else if (string.IsNullOrWhiteSpace(practice.Status) || practice.Status.Equals("Neu", StringComparison.OrdinalIgnoreCase))
            {
                practice.Status = "Angefragt";
            }

            _practiceDataStore.SavePractices(new[] { practice });
            row.Task.DueAt = nextDueDate;
            row.Task.Status = PracticeTaskStatus.Open;
            row.Task.Notes = FirstContactMailTaskWindow.AppendNote(row.Task.Notes,
                $"Nachfass-Mail versendet. Nächster Nachfasszeitpunkt: {nextDueDate:dd.MM.yyyy}.");
            _taskStore.Save(row.Task);
            MailDiagnostics.Write(MailDebugArea.Aufgaben, $"{practice.Name} – {row.Task.Title}, nächste Wiedervorlage am {nextDueDate:dd.MM.yyyy}.");
        }

        private static bool IsWaitingListFollowUp(PracticeTask task) =>
            string.Equals(task.Type, PracticeTaskTypes.FollowUpWaitingList, StringComparison.OrdinalIgnoreCase);

        private static int GetNextDelayDays(PracticeTask task, AppSettings settings) => IsWaitingListFollowUp(task)
            ? Math.Clamp(settings.Workflow.WaitingListFollowUpDays, 1, 365)
            : Math.Clamp(settings.Workflow.NoResponseFollowUpDays, 1, 365);

        private string GetSubjectTemplate(PracticeTask task)
        {
            if (task.Type == PracticeTaskTypes.Recontact) return "Erneute Anfrage für ein Erstgespräch";
            return IsWaitingListFollowUp(task) ? _templates.WaitingListFollowUpSubject : _templates.NoResponseFollowUpSubject;
        }

        private string GetBodyTemplate(PracticeTask task)
        {
            if (task.Type == PracticeTaskTypes.Recontact)
            {
                return "Guten Tag,\r\n\r\nvielen Dank für Ihre frühere Rückmeldung. Wie besprochen melde ich mich erneut. " +
                       "Können Sie mir sagen, ob inzwischen ein Erstgespräch möglich ist?\r\n\r\nMit freundlichen Grüßen\r\n" +
                       MailTemplateService.OwnNamePlaceholder;
            }

            return IsWaitingListFollowUp(task) ? _templates.WaitingListFollowUpBody : _templates.NoResponseFollowUpBody;
        }

        private static bool IsFollowUpTask(PracticeTask task) =>
            string.Equals(task.Type, PracticeTaskTypes.FollowUpNoResponse, StringComparison.OrdinalIgnoreCase) ||
            IsWaitingListFollowUp(task) || task.Type == PracticeTaskTypes.Recontact;

        private static string GetFollowUpKind(PracticeTask task)
        {
            if (task.Type == PracticeTaskTypes.Recontact) return "Erneute Anfrage";
            return IsWaitingListFollowUp(task) ? "Warteliste" : "Keine Antwort";
        }

        private List<TaskRow> GetCheckedRows() => _rows.Where(row => row.IsChecked && row.Task.IsActionableOn(DateTime.Today)).ToList();
        private List<TaskRow> GetUncheckedRows() => _rows.Where(row => !row.IsChecked && row.Task.IsActionableOn(DateTime.Today)).ToList();

        private static string ReplacePlaceholders(string template, TaskRow row, string ownName)
        {
            PracticeEntry? practice = row.Practice;
            string text = (template ?? "")
                .Replace("{PraxisName}", row.PracticeName)
                .Replace("{Typ}", practice?.Typ ?? "")
                .Replace("{Ort}", practice?.Ort ?? "")
                .Replace("{PLZ}", practice?.PLZ ?? "")
                .Replace("{Email}", practice?.Email ?? "")
                .Replace("{ErsteAnfrageAm}", practice?.ErsteAnfrageAm ?? "")
                .Replace("{LetzteAnfrageAm}", practice?.LetzteAnfrageAm ?? "")
                .Replace("{LetzteAntwortAm}", practice?.LetzteAntwortAm ?? "")
                .Replace("{WartezeitOderTermin}", practice?.WartezeitOderTermin ?? "")
                .Replace("{Wartezeit}", (practice?.WartezeitOderTermin ?? "").Contains("Wartezeit", StringComparison.OrdinalIgnoreCase)
                    ? practice!.WartezeitOderTermin : "")
                .Replace("{Termin}", row.Task.DueAt?.ToString("dd.MM.yyyy HH:mm") ?? DateTime.Today.ToString("dd.MM.yyyy"))
                .Replace("{NaechsteAktion}", practice?.NaechsteAktion ?? "")
                .Replace("{WiedervorlageAm}", practice?.WiedervorlageAm ?? "");
            return MailTemplateService.ReplaceOwnName(text, ownName);
        }
    }
}
