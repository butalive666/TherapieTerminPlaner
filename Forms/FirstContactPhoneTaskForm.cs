namespace TherapieTerminPlaner
{
    public class FirstContactPhoneTaskForm : TaskWorkFormBase
    {
        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly AppSettingsStore _settingsStore = new();

        private Label lblPosition = null!;
        private Button btnPrevious = null!;
        private Button btnNext = null!;
        private Button btnSkip = null!;
        private Label lblPracticeName = null!;
        private Label lblPracticeDetails = null!;
        private LinkLabel lnkPhone = null!;
        private LinkLabel lnkWebsite = null!;
        private TextBox txtNotes = null!;
        private TableLayoutPanel resultTilePanel = null!;
        private Panel dynamicPanel = null!;
        private DateTimePicker dtpFollowUp = null!;
        private DateTimePicker dtpAppointment = null!;
        private TextBox txtEmail = null!;
        private TextBox txtAppointmentNotes = null!;
        private NumericUpDown numWaitingWeeks = null!;
        private NumericUpDown numWaitingMonths = null!;
        private RadioButton rbWaitingFollowUpByPhone = null!;
        private RadioButton rbWaitingFollowUpByMail = null!;
        private Button btnSaveResult = null!;
        private Button btnPauseCurrent = null!;
        private Button btnToggleGuide = null!;
        private Panel guidePanel = null!;

        private readonly List<TaskPracticeRow> _rows = new();
        private readonly List<Button> _resultButtons = new();
        private readonly HashSet<string> _selectedResults = new(StringComparer.OrdinalIgnoreCase);
        private readonly Random _random = new();
        private readonly Dictionary<Control, Color> _highlightBackColors = new();
        private Control? _highlightedControl;
        private int _currentIndex;

        public FirstContactPhoneTaskForm(string? initialTaskId = null)
            : base("Erstkontakt Telefon", initialTaskId)
        {
            Size = new Size(1120, 840);
            MinimumSize = new Size(980, 740);
            KeyPreview = true;

            InitializeTaskUi();
            AddBottomButtons();
            LoadData();

            KeyDown += FirstContactPhoneTaskForm_KeyDown;
        }

        private void AddBottomButtons()
        {
            btnPauseCurrent = new Button
            {
                Text = "Pausieren",
                Width = 120
            };

            btnPauseCurrent.Click += (_, _) => PauseCurrentTask();
            AddBottomActionButton(btnPauseCurrent);
        }

        private void InitializeTaskUi()
        {
            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            root.Controls.Add(BuildNavigationBar(), 0, 0);

            TableLayoutPanel cards = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Margin = Padding.Empty
            };

            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 390));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
            cards.RowStyles.Add(new RowStyle(SizeType.Percent, 66));

            Control contactCard = BuildContactPanel();
            cards.Controls.Add(contactCard, 0, 0);
            cards.SetRowSpan(contactCard, 2);
            cards.Controls.Add(BuildNotesPanel(), 1, 0);
            cards.Controls.Add(BuildResultPanel(), 1, 1);

            root.Controls.Add(cards, 0, 1);
            ContentPanel.Controls.Add(root);
        }

        private Control BuildNavigationBar()
        {
            lblPosition = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 16f, FontStyle.Bold)
            };

            btnPrevious = CreateNavButton("<");
            btnNext = CreateNavButton(">");
            btnSkip = CreateNavButton("Zufall");

            btnPrevious.Click += (_, _) => MoveTo(_currentIndex - 1);
            btnNext.Click += (_, _) => MoveTo(_currentIndex + 1);
            btnSkip.Click += (_, _) => MoveToRandomContact();

            return CreateTaskNavigationCard(btnPrevious, lblPosition, btnSkip, btnNext, wide: false,
                Color.FromArgb(244, 173, 104), Color.FromArgb(255, 247, 237));
        }

        private static Button CreateNavButton(string text)
        {
            Button button = new()
            {
                Text = text,
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                Cursor = Cursors.Hand
            };

            button.FlatAppearance.BorderColor = Color.FromArgb(205, 205, 205);
            return button;
        }

        private Control BuildContactPanel()
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 7
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 115));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            lblPracticeName = new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 16f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };

            lblPracticeDetails = new Label
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.TopLeft,
                AutoEllipsis = true
            };

            lnkPhone = new LinkLabel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleLeft,
                LinkBehavior = LinkBehavior.HoverUnderline
            };

            lnkWebsite = new LinkLabel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                TextAlign = ContentAlignment.MiddleLeft,
                LinkBehavior = LinkBehavior.HoverUnderline
            };

            layout.Controls.Add(lblPracticeName, 0, 0);
            layout.Controls.Add(lblPracticeDetails, 0, 1);
            layout.Controls.Add(lnkPhone, 0, 2);
            layout.Controls.Add(lnkWebsite, 0, 3);
            layout.Controls.Add(CreatePracticeTaskLinks(Color.FromArgb(244, 173, 104)), 0, 4);
            layout.Controls.Add(BuildGuideToggle(), 0, 5);
            layout.Controls.Add(BuildGuidePanel(), 0, 6);

            Control card = CreateTaskCard("Kontaktdaten", Color.FromArgb(244, 173, 104), layout,
                surfaceColor: Color.FromArgb(255, 247, 237));
            card.Margin = new Padding(0, 0, TaskSectionGap, 0);
            return card;
        }

        private Control BuildGuideToggle()
        {
            btnToggleGuide = new Button
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 0, 6),
                Text = "Leitfaden anzeigen",
                TextAlign = ContentAlignment.MiddleLeft
            };

            btnToggleGuide.Click += (_, _) => ToggleGuide();
            return btnToggleGuide;
        }

        private Control BuildGuidePanel()
        {
            guidePanel = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Visible = false
            };

            TextBox txtGuide = new()
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Text =
                    "Guten Tag, ich rufe wegen einer ADHS-Diagnostik bzw. ADHS-Behandlung im Erwachsenenalter an.\r\n\r\n" +
                    "Fragen:\r\n" +
                    "- Nehmen Sie aktuell neue Patientinnen und Patienten auf?\r\n" +
                    "- Bieten Sie ADHS-Diagnostik im Erwachsenenalter an?\r\n" +
                    "- Wie lang ist die ungefähre Wartezeit?\r\n" +
                    "- Werden gesetzlich Versicherte, privat Versicherte oder Selbstzahler aufgenommen?\r\n" +
                    "- Werden vorab Unterlagen benötigt?\r\n" +
                    "- Gibt es feste Telefonzeiten oder eine bessere Erreichbarkeit?"
            };

            guidePanel.Controls.Add(txtGuide);
            return guidePanel;
        }

        private Control BuildNotesPanel()
        {
            txtNotes = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true
            };
            txtNotes.Leave += (_, _) =>
            {
                if (IsResultSelected("Unterlagen erforderlich"))
                {
                    HighlightSaveButton();
                }
            };

            Control card = CreateTaskCard("Gesprächsnotiz", Color.FromArgb(210, 214, 220), txtNotes);
            card.Margin = new Padding(0, 0, 0, TaskSectionGap);
            return card;
        }

        private Control BuildResultPanel()
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 142));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            resultTilePanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                ColumnCount = 5,
                RowCount = 2
            };

            for (int column = 0; column < 5; column++)
            {
                resultTilePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            }

            for (int row = 0; row < 2; row++)
            {
                resultTilePanel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            }

            string[] resultOptions = GetResultOptions();

            for (int index = 0; index < resultOptions.Length; index++)
            {
                string result = resultOptions[index];
                Button tile = CreateResultTile(result);
                _resultButtons.Add(tile);
                AddTaskTile(resultTilePanel, tile, index % 5, index / 5);
            }

            dynamicPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(0, TaskSectionGap, 0, TaskSectionGap)
            };

            btnSaveResult = new Button
            {
                Text = "Ergebnis speichern",
                Dock = DockStyle.Right,
                Width = 150,
                Margin = Padding.Empty
            };
            btnSaveResult.Click += (_, _) => SaveResult();

            Panel buttonPanel = new()
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };
            buttonPanel.Controls.Add(btnSaveResult);

            layout.Controls.Add(resultTilePanel, 0, 0);
            layout.Controls.Add(dynamicPanel, 0, 1);
            layout.Controls.Add(buttonPanel, 0, 2);

            return CreateTaskCard("Ergebnis", Color.FromArgb(210, 214, 220), layout);
        }

        private static string[] GetResultOptions()
        {
            return new[]
            {
                "Nicht erreicht",
                "Erneut versuchen",
                "Rückruf vereinbart",
                "Warteliste",
                "Termin erhalten",
                "Unterlagen erforderlich",
                "Absage",
                "Ungeeignet",
                "E-Mail-Adresse erhalten",
                "Ergebnis unklar"
            };
        }

        private Button CreateResultTile(string result)
        {
            Button button = new()
            {
                Text = result,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                Cursor = Cursors.Hand,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 8.5f)
            };

            button.FlatAppearance.BorderColor = Color.FromArgb(205, 205, 205);
            button.FlatAppearance.BorderSize = 1;
            button.Click += (_, _) => SelectResult(result);
            return button;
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
            Dictionary<string, PracticeEntry> practicesById = _practiceDataStore
                .LoadPractices()
                .ToDictionary(practice => practice.Id, StringComparer.OrdinalIgnoreCase);

            _rows.Clear();
            _rows.AddRange(LoadTasksForWorkList(_taskStore, task => !task.DueAt.HasValue || task.DueAt.Value.Date <= DateTime.Today)
                .Where(task => string.Equals(task.Type, PracticeTaskTypes.FirstContactPhone, StringComparison.OrdinalIgnoreCase))
                .Select(task =>
                {
                    practicesById.TryGetValue(task.PracticeId, out PracticeEntry? practice);
                    return new TaskPracticeRow(task, practice);
                })
                .OrderByDescending(row => row.Task.PriorityComputed)
                .ThenBy(row => row.Task.DueAt ?? DateTime.MaxValue)
                .ThenBy(row => row.Practice?.Name ?? row.Task.PracticeName));

            _currentIndex = 0;
            ShowCurrentTask();
        }

        private void ShowCurrentTask()
        {
            bool hasRows = _rows.Count > 0;
            btnPrevious.Enabled = hasRows && _currentIndex > 0;
            btnNext.Enabled = hasRows && _currentIndex < _rows.Count - 1;
            btnSkip.Enabled = hasRows && _rows.Count > 1;
            bool canWork = hasRows && CanWorkOnTask(_rows[_currentIndex].Task);
            btnSaveResult.Enabled = canWork;
            btnPauseCurrent.Enabled = canWork;
            foreach (Button button in _resultButtons) button.Enabled = canWork;
            txtNotes.ReadOnly = !canWork;

            if (!hasRows)
            {
                lblPosition.Text = "0 von 0";
                lblPracticeName.Text = "Keine fällige Telefonaufgabe";
                lblPracticeDetails.Text = "Aktuell ist keine telefonische Erstkontakt-Aufgabe fällig.";
                lnkPhone.Text = "";
                lnkWebsite.Text = "";
                txtNotes.Clear();
                ShowPracticeTasks(null);
                SelectResult("");
                dynamicPanel.Controls.Clear();
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];
            PracticeEntry? practice = row.Practice;

            lblPosition.Text = $"{_currentIndex + 1} von {_rows.Count}";
            lblPracticeName.Text = GetPracticeName(row);
            lblPracticeDetails.Text =
                $"{practice?.Typ ?? ""}\r\n" +
                $"{practice?.Strasse ?? ""}\r\n" +
                $"{FormatLocation(practice)}\r\n" +
                $"Quelle: {practice?.Quelle ?? row.Task.Source}\r\n" +
                $"Fällig: {row.Task.DueDateText}";

            lnkPhone.Text = string.IsNullOrWhiteSpace(practice?.Telefon)
                ? "Telefon: -"
                : "Telefon: " + practice.Telefon;
            lnkWebsite.Text = string.IsNullOrWhiteSpace(practice?.Website)
                ? "Website: -"
                : "Website: " + practice.Website;

            txtNotes.Text = row.Task.Notes;
            ShowPracticeTasks(row.Task, practice);
            SelectResult("");
        }

        private void MoveTo(int index)
        {
            if (_rows.Count == 0)
            {
                return;
            }

            _currentIndex = Math.Clamp(index, 0, _rows.Count - 1);
            ShowCurrentTask();
        }

        private void PauseCurrentTask()
        {
            if (_rows.Count == 0 || !CanWorkOnTask(_rows[_currentIndex].Task))
            {
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];
            DateTime resumeAt = DateTime.Today.AddDays(GetPhoneRetryDays());
            string note = txtNotes.Text.Trim();

            row.Task.DueAt = resumeAt.Date;
            row.Task.Status = PracticeTaskStatus.Waiting;
            row.Task.Notes = AppendNote(row.Task.Notes, CombineNotes(
                $"Telefonische Erstkontaktaufgabe pausiert bis {resumeAt:dd.MM.yyyy}.",
                note));
            _taskStore.Save(row.Task);

            SavePracticeNote(row.Practice, note, "Telefonischen Erstkontakt fortsetzen", resumeAt);
            LoadData();
        }

        private void MoveToRandomContact()
        {
            if (_rows.Count <= 1)
            {
                return;
            }

            int nextIndex;
            do
            {
                nextIndex = _random.Next(_rows.Count);
            }
            while (nextIndex == _currentIndex);

            MoveTo(nextIndex);
        }

        private void FirstContactPhoneTaskForm_KeyDown(object? sender, KeyEventArgs e)
        {
            if (ActiveControl is TextBoxBase)
            {
                return;
            }

            if (e.KeyCode == Keys.Left)
            {
                MoveTo(_currentIndex - 1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right)
            {
                MoveTo(_currentIndex + 1);
                e.Handled = true;
            }
        }

        private void ToggleGuide()
        {
            guidePanel.Visible = !guidePanel.Visible;
            btnToggleGuide.Text = guidePanel.Visible ? "Leitfaden ausblenden" : "Leitfaden anzeigen";
        }

        private void UpdateDynamicFields()
        {
            ResetStepHighlight();
            dynamicPanel.Controls.Clear();

            if (IsResultSelected("Nicht erreicht") || IsResultSelected("Erneut versuchen"))
            {
                dtpFollowUp = CreateDateTimePicker(DateTime.Today.AddDays(GetPhoneRetryDays()));
                dynamicPanel.Controls.Add(CreateLabeledEditor("Erneut versuchen am", dtpFollowUp));
                HighlightSaveButton();
                return;
            }

            if (IsResultSelected("Rückruf vereinbart"))
            {
                dtpFollowUp = CreateDateTimePicker(DateTime.Now.AddDays(1));
                dtpFollowUp.ValueChanged += (_, _) => HighlightSaveButton();
                dynamicPanel.Controls.Add(CreateLabeledEditor("Rückruf am", dtpFollowUp));
                HighlightEditorStep(dtpFollowUp);
                return;
            }

            List<Control> dynamicControls = new();

            if (IsResultSelected("Warteliste"))
            {
                TableLayoutPanel layout = new()
                {
                    Dock = DockStyle.Top,
                    Height = 76,
                    ColumnCount = 4,
                    RowCount = 2,
                    Margin = new Padding(0, 0, 0, 8)
                };

                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

                numWaitingWeeks = CreateWaitingNumberInput(0, 104);
                numWaitingMonths = CreateWaitingNumberInput(0, 60);
                numWaitingWeeks.ValueChanged += (_, _) => HighlightSaveButton();
                numWaitingMonths.ValueChanged += (_, _) => HighlightSaveButton();
                rbWaitingFollowUpByPhone = new RadioButton
                {
                    Text = "telefonisch nachfragen",
                    Dock = DockStyle.Fill,
                    Checked = true
                };
                rbWaitingFollowUpByMail = new RadioButton
                {
                    Text = "per Mail nachfragen",
                    Dock = DockStyle.Fill
                };

                layout.Controls.Add(CreateSectionLabel("Wartezeit Wochen"), 0, 0);
                layout.Controls.Add(numWaitingWeeks, 1, 0);
                layout.Controls.Add(CreateSectionLabel("Monate"), 2, 0);
                layout.Controls.Add(numWaitingMonths, 3, 0);
                layout.Controls.Add(CreateSectionLabel("Nachfassen"), 0, 1);
                layout.Controls.Add(rbWaitingFollowUpByPhone, 1, 1);
                layout.SetColumnSpan(rbWaitingFollowUpByPhone, 2);
                layout.Controls.Add(rbWaitingFollowUpByMail, 3, 1);

                dynamicControls.Add(layout);
            }

            if (IsResultSelected("Termin erhalten"))
            {
                TableLayoutPanel layout = new()
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 1,
                    RowCount = 4
                };

                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));

                dtpAppointment = CreateDateTimePicker(DateTime.Now.AddDays(14));
                dtpAppointment.ValueChanged += (_, _) => HighlightSaveButton();
                txtAppointmentNotes = new TextBox
                {
                    Dock = DockStyle.Fill,
                    Margin = Padding.Empty,
                    Multiline = true,
                    ScrollBars = ScrollBars.Vertical
                };

                layout.Controls.Add(CreateLabeledEditor("Termin am", dtpAppointment), 0, 0);
                layout.Controls.Add(CreateSectionLabel("Terminnotiz"), 0, 1);
                layout.Controls.Add(txtAppointmentNotes, 0, 2);
                dynamicControls.Add(layout);
                HighlightEditorStep(dtpAppointment);
            }

            if (IsResultSelected("Unterlagen erforderlich"))
            {
                EnsureDocumentQuestionInNotes();
            }

            if (IsResultSelected("E-Mail-Adresse erhalten"))
            {
                txtEmail = new TextBox
                {
                    Dock = DockStyle.Fill
                };
                txtEmail.TextChanged += (_, _) =>
                {
                    if (!string.IsNullOrWhiteSpace(txtEmail.Text))
                    {
                        HighlightSaveButton();
                    }
                };
                dynamicControls.Add(CreateLabeledEditor("E-Mail-Adresse", txtEmail));
            }

            for (int index = dynamicControls.Count - 1; index >= 0; index--)
            {
                dynamicPanel.Controls.Add(dynamicControls[index]);
            }

            if (IsResultSelected("Termin erhalten"))
            {
                HighlightEditorStep(dtpAppointment);
            }
            else if (IsResultSelected("E-Mail-Adresse erhalten"))
            {
                HighlightEditorStep(txtEmail);
            }
            else if (IsResultSelected("Warteliste"))
            {
                HighlightEditorStep(numWaitingWeeks);
            }
            else if (IsResultSelected("Unterlagen erforderlich"))
            {
                HighlightEditorStep(txtNotes);
            }
            else if (HasAnySelectedResult())
            {
                HighlightSaveButton();
            }
        }

        private void SelectResult(string result)
        {
            if (string.IsNullOrWhiteSpace(result))
            {
                _selectedResults.Clear();
            }
            else if (IsExclusiveResult(result))
            {
                _selectedResults.Clear();
                _selectedResults.Add(result);
            }
            else
            {
                _selectedResults.RemoveWhere(IsExclusiveResult);

                if (!_selectedResults.Add(result))
                {
                    _selectedResults.Remove(result);
                }
            }

            foreach (Button button in _resultButtons)
            {
                bool selected = IsResultSelected(button.Text);
                button.BackColor = selected ? Color.FromArgb(219, 236, 255) : Color.White;
                button.FlatAppearance.BorderColor = selected ? Color.FromArgb(48, 112, 190) : Color.FromArgb(205, 205, 205);
                button.Font = new Font(SystemFonts.DefaultFont, selected ? FontStyle.Bold : FontStyle.Regular);
            }

            UpdateDynamicFields();
        }

        private bool IsResultSelected(string result)
        {
            return _selectedResults.Contains(result);
        }

        private bool HasAnySelectedResult()
        {
            return _selectedResults.Count > 0;
        }

        private static bool IsExclusiveResult(string result)
        {
            return result is
                "Nicht erreicht" or
                "Erneut versuchen" or
                "Rückruf vereinbart" or
                "Termin erhalten" or
                "Absage" or
                "Ungeeignet" or
                "Ergebnis unklar";
        }

        private static DateTimePicker CreateDateTimePicker(DateTime value)
        {
            return new DateTimePicker
            {
                Dock = DockStyle.Left,
                Width = 180,
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "dd.MM.yyyy HH:mm",
                Value = value
            };
        }

        private static NumericUpDown CreateWaitingNumberInput(int minimum, int maximum)
        {
            return new NumericUpDown
            {
                Dock = DockStyle.Left,
                Width = 74,
                Minimum = minimum,
                Maximum = maximum,
                TextAlign = HorizontalAlignment.Right
            };
        }

        private void HighlightEditorStep(Control editor)
        {
            Control target = editor.Parent ?? editor;
            HighlightStepControl(target);
            editor.Focus();
        }

        private void HighlightSaveButton()
        {
            HighlightStepControl(btnSaveResult);
            btnSaveResult.Focus();
        }

        private void HighlightStepControl(Control control)
        {
            ResetStepHighlight();

            if (!_highlightBackColors.ContainsKey(control))
            {
                _highlightBackColors[control] = control.BackColor;
            }

            _highlightedControl = control;
            control.BackColor = Color.FromArgb(255, 244, 174);
            control.Invalidate();
        }

        private void ResetStepHighlight()
        {
            if (_highlightedControl != null &&
                !_highlightedControl.IsDisposed &&
                _highlightBackColors.TryGetValue(_highlightedControl, out Color originalColor))
            {
                _highlightedControl.BackColor = originalColor;
                _highlightedControl.Invalidate();
            }

            _highlightedControl = null;
        }

        private void EnsureDocumentQuestionInNotes()
        {
            string prompt = DateTime.Today.ToString("dd.MM.yyyy") + " Welche Unterlagen";

            if (!txtNotes.Text.Contains(prompt, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(txtNotes.Text))
                {
                    string separator = txtNotes.Text.EndsWith("\r\n", StringComparison.Ordinal)
                        ? "\r\n"
                        : "\r\n\r\n";
                    txtNotes.AppendText(separator);
                }

                txtNotes.AppendText(prompt + "\r\n");
            }

            int promptIndex = txtNotes.Text.LastIndexOf(prompt, StringComparison.OrdinalIgnoreCase);
            int cursorIndex = promptIndex >= 0
                ? Math.Min(txtNotes.Text.Length, promptIndex + prompt.Length + 2)
                : txtNotes.Text.Length;

            txtNotes.Focus();
            txtNotes.SelectionStart = cursorIndex;
            txtNotes.SelectionLength = 0;
        }

        private static Control CreateLabeledEditor(string labelText, Control editor)
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Top,
                Height = 34,
                ColumnCount = 2,
                RowCount = 1
            };

            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            editor.Margin = Padding.Empty;
            layout.Controls.Add(CreateSectionLabel(labelText), 0, 0);
            layout.Controls.Add(editor, 1, 0);
            return layout;
        }

        private void SaveResult()
        {
            if (_rows.Count == 0 || !CanWorkOnTask(_rows[_currentIndex].Task))
            {
                return;
            }

            if (!HasAnySelectedResult())
            {
                MessageBox.Show("Bitte wähle zuerst mindestens ein Ergebnis aus.", "Ergebnis fehlt", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];

            if (IsResultSelected("E-Mail-Adresse erhalten"))
            {
                string email = txtEmail.Text.Trim();

                if (string.IsNullOrWhiteSpace(email))
                {
                    MessageBox.Show("Bitte trage die erhaltene E-Mail-Adresse ein.", "E-Mail fehlt", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                if (!IsPlausibleEmailAddress(email))
                {
                    MessageBox.Show("Die E-Mail-Adresse wirkt nicht plausibel. Bitte prüfe Schreibweise, @-Zeichen und Domain.", "E-Mail prüfen", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    HighlightEditorStep(txtEmail);
                    return;
                }
            }

            if (IsResultSelected("Warteliste") &&
                rbWaitingFollowUpByMail.Checked &&
                string.IsNullOrWhiteSpace(row.Practice?.Email) &&
                (!IsResultSelected("E-Mail-Adresse erhalten") || string.IsNullOrWhiteSpace(txtEmail.Text)))
            {
                MessageBox.Show("Für das Nachfassen per Mail fehlt noch eine E-Mail-Adresse.", "E-Mail fehlt", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ApplyResult(row);
            LoadData();
        }

        private void ApplyResult(TaskPracticeRow row)
        {
            PracticeEntry? practice = row.Practice;
            string note = txtNotes.Text.Trim();
            if (note.Length == 0)
            {
                note = string.Join(", ", GetResultOptions().Where(IsResultSelected));
            }
            string todayText = DateTime.Today.ToString("dd.MM.yyyy");

            if (IsResultSelected("Nicht erreicht") || IsResultSelected("Erneut versuchen"))
            {
                DateTime retryAt = dtpFollowUp.Value;
                row.Task.DueAt = retryAt.Date;
                row.Task.Status = PracticeTaskStatus.Waiting;
                row.Task.Notes = AppendNote(note, $"Telefonisch erneut versuchen am {retryAt:dd.MM.yyyy}.");
                _taskStore.Save(row.Task);
                SavePracticeNote(practice, note, "Telefonisch erneut versuchen", retryAt);
                return;
            }

            if (IsResultSelected("Rückruf vereinbart"))
            {
                DateTime callbackAt = dtpFollowUp.Value;
                _taskStore.AddIfNoOpenTask(CreateTaskFromPhone(row, PracticeTaskTypes.PhoneCallback, "Telefonischer Rückruf", "Rückruf wie telefonisch vereinbart durchführen.", "Telefon", callbackAt, 75, 4, "PhoneCallback", false, false));
                _taskStore.DeleteTask(row.Task.Id);
                SavePracticeNote(practice, note, "Rückruf vereinbart", callbackAt);
                return;
            }

            if (IsResultSelected("Termin erhalten"))
            {
                DateTime appointmentAt = dtpAppointment.Value;
                string appointmentNote = txtAppointmentNotes.Text.Trim();
                PracticeTask appointmentTask = CreateTaskFromPhone(row, PracticeTaskTypes.AttendAppointment, "Termin wahrnehmen", "Termin wurde telefonisch vereinbart.", "Termin", appointmentAt, 95, 1, "AppointmentBlink", false, false);
                appointmentTask.Notes = AppendNote(appointmentNote, "Telefonisch vereinbarter Termin.");
                _taskStore.AddIfNoOpenTask(appointmentTask);
                _taskStore.DeleteTask(row.Task.Id);
                SavePracticeStatus(practice, "Termin möglich", todayText, "Termin wahrnehmen", appointmentAt, CombineNotes(note, appointmentNote));
                return;
            }

            if (IsResultSelected("Absage") || IsResultSelected("Ungeeignet"))
            {
                _taskStore.DeleteTask(row.Task.Id);
                SavePracticeStatus(practice, _selectedResults.First(), todayText, "Keine weitere Kontaktaufgabe", null, note);
                return;
            }

            if (IsResultSelected("Ergebnis unklar"))
            {
                DateTime unclearRetry = DateTime.Today.AddDays(GetPhoneRetryDays());
                row.Task.DueAt = unclearRetry;
                row.Task.Status = PracticeTaskStatus.Waiting;
                row.Task.Notes = AppendNote(note, $"Ergebnis unklar. Wiedervorlage am {unclearRetry:dd.MM.yyyy}.");
                _taskStore.Save(row.Task);
                SavePracticeNote(practice, note, "Ergebnis unklar", unclearRetry);
                return;
            }

            List<string> resultNotes = new();
            string status = practice?.Status ?? "Neu";
            string nextAction = "Telefonische Erstkontaktaufgabe abgeschlossen";
            DateTime? nextDate = null;

            if (IsResultSelected("E-Mail-Adresse erhalten") && practice != null)
            {
                practice.Email = txtEmail.Text.Trim();
                resultNotes.Add("E-Mail-Adresse telefonisch erhalten.");
            }

            if (IsResultSelected("Unterlagen erforderlich"))
            {
                _taskStore.AddIfNoOpenTask(CreateTaskFromPhone(row, PracticeTaskTypes.SendDocuments, "Unterlagen senden", "Praxis hat Unterlagen angefordert.", "Mail", DateTime.Today, 82, 2, "Documents", true, false));
                status = "Unterlagen nötig";
                nextAction = "Unterlagen senden";
                nextDate = DateTime.Today;
                resultNotes.Add("Unterlagen erforderlich.");
            }

            if (IsResultSelected("Warteliste"))
            {
                DateTime nextCheck = DateTime.Today.AddDays(_settingsStore.Load().Workflow.WaitingListFollowUpDays);
                string waitingTimeText = FormatWaitingTimeText();

                if (rbWaitingFollowUpByMail.Checked)
                {
                    _taskStore.AddIfNoOpenTask(CreateTaskFromPhone(row, PracticeTaskTypes.FollowUpWaitingList, "Warteliste per Mail nachfassen", "Warteliste telefonisch bestätigt. Nachfassen per Mail.", "Mail", nextCheck, 62, 5, "MailFollowUp", true, true));
                    resultNotes.Add($"Warteliste telefonisch bestätigt. Nachfassen per Mail am {nextCheck:dd.MM.yyyy}.");
                }
                else
                {
                    _taskStore.AddIfNoOpenTask(CreateTaskFromPhone(row, PracticeTaskTypes.PhoneCallback, "Warteliste telefonisch nachfragen", "Warteliste telefonisch bestätigt. Telefonisch nachfragen.", "Telefon", nextCheck, 70, 4, "PhoneCallback", false, true));
                    resultNotes.Add($"Warteliste telefonisch bestätigt. Telefonisch nachfragen am {nextCheck:dd.MM.yyyy}.");
                }

                if (practice != null && !string.IsNullOrWhiteSpace(waitingTimeText))
                {
                    practice.WartezeitOderTermin = waitingTimeText;
                }

                status = "Warteliste";

                if (!IsResultSelected("Unterlagen erforderlich"))
                {
                    nextAction = rbWaitingFollowUpByMail.Checked ? "Warteliste per Mail nachfassen" : "Warteliste telefonisch nachfassen";
                    nextDate = nextCheck;
                }

                if (!string.IsNullOrWhiteSpace(waitingTimeText))
                {
                    resultNotes.Add(waitingTimeText);
                }
            }

            if (IsResultSelected("E-Mail-Adresse erhalten") &&
                !IsResultSelected("Unterlagen erforderlich") &&
                !IsResultSelected("Warteliste"))
            {
                _taskStore.AddIfNoOpenTask(CreateTaskFromPhone(row, PracticeTaskTypes.FirstContactMail, "Erstkontakt per Mail", "E-Mail-Adresse wurde telefonisch ermittelt.", "Mail", DateTime.Today, 55, 6, "MailFirstContact", true, false));
                status = "Neu";
                nextAction = "Erstkontakt per Mail";
                nextDate = DateTime.Today;
            }

            _taskStore.DeleteTask(row.Task.Id);
            SavePracticeStatus(practice, status, todayText, nextAction, nextDate, CombineNotes(new[] { note }.Concat(resultNotes).ToArray()));
        }

        private PracticeTask CreateTaskFromPhone(
            TaskPracticeRow row,
            string type,
            string title,
            string description,
            string channel,
            DateTime dueAt,
            int priorityBase,
            int displayLane,
            string colorKey,
            bool isAutomated,
            bool isFollowUp)
        {
            string practiceName = GetPracticeName(row);

            return new PracticeTask
            {
                PracticeId = row.Task.PracticeId,
                PracticeName = practiceName,
                Type = type,
                Title = title,
                Description = description,
                Status = PracticeTaskStatus.Open,
                Channel = channel,
                DueAt = dueAt,
                CreatedAt = DateTime.Now,
                PriorityBase = priorityBase,
                DisplayLane = displayLane,
                ColorKey = colorKey,
                IsAutomated = isAutomated,
                IsFollowUp = isFollowUp,
                Source = "Erstkontakt Telefon",
                CalendarExportEnabled = true,
                DurationMinutes = channel == "Termin" ? 60 : 30,
                CalendarTitle = title,
                CalendarDescription = practiceName
            };
        }

        private void SavePracticeNote(PracticeEntry? practice, string note, string nextAction, DateTime nextDate)
        {
            SavePracticeStatus(practice, practice?.Status ?? "Neu", "", nextAction, nextDate, note);
        }

        private void SavePracticeStatus(PracticeEntry? practice, string status, string lastRequestDate, string nextAction, DateTime? nextDate, string note)
        {
            if (practice == null)
            {
                return;
            }

            practice.Status = status;
            practice.NaechsteAktion = nextAction;
            practice.WiedervorlageAm = nextDate.HasValue ? nextDate.Value.ToString("dd.MM.yyyy") : "";

            if (!string.IsNullOrWhiteSpace(lastRequestDate))
            {
                if (string.IsNullOrWhiteSpace(practice.ErsteAnfrageAm))
                {
                    practice.ErsteAnfrageAm = lastRequestDate;
                }

                practice.LetzteAnfrageAm = lastRequestDate;
            }

            if (!string.IsNullOrWhiteSpace(note))
            {
                practice.Notizen = AppendNote(practice.Notizen, "Telefonnotiz: " + note);
            }

            _practiceDataStore.SavePractices(new[] { practice });
        }

        private int GetPhoneRetryDays()
        {
            return Math.Clamp(_settingsStore.Load().Workflow.PhoneRetryDays, 1, 365);
        }

        private string FormatWaitingTimeText()
        {
            int weeks = numWaitingWeeks?.Value is decimal weekValue ? (int)weekValue : 0;
            int months = numWaitingMonths?.Value is decimal monthValue ? (int)monthValue : 0;

            List<string> parts = new();

            if (weeks > 0)
            {
                parts.Add(weeks == 1 ? "1 Woche" : $"{weeks} Wochen");
            }

            if (months > 0)
            {
                parts.Add(months == 1 ? "1 Monat" : $"{months} Monate");
            }

            return parts.Count == 0
                ? ""
                : "Wartezeit: " + string.Join(", ", parts);
        }

        private static bool IsPlausibleEmailAddress(string email)
        {
            if (string.IsNullOrWhiteSpace(email) ||
                email.Contains(' ') ||
                email.Contains('\r') ||
                email.Contains('\n'))
            {
                return false;
            }

            try
            {
                System.Net.Mail.MailAddress address = new(email);
                string domain = address.Host;

                return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase) &&
                    domain.Contains('.') &&
                    !domain.StartsWith(".", StringComparison.Ordinal) &&
                    !domain.EndsWith(".", StringComparison.Ordinal);
            }
            catch (FormatException)
            {
                return false;
            }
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

        private static string CombineNotes(params string[] notes)
        {
            return string.Join("\r\n", notes.Where(value => !string.IsNullOrWhiteSpace(value)));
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

        private sealed record TaskPracticeRow(PracticeTask Task, PracticeEntry? Practice);
    }
}
