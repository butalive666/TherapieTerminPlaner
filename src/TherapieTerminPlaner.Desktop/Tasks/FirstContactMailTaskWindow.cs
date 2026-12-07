using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace TherapieTerminPlaner
{
    /// <summary>Erstkontakt per Mail (FirstContactMailTaskForm).</summary>
    internal sealed class FirstContactMailTaskWindow : TaskWorkWindowBase
    {
        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly DataGrid lvTasks = Ui.DataGrid();
        private readonly TextBox txtSubjectPreview = new() { IsReadOnly = true };
        private readonly TextBox txtBodyPreview = Ui.MultiLineBox(readOnly: true);
        private readonly TextBlock lblSelectedPractice = Ui.Text(foreground: Ui.GrayText, wrap: false, ellipsis: true);
        private readonly Button btnPauseUnchecked = new() { MinWidth = 205 };
        private readonly Button btnSendMails = new() { MinWidth = 150, IsEnabled = false };

        private List<TaskRow> _rows = new();
        private MailTemplateSettings _templates = new();
        private string _ownName = "";
        private bool _isLoadingList;

        public FirstContactMailTaskWindow(string? initialTaskId = null) : base("Erstkontakt Mail", initialTaskId)
        {
            InitializeTaskUi();
            LoadData();
        }

        private void InitializeTaskUi()
        {
            lvTasks.Columns.Add(TaskRow.CheckColumn());
            lvTasks.Columns.Add(Ui.Column("Fällig", nameof(TaskRow.DueText), 82));
            lvTasks.Columns.Add(Ui.Column("Praxis / Arzt", nameof(TaskRow.PracticeName), 230));
            lvTasks.Columns.Add(Ui.Column("Typ", nameof(TaskRow.Typ), 170));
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

            Grid split = Ui.Grid("*", "620*,Auto,430*");
            split.Add(CreateTaskCard("Offene Erstkontakt-Mail-Aufgaben", Ui.Rgb(142, 182, 231), lvTasks, emphasized: true));
            split.Add(new GridSplitter { Width = TaskSectionGap, Background = Avalonia.Media.Brushes.Transparent }, 0, 1);
            split.Add(BuildPreviewPanel(), 0, 2);
            ContentPanel.Children.Add(split);
        }

        private Control BuildPreviewPanel()
        {
            Grid layout = Ui.Grid("30,26,34,26,*,112");
            txtBodyPreview.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            layout.Add(lblSelectedPractice);
            layout.Add(Ui.Text("Betreff"), 1);
            layout.Add(txtSubjectPreview, 2);
            layout.Add(Ui.Text("Mailtext"), 3);
            layout.Add(txtBodyPreview, 4);
            layout.Add(CreatePracticeTaskLinks(), 5);
            return CreateTaskCard("Vorlage für ausgewählte Aufgabe", Ui.Rgb(210, 214, 220), layout);
        }

        private void LoadData()
        {
            AppSettings settings = _settingsStore.Load();
            _templates = settings.Templates;
            _ownName = settings.Mail.DisplayName;
            Dictionary<string, PracticeEntry> practicesById = _practiceDataStore.LoadPractices()
                .ToDictionary(practice => practice.Id, StringComparer.OrdinalIgnoreCase);

            _isLoadingList = true;
            _rows = LoadTasksForWorkList(_taskStore, IsTaskActiveForWorkList)
                .Where(task => string.Equals(task.Type, PracticeTaskTypes.FirstContactMail, StringComparison.OrdinalIgnoreCase))
                .Select(task =>
                {
                    practicesById.TryGetValue(task.PracticeId, out PracticeEntry? practice);
                    return new TaskRow(task, practice);
                })
                .OrderByDescending(row => row.Task.PriorityComputed)
                .ThenBy(row => row.Task.DueAt ?? DateTime.MaxValue)
                .ThenBy(row => row.Practice?.Name ?? row.Task.PracticeName)
                .ToList();

            bool allWorkable = _rows.All(row => CanWorkOnTask(row.Task));
            foreach (TaskRow row in _rows)
            {
                row.CanCheck = allWorkable;
                row.IsChecked = CanWorkOnTask(row.Task);
                row.Highlight = !IsValidMail(row.Practice?.Email);
                row.CheckedChanged += (_, _) => UpdateSelectedCount();
            }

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
                txtSubjectPreview.Text = "";
                txtBodyPreview.Text = "";
                btnSendMails.IsEnabled = false;
                return;
            }

            lblSelectedPractice.Text = row.PracticeName;
            txtSubjectPreview.Text = ReplacePlaceholders(_templates.FirstContactSubject, row, _ownName);
            txtBodyPreview.Text = ReplacePlaceholders(_templates.FirstContactBody, row, _ownName);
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
            int pauseDays = Math.Clamp(settings.Workflow.PauseUncheckedFirstContactMailDays, 1, 365);
            DateTime pausedUntil = DateTime.Today.AddDays(pauseDays);
            foreach (TaskRow row in uncheckedRows)
            {
                row.Task.DueAt = pausedUntil;
                row.Task.Status = PracticeTaskStatus.Waiting;
                row.Task.Notes = AppendNote(row.Task.Notes, $"Pausiert bis {pausedUntil:dd.MM.yyyy}.");
                _taskStore.Save(row.Task);
            }

            if (showResultMessage)
            {
                await Dialogs.ShowAsync(this, $"{uncheckedRows.Count} abgewählte Aufgabe(n) wurden bis {pausedUntil:dd.MM.yyyy} pausiert.",
                    "Aufgaben pausiert");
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

            if (checkedRows.Any(row => !IsValidMail(row.Practice?.Email)))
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
                int pauseDays = Math.Clamp(settings.Workflow.PauseUncheckedFirstContactMailDays, 1, 365);
                DialogResult pauseDecision = await Dialogs.ShowAsync(this,
                    $"{uncheckedRows.Count} Aufgabe(n) sind abgewählt.\n\nSollen diese Aufgaben um {pauseDays} Tage pausiert werden?",
                    "Abgewählte Aufgaben pausieren?", DialogIcon.Question, DialogButtons.YesNoCancel);
                if (pauseDecision == DialogResult.Cancel || pauseDecision == DialogResult.None) return;
                if (pauseDecision == DialogResult.Yes) await PauseUncheckedTasksAsync(showResultMessage: false);
            }

            await SendTaskMailsAsync(settings.Mail, password, btnSendMails, checkedRows.Count,
                () => checkedRows.Select(row => CreateTaskMailItem(
                    settings.Mail, row.Task, row.Practice!, "Erstkontaktmail",
                    ReplacePlaceholders(_templates.FirstContactSubject, row, settings.Mail.DisplayName),
                    ReplacePlaceholders(_templates.FirstContactBody, row, settings.Mail.DisplayName),
                    sentAt => CompleteSentMail(row, settings, sentAt))).OfType<MailSendItem>().ToList(), LoadData);
        }

        private void CompleteSentMail(TaskRow row, AppSettings settings, DateTime sentAt)
        {
            int followUpDays = Math.Clamp(settings.Workflow.NoResponseFollowUpDays, 1, 365);
            DateTime followUpDate = sentAt.Date.AddDays(followUpDays);
            string sentDate = DateTextFormatter.FormatDate(sentAt);
            PracticeEntry practice = row.Practice!;
            if (string.IsNullOrWhiteSpace(practice.ErsteAnfrageAm)) practice.ErsteAnfrageAm = sentDate;
            practice.LetzteAnfrageAm = sentDate;
            practice.Status = "Angefragt";
            practice.HatAntwort = "Nein";
            practice.NaechsteAktion = "Nachfrage bei keiner Antwort prüfen";
            practice.WiedervorlageAm = DateTextFormatter.FormatDate(followUpDate);
            _practiceDataStore.SavePractices(new[] { practice });
            bool added = _taskStore.AddIfNoOpenTask(CreateNoResponseFollowUpTask(row, followUpDate));
            _taskStore.DeleteTask(row.Task.Id);
            MailDiagnostics.Write(MailDebugArea.Aufgaben,
                $"{practice.Name} – Erstkontakt abgeschlossen. " + (added
                    ? $"Nachfrage bei keiner Antwort angelegt, fällig am {followUpDate:dd.MM.yyyy}."
                    : "Nachfrage bei keiner Antwort bereits berücksichtigt."));
        }

        private static PracticeTask CreateNoResponseFollowUpTask(TaskRow row, DateTime dueDate) => new()
        {
            PracticeId = row.Task.PracticeId,
            PracticeName = row.PracticeName,
            Type = PracticeTaskTypes.FollowUpNoResponse,
            Title = "Nachfrage bei keiner Antwort",
            Description = "Nachfrage vorbereiten, falls auf die Erstkontaktmail keine Antwort eingegangen ist.",
            Status = PracticeTaskStatus.Open,
            Channel = "Mail",
            DueAt = dueDate,
            CreatedAt = DateTime.Now,
            PriorityBase = 52,
            DisplayLane = 5,
            ColorKey = "MailFollowUp",
            IsAutomated = true,
            IsFollowUp = true,
            Source = "Erstkontakt Mail",
            CalendarExportEnabled = true,
            DurationMinutes = 30,
            CalendarTitle = "Nachfrage Mail",
            CalendarDescription = row.PracticeName
        };

        private List<TaskRow> GetCheckedRows() => _rows.Where(row => row.IsChecked && CanWorkOnTask(row.Task)).ToList();
        private List<TaskRow> GetUncheckedRows() => _rows.Where(row => !row.IsChecked && CanWorkOnTask(row.Task)).ToList();

        internal static string AppendNote(string existingNotes, string note)
        {
            string stamp = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
            return string.IsNullOrWhiteSpace(existingNotes) ? $"{stamp}: {note}" : existingNotes.Trim() + "\r\n" + $"{stamp}: {note}";
        }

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

        internal static bool IsValidMail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email)) return false;
            string trimmed = email.Trim();
            return trimmed.Contains('@') && trimmed.Contains('.');
        }

        private static bool IsTaskActiveForWorkList(PracticeTask task)
        {
            if (!task.DueAt.HasValue) return true;
            if (string.Equals(task.Status, PracticeTaskStatus.Waiting, StringComparison.OrdinalIgnoreCase) &&
                task.DueAt.Value.Date > DateTime.Today)
            {
                return false;
            }

            return task.DueAt.Value.Date <= DateTime.Today ||
                   !string.Equals(task.Status, PracticeTaskStatus.Waiting, StringComparison.OrdinalIgnoreCase);
        }
    }
}
