namespace TherapieTerminPlaner
{
    public class MailFollowUpTaskForm : TaskWorkFormBase
    {
        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly AppSettingsStore _settingsStore = new();

        private ListView lvTasks = null!;
        private TextBox txtSubjectPreview = null!;
        private TextBox txtBodyPreview = null!;
        private Label lblSelectedPractice = null!;
        private Label lblTaskReason = null!;
        private Button btnPauseUnchecked = null!;
        private Button btnSendMails = null!;

        private List<TaskPracticeRow> _rows = new();
        private MailTemplateSettings _templates = new();
        private string _ownName = "";
        private bool _isLoadingList;

        public MailFollowUpTaskForm(string? initialTaskId = null)
            : base("Mail-Nachfassen", initialTaskId)
        {
            InitializeTaskUi();
            LoadData();
        }

        private void InitializeTaskUi()
        {
            SplitContainer split = new()
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterWidth = TaskSectionGap
            };

            lvTasks = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                CheckBoxes = true,
                ShowItemToolTips = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };

            CreateBottomButtons();

            lvTasks.Columns.Add("Fällig", 82);
            lvTasks.Columns.Add("Status", 85);
            lvTasks.Columns.Add("Grund", 125);
            lvTasks.Columns.Add("Praxis / Arzt", 230);
            lvTasks.Columns.Add("Ort", 130);
            lvTasks.Columns.Add("E-Mail", 220);
            lvTasks.Columns.Add("Quelle", 110);
            lvTasks.Columns.Add("Prio", 55);
            lvTasks.SelectedIndexChanged += (_, _) => UpdatePreviewFromSelection();
            lvTasks.ItemCheck += (_, e) =>
            {
                if (!_isLoadingList &&
                    lvTasks.Items[e.Index].Tag is TaskPracticeRow row &&
                    !row.Task.IsActionableOn(DateTime.Today))
                {
                    e.NewValue = e.CurrentValue;
                }
            };
            lvTasks.ItemChecked += (_, _) => UpdateSelectedCount();

            split.Panel1.Controls.Add(CreateTaskCard(
                "Mail-Nachfass-Aufgaben",
                Color.FromArgb(79, 119, 196),
                lvTasks,
                emphasized: true));
            split.Panel2.Controls.Add(BuildPreviewPanel());
            split.SizeChanged += (_, _) =>
            {
                if (split.Width <= 0)
                {
                    return;
                }

                int minDistance = Math.Min(420, Math.Max(240, split.Width / 3));
                int maxDistance = split.Width - Math.Min(330, Math.Max(240, split.Width / 3));

                if (maxDistance < minDistance)
                {
                    return;
                }

                try
                {
                    split.SplitterDistance = Math.Clamp(620, minDistance, maxDistance);
                }
                catch (InvalidOperationException)
                {
                }
            };

            ContentPanel.Controls.Add(split);
        }

        private Control BuildPreviewPanel()
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 112));

            lblSelectedPractice = new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = SystemColors.GrayText
            };

            lblTaskReason = new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                AutoEllipsis = true
            };

            txtSubjectPreview = new TextBox { Dock = DockStyle.Fill, Margin = Padding.Empty, ReadOnly = true };
            txtBodyPreview = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, TaskSectionGap),
                ReadOnly = true,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true
            };

            layout.Controls.Add(lblSelectedPractice, 0, 0);
            layout.Controls.Add(lblTaskReason, 0, 1);
            layout.Controls.Add(CreateSectionLabel("Betreff"), 0, 2);
            layout.Controls.Add(txtSubjectPreview, 0, 3);
            layout.Controls.Add(CreateSectionLabel("Mailtext"), 0, 4);
            layout.Controls.Add(txtBodyPreview, 0, 5);
            layout.Controls.Add(CreatePracticeTaskLinks(), 0, 6);

            return CreateTaskCard(
                "Vorlage für ausgewählte Nachfass-Mail",
                Color.FromArgb(210, 214, 220),
                layout);
        }

        private void CreateBottomButtons()
        {
            btnPauseUnchecked = new Button
            {
                Width = 205
            };
            btnPauseUnchecked.Click += (_, _) => PauseUncheckedTasks(showResultMessage: true);

            btnSendMails = new Button
            {
                Width = 150,
                Enabled = false
            };
            btnSendMails.Click += async (_, _) => await SendSelectedMailsAsync();

            AddBottomActionButton(btnPauseUnchecked);
            AddBottomActionButton(btnSendMails);
            UpdateActionButtonTexts(0, 0);
        }

        private static Label CreateSectionLabel(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private void LoadData()
        {
            AppSettings settings = _settingsStore.Load();
            _templates = settings.Templates;
            _ownName = settings.Mail.DisplayName;
            Dictionary<string, PracticeEntry> practicesById = _practiceDataStore
                .LoadPractices()
                .ToDictionary(practice => practice.Id, StringComparer.OrdinalIgnoreCase);

            DateTime today = DateTime.Today;
            _rows = LoadTasksForWorkList(_taskStore,
                    task => task.Status != PracticeTaskStatus.Waiting || task.IsActionableOn(today))
                .Where(IsFollowUpTask)
                .Select(task =>
                {
                    practicesById.TryGetValue(task.PracticeId, out PracticeEntry? practice);
                    return new TaskPracticeRow(task, practice);
                })
                .OrderByDescending(row => row.Task.IsActionableOn(today))
                .ThenByDescending(row => row.Task.PriorityComputed)
                .ThenBy(row => row.Task.DueAt ?? DateTime.MaxValue)
                .ThenBy(row => row.Practice?.Name ?? row.Task.PracticeName)
                .ToList();

            lvTasks.BeginUpdate();
            _isLoadingList = true;
            lvTasks.Items.Clear();
            lvTasks.CheckBoxes = _rows.Any(row => row.Task.IsActionableOn(today));

            foreach (TaskPracticeRow row in _rows)
            {
                PracticeEntry? practice = row.Practice;
                bool isActionable = row.Task.IsActionableOn(today);
                ListViewItem item = new(row.Task.DueDateText);
                item.SubItems.Add(isActionable ? "Fällig" :
                    row.Task.Status == PracticeTaskStatus.Waiting ? "Pausiert" : "Geplant");
                item.SubItems.Add(GetFollowUpKind(row.Task));
                item.SubItems.Add(GetPracticeName(row));
                item.SubItems.Add(FormatLocation(practice));
                item.SubItems.Add(practice?.Email ?? "");
                item.SubItems.Add(practice?.Quelle ?? row.Task.Source);
                item.SubItems.Add(row.Task.PriorityComputed.ToString());
                item.Tag = row;
                item.Checked = isActionable;
                item.ToolTipText = row.Task.Description;

                if (!isActionable)
                {
                    item.ForeColor = SystemColors.GrayText;
                }
                else if (!IsValidMail(practice?.Email))
                {
                    item.BackColor = Color.FromArgb(255, 247, 230);
                }

                lvTasks.Items.Add(item);
            }

            lvTasks.EndUpdate();
            _isLoadingList = false;

            if (lvTasks.Items.Count > 0)
            {
                lvTasks.Items[0].Selected = true;
            }
            else
            {
                UpdatePreview(null);
            }

            UpdateSelectedCount();
        }

        private void UpdatePreviewFromSelection()
        {
            if (lvTasks.SelectedItems.Count == 0 ||
                lvTasks.SelectedItems[0].Tag is not TaskPracticeRow row)
            {
                UpdatePreview(null);
                return;
            }

            UpdatePreview(row);
        }

        private void UpdatePreview(TaskPracticeRow? row)
        {
            ShowPracticeTasks(row?.Task);
            if (row == null)
            {
                lblSelectedPractice.Text = "Keine Aufgabe ausgewählt.";
                lblTaskReason.Text = "";
                txtSubjectPreview.Text = "";
                txtBodyPreview.Text = "";
                return;
            }

            lblSelectedPractice.Text = GetPracticeName(row);
            lblTaskReason.Text = string.IsNullOrWhiteSpace(row.Task.Description)
                ? GetFollowUpKind(row.Task)
                : row.Task.Description;
            txtSubjectPreview.Text = ReplacePlaceholders(GetSubjectTemplate(row.Task), row, _ownName);
            txtBodyPreview.Text = ReplacePlaceholders(GetBodyTemplate(row.Task), row, _ownName);
        }

        private void UpdateSelectedCount()
        {
            if (_isLoadingList || btnSendMails == null || btnPauseUnchecked == null)
            {
                return;
            }

            int selectedCount = GetCheckedRows().Count;
            int uncheckedCount = GetUncheckedRows().Count;
            UpdateActionButtonTexts(selectedCount, uncheckedCount);
            btnSendMails.Enabled = selectedCount > 0;
            btnPauseUnchecked.Enabled = uncheckedCount > 0;
        }

        private void UpdateActionButtonTexts(int selectedCount, int uncheckedCount)
        {
            btnPauseUnchecked.Text = $"Abgewählte pausieren ({uncheckedCount})";
            btnSendMails.Text = $"Mails senden ({selectedCount})";
        }

        private bool PauseUncheckedTasks(bool showResultMessage)
        {
            List<TaskPracticeRow> uncheckedRows = GetUncheckedRows();

            if (uncheckedRows.Count == 0)
            {
                if (showResultMessage)
                {
                    MessageBox.Show("Es sind keine Aufgaben abgewählt.", "Nichts zu pausieren", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                return false;
            }

            AppSettings settings = _settingsStore.Load();
            int pauseDays = Math.Clamp(settings.Workflow.PauseUncheckedMailFollowUpDays, 1, 365);
            DateTime pausedUntil = DateTime.Today.AddDays(pauseDays);

            foreach (TaskPracticeRow row in uncheckedRows)
            {
                row.Task.DueAt = pausedUntil;
                row.Task.Status = PracticeTaskStatus.Waiting;
                row.Task.Notes = AppendNote(row.Task.Notes, $"Nachfass-Mail pausiert bis {pausedUntil:dd.MM.yyyy}.");
                _taskStore.Save(row.Task);
            }

            if (showResultMessage)
            {
                MessageBox.Show(
                    $"{uncheckedRows.Count} abgewählte Nachfass-Aufgabe(n) wurden bis {pausedUntil:dd.MM.yyyy} pausiert.",
                    "Aufgaben pausiert",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            LoadData();
            return true;
        }

        private async Task SendSelectedMailsAsync()
        {
            List<TaskPracticeRow> checkedRows = GetCheckedRows();

            if (checkedRows.Count == 0)
            {
                MessageBox.Show("Bitte wähle mindestens eine Aufgabe aus.", "Keine Auswahl", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<TaskPracticeRow> invalidRows = checkedRows.Where(row => !IsValidMail(row.Practice?.Email)).ToList();

            if (invalidRows.Count > 0)
            {
                MessageBox.Show(
                    "Mindestens eine ausgewählte Aufgabe hat keine gültige E-Mail-Adresse. Bitte wähle diese Aufgabe ab oder korrigiere die Rohdaten.",
                    "E-Mail-Adresse prüfen",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            AppSettings settings = _settingsStore.Load();
            string? password = ConfirmTaskMailSend(settings.Mail, checkedRows.Count);
            if (password == null)
            {
                return;
            }

            List<TaskPracticeRow> uncheckedRows = GetUncheckedRows();
            if (uncheckedRows.Count > 0)
            {
                int pauseDays = Math.Clamp(settings.Workflow.PauseUncheckedMailFollowUpDays, 1, 365);

                DialogResult pauseDecision = MessageBox.Show(
                    $"{uncheckedRows.Count} Aufgabe(n) sind abgewählt.\r\n\r\nSollen diese Nachfass-Aufgaben um {pauseDays} Tage pausiert werden?",
                    "Abgewählte Aufgaben pausieren?",
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (pauseDecision == DialogResult.Cancel)
                {
                    return;
                }

                if (pauseDecision == DialogResult.Yes)
                {
                    PauseUncheckedTasks(showResultMessage: false);
                }
            }

            await SendTaskMailsAsync(settings.Mail, password, btnSendMails, checkedRows.Count,
                () => checkedRows.Select(row => CreateTaskMailItem(
                    settings.Mail, row.Task, row.Practice!,
                    row.Task.Type == PracticeTaskTypes.Recontact ? "Erneute Kontaktaufnahme" :
                        IsWaitingListFollowUp(row.Task) ? "Nachfrage wegen Warteliste" : "Nachfrage bei keiner Antwort",
                    ReplacePlaceholders(GetSubjectTemplate(row.Task), row, settings.Mail.DisplayName),
                    ReplacePlaceholders(GetBodyTemplate(row.Task), row, settings.Mail.DisplayName),
                    sentAt => ContinueSentFollowUp(row, settings, sentAt)
                )).OfType<MailSendItem>().ToList(), LoadData);
        }

        private void ContinueSentFollowUp(TaskPracticeRow row, AppSettings settings, DateTime sentAt)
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
            row.Task.Notes = AppendNote(row.Task.Notes, $"Nachfass-Mail versendet. Nächster Nachfasszeitpunkt: {nextDueDate:dd.MM.yyyy}.");
            _taskStore.Save(row.Task);
            MailDiagnostics.Write(MailDebugArea.Aufgaben,
                $"{practice.Name} – {row.Task.Title}, nächste Wiedervorlage am {nextDueDate:dd.MM.yyyy}.");
        }

        private static bool IsWaitingListFollowUp(PracticeTask task)
        {
            return string.Equals(task.Type, PracticeTaskTypes.FollowUpWaitingList, StringComparison.OrdinalIgnoreCase);
        }

        private static int GetNextDelayDays(PracticeTask task, AppSettings settings)
        {
            if (IsWaitingListFollowUp(task))
            {
                return Math.Clamp(settings.Workflow.WaitingListFollowUpDays, 1, 365);
            }

            return Math.Clamp(settings.Workflow.NoResponseFollowUpDays, 1, 365);
        }

        private string GetSubjectTemplate(PracticeTask task)
        {
            if (task.Type == PracticeTaskTypes.Recontact)
            {
                return "Erneute Anfrage für ein Erstgespräch";
            }

            return IsWaitingListFollowUp(task)
                ? _templates.WaitingListFollowUpSubject
                : _templates.NoResponseFollowUpSubject;
        }

        private string GetBodyTemplate(PracticeTask task)
        {
            if (task.Type == PracticeTaskTypes.Recontact)
            {
                return "Guten Tag,\r\n\r\nvielen Dank für Ihre frühere Rückmeldung. Wie besprochen melde ich mich erneut. " +
                    "Können Sie mir sagen, ob inzwischen ein Erstgespräch möglich ist?\r\n\r\nMit freundlichen Grüßen\r\n" +
                    MailTemplateService.OwnNamePlaceholder;
            }

            return IsWaitingListFollowUp(task)
                ? _templates.WaitingListFollowUpBody
                : _templates.NoResponseFollowUpBody;
        }

        private static bool IsFollowUpTask(PracticeTask task)
        {
            return string.Equals(task.Type, PracticeTaskTypes.FollowUpNoResponse, StringComparison.OrdinalIgnoreCase) ||
                IsWaitingListFollowUp(task) || task.Type == PracticeTaskTypes.Recontact;
        }

        private List<TaskPracticeRow> GetCheckedRows()
        {
            if (lvTasks == null || lvTasks.IsDisposed)
            {
                return new List<TaskPracticeRow>();
            }

            List<TaskPracticeRow> rows = new();

            foreach (object? rawItem in lvTasks.Items)
            {
                if (rawItem is not ListViewItem item ||
                    !item.Checked ||
                    item.Tag is not TaskPracticeRow row ||
                    !row.Task.IsActionableOn(DateTime.Today))
                {
                    continue;
                }

                rows.Add(row);
            }

            return rows;
        }

        private List<TaskPracticeRow> GetUncheckedRows()
        {
            if (lvTasks == null || lvTasks.IsDisposed)
            {
                return new List<TaskPracticeRow>();
            }

            List<TaskPracticeRow> rows = new();

            foreach (object? rawItem in lvTasks.Items)
            {
                if (rawItem is not ListViewItem item ||
                    item.Checked ||
                    item.Tag is not TaskPracticeRow row ||
                    !row.Task.IsActionableOn(DateTime.Today))
                {
                    continue;
                }

                rows.Add(row);
            }

            return rows;
        }

        private static string AppendNote(string existingNotes, string note)
        {
            string stamp = DateTime.Now.ToString("dd.MM.yyyy HH:mm");

            if (string.IsNullOrWhiteSpace(existingNotes))
            {
                return $"{stamp}: {note}";
            }

            return existingNotes.Trim() + "\r\n" + $"{stamp}: {note}";
        }

        private static string ReplacePlaceholders(string template, TaskPracticeRow row, string ownName)
        {
            PracticeEntry? practice = row.Practice;

            string text = (template ?? "")
                .Replace("{PraxisName}", GetPracticeName(row))
                .Replace("{Typ}", practice?.Typ ?? "")
                .Replace("{Ort}", practice?.Ort ?? "")
                .Replace("{PLZ}", practice?.PLZ ?? "")
                .Replace("{Email}", practice?.Email ?? "")
                .Replace("{ErsteAnfrageAm}", practice?.ErsteAnfrageAm ?? "")
                .Replace("{LetzteAnfrageAm}", practice?.LetzteAnfrageAm ?? "")
                .Replace("{LetzteAntwortAm}", practice?.LetzteAntwortAm ?? "")
                .Replace("{WartezeitOderTermin}", practice?.WartezeitOderTermin ?? "")
                .Replace("{Wartezeit}", ExtractWaitingTimeText(practice?.WartezeitOderTermin ?? ""))
                .Replace("{Termin}", row.Task.DueAt?.ToString("dd.MM.yyyy HH:mm") ?? DateTime.Today.ToString("dd.MM.yyyy"))
                .Replace("{NaechsteAktion}", practice?.NaechsteAktion ?? "")
                .Replace("{WiedervorlageAm}", practice?.WiedervorlageAm ?? "");
            return MailTemplateService.ReplaceOwnName(text, ownName);
        }

        private static string ExtractWaitingTimeText(string value)
        {
            return value.Contains("Wartezeit", StringComparison.OrdinalIgnoreCase) ? value : "";
        }

        private static string GetPracticeName(TaskPracticeRow row)
        {
            if (!string.IsNullOrWhiteSpace(row.Practice?.Name))
            {
                return row.Practice.Name;
            }

            return row.Task.PracticeName;
        }

        private static string GetFollowUpKind(PracticeTask task)
        {
            if (task.Type == PracticeTaskTypes.Recontact) return "Erneute Anfrage";

            return string.Equals(task.Type, PracticeTaskTypes.FollowUpWaitingList, StringComparison.OrdinalIgnoreCase)
                ? "Warteliste"
                : "Keine Antwort";
        }

        private static string FormatLocation(PracticeEntry? practice)
        {
            if (practice == null)
            {
                return "";
            }

            return string.Join(" ", new[] { practice.PLZ, practice.Ort }.Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        private static bool IsValidMail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return false;
            }

            string trimmed = email.Trim();
            return trimmed.Contains('@') && trimmed.Contains('.');
        }

        private sealed record TaskPracticeRow(PracticeTask Task, PracticeEntry? Practice);
    }
}
