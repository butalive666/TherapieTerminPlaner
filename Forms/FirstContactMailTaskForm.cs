namespace TherapieTerminPlaner
{
    public class FirstContactMailTaskForm : TaskWorkFormBase
    {
        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly AppSettingsStore _settingsStore = new();

        private ListView lvTasks = null!;
        private TextBox txtSubjectPreview = null!;
        private TextBox txtBodyPreview = null!;
        private Label lblSelectedPractice = null!;
        private Button btnPauseUnchecked = null!;
        private Button btnSendMails = null!;

        private List<TaskPracticeRow> _rows = new();
        private MailTemplateSettings _templates = new();
        private string _ownName = "";
        private bool _isLoadingList;

        public FirstContactMailTaskForm(string? initialTaskId = null)
            : base("Erstkontakt Mail", initialTaskId)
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
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };

            CreateBottomButtons();

            lvTasks.Columns.Add("Fällig", 82);
            lvTasks.Columns.Add("Praxis / Arzt", 230);
            lvTasks.Columns.Add("Typ", 170);
            lvTasks.Columns.Add("Ort", 130);
            lvTasks.Columns.Add("E-Mail", 220);
            lvTasks.Columns.Add("Quelle", 110);
            lvTasks.Columns.Add("Prio", 55);
            lvTasks.SelectedIndexChanged += (_, _) => UpdatePreviewFromSelection();
            lvTasks.ItemChecked += (_, _) => UpdateSelectedCount();

            split.Panel1.Controls.Add(CreateTaskCard(
                "Offene Erstkontakt-Mail-Aufgaben",
                Color.FromArgb(142, 182, 231),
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
                RowCount = 6
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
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

            txtSubjectPreview = new TextBox
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                ReadOnly = true
            };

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
            layout.Controls.Add(CreateSectionLabel("Betreff"), 0, 1);
            layout.Controls.Add(txtSubjectPreview, 0, 2);
            layout.Controls.Add(CreateSectionLabel("Mailtext"), 0, 3);
            layout.Controls.Add(txtBodyPreview, 0, 4);
            layout.Controls.Add(CreatePracticeTaskLinks(), 0, 5);

            return CreateTaskCard(
                "Vorlage für ausgewählte Aufgabe",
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

            _rows = LoadTasksForWorkList(_taskStore, IsTaskActiveForWorkList)
                .Where(task => string.Equals(task.Type, PracticeTaskTypes.FirstContactMail, StringComparison.OrdinalIgnoreCase))
                .Select(task =>
                {
                    practicesById.TryGetValue(task.PracticeId, out PracticeEntry? practice);
                    return new TaskPracticeRow(task, practice);
                })
                .OrderByDescending(row => row.Task.PriorityComputed)
                .ThenBy(row => row.Task.DueAt ?? DateTime.MaxValue)
                .ThenBy(row => row.Practice?.Name ?? row.Task.PracticeName)
                .ToList();

            lvTasks.BeginUpdate();
            _isLoadingList = true;
            lvTasks.Items.Clear();
            lvTasks.CheckBoxes = _rows.All(row => CanWorkOnTask(row.Task));

            foreach (TaskPracticeRow row in _rows)
            {
                PracticeEntry? practice = row.Practice;
                ListViewItem item = new(row.Task.DueDateText);
                item.SubItems.Add(GetPracticeName(row));
                item.SubItems.Add(practice?.Typ ?? "");
                item.SubItems.Add(FormatLocation(practice));
                item.SubItems.Add(practice?.Email ?? "");
                item.SubItems.Add(practice?.Quelle ?? row.Task.Source);
                item.SubItems.Add(row.Task.PriorityComputed.ToString());
                item.Tag = row;
                item.Checked = CanWorkOnTask(row.Task);

                if (!IsValidMail(practice?.Email))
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
                txtSubjectPreview.Text = "";
                txtBodyPreview.Text = "";
                btnSendMails.Enabled = false;
                return;
            }

            lblSelectedPractice.Text = GetPracticeName(row);
            txtSubjectPreview.Text = ReplacePlaceholders(_templates.FirstContactSubject, row, _ownName);
            txtBodyPreview.Text = ReplacePlaceholders(_templates.FirstContactBody, row, _ownName);
            btnSendMails.Enabled = GetCheckedRows().Any();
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
                    MessageBox.Show(
                        "Es sind keine Aufgaben abgewählt.",
                        "Nichts zu pausieren",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }

                return false;
            }

            AppSettings settings = _settingsStore.Load();
            int pauseDays = Math.Clamp(settings.Workflow.PauseUncheckedFirstContactMailDays, 1, 365);
            DateTime pausedUntil = DateTime.Today.AddDays(pauseDays);

            foreach (TaskPracticeRow row in uncheckedRows)
            {
                row.Task.DueAt = pausedUntil;
                row.Task.Status = PracticeTaskStatus.Waiting;
                row.Task.Notes = AppendNote(row.Task.Notes, $"Pausiert bis {pausedUntil:dd.MM.yyyy}.");
                _taskStore.Save(row.Task);
            }

            if (showResultMessage)
            {
                MessageBox.Show(
                    $"{uncheckedRows.Count} abgewählte Aufgabe(n) wurden bis {pausedUntil:dd.MM.yyyy} pausiert.",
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
                MessageBox.Show(
                    "Bitte wähle mindestens eine Aufgabe aus.",
                    "Keine Auswahl",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            List<TaskPracticeRow> invalidRows = checkedRows
                .Where(row => !IsValidMail(row.Practice?.Email))
                .ToList();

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
                int pauseDays = Math.Clamp(settings.Workflow.PauseUncheckedFirstContactMailDays, 1, 365);

                DialogResult pauseDecision = MessageBox.Show(
                    $"{uncheckedRows.Count} Aufgabe(n) sind abgewählt.\r\n\r\nSollen diese Aufgaben um {pauseDays} Tage pausiert werden?",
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
                    settings.Mail, row.Task, row.Practice!, "Erstkontaktmail",
                    ReplacePlaceholders(_templates.FirstContactSubject, row, settings.Mail.DisplayName),
                    ReplacePlaceholders(_templates.FirstContactBody, row, settings.Mail.DisplayName),
                    sentAt => CompleteSentMail(row, settings, sentAt)
                )).OfType<MailSendItem>().ToList(), LoadData);
        }

        private void CompleteSentMail(TaskPracticeRow row, AppSettings settings, DateTime sentAt)
        {
            int followUpDays = Math.Clamp(settings.Workflow.NoResponseFollowUpDays, 1, 365);
            DateTime followUpDate = sentAt.Date.AddDays(followUpDays);
            string sentDate = DateTextFormatter.FormatDate(sentAt);
            PracticeEntry practice = row.Practice!;
            if (string.IsNullOrWhiteSpace(practice.ErsteAnfrageAm))
            {
                practice.ErsteAnfrageAm = sentDate;
            }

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

        private static PracticeTask CreateNoResponseFollowUpTask(TaskPracticeRow row, DateTime dueDate)
        {
            string practiceName = GetPracticeName(row);

            return new PracticeTask
            {
                PracticeId = row.Task.PracticeId,
                PracticeName = practiceName,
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
                CalendarDescription = practiceName
            };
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
                    !CanWorkOnTask(row.Task))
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
                    !CanWorkOnTask(row.Task))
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

        private static bool IsTaskActiveForWorkList(PracticeTask task)
        {
            if (!task.DueAt.HasValue)
            {
                return true;
            }

            if (string.Equals(task.Status, PracticeTaskStatus.Waiting, StringComparison.OrdinalIgnoreCase) &&
                task.DueAt.Value.Date > DateTime.Today)
            {
                return false;
            }

            return task.DueAt.Value.Date <= DateTime.Today ||
                !string.Equals(task.Status, PracticeTaskStatus.Waiting, StringComparison.OrdinalIgnoreCase);
        }

        private sealed record TaskPracticeRow(PracticeTask Task, PracticeEntry? Practice);
    }
}
