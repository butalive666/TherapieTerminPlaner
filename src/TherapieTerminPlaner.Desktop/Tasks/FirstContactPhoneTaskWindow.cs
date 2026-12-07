using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    internal sealed class FirstContactPhoneTaskWindow : TaskWorkWindowBase
    {
        private static readonly Color Accent = Color.FromRgb(244, 173, 104);
        private static readonly Color Surface = Color.FromRgb(255, 247, 237);
        private static readonly Color Neutral = Color.FromRgb(210, 214, 220);
        private static IBrush HighlightBrush => Ui.TintBrush(Color.FromRgb(255, 244, 174), 60);

        private readonly PracticeTaskStore _taskStore = new();
        private readonly PracticeDataStore _practiceDataStore = new();
        private readonly AppSettingsStore _settingsStore = new();

        private readonly TextBlock lblPosition = Ui.Text("", size: 20, bold: true, wrap: false);
        private readonly Button btnPrevious = Ui.Tile("<");
        private readonly Button btnNext = Ui.Tile(">");
        private readonly Button btnSkip = Ui.Tile("Zufall");
        private readonly TextBlock lblPracticeName = Ui.Text("", size: 20, bold: true, wrap: false, ellipsis: true);
        private readonly SelectableTextBlock lblPracticeDetails = new() { TextWrapping = TextWrapping.Wrap };
        private readonly SelectableTextBlock lnkPhone = new() { VerticalAlignment = VerticalAlignment.Center };
        private readonly SelectableTextBlock lnkWebsite = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBox txtNotes = Ui.MultiLineBox();
        private readonly Grid resultTilePanel = Ui.Grid("*,*", "*,*,*,*,*");
        private readonly StackPanel dynamicPanel = new() { Spacing = 8, Margin = new Thickness(0, Ui.TaskSectionGap) };
        private readonly Button btnSaveResult = new() { Content = "Ergebnis speichern", Width = 150, Height = 34, HorizontalAlignment = HorizontalAlignment.Right };
        private readonly Button btnPauseCurrent = new() { Content = "Pausieren", Width = 120 };
        private readonly Button btnToggleGuide = new() { Content = "Leitfaden anzeigen", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6) };
        private readonly TextBox guidePanel = Ui.MultiLineBox(readOnly: true);

        private DateTimeInput? dtpFollowUp;
        private DateTimeInput? dtpAppointment;
        private TextBox? txtEmail;
        private TextBox? txtAppointmentNotes;
        private NumericUpDown? numWaitingWeeks;
        private NumericUpDown? numWaitingMonths;
        private RadioButton? rbWaitingFollowUpByMail;

        private readonly List<TaskPracticeRow> _rows = new();
        private readonly List<Button> _resultButtons = new();
        private readonly HashSet<string> _selectedResults = new(StringComparer.OrdinalIgnoreCase);
        private readonly Random _random = new();
        private Control? _highlightedControl;
        private int _currentIndex;

        public FirstContactPhoneTaskWindow(string? initialTaskId = null) : base("Erstkontakt Telefon", initialTaskId)
        {
            Width = 1120;
            Height = 840;
            MinWidth = 980;
            MinHeight = 740;

            InitializeTaskUi();
            btnPauseCurrent.Click += (_, _) => PauseCurrentTask();
            AddBottomActionButton(btnPauseCurrent);
            LoadData();
            KeyDown += OnKeyDown;
        }

        private void InitializeTaskUi()
        {
            Grid root = Ui.Grid("64,*");
            btnPrevious.Click += (_, _) => MoveTo(_currentIndex - 1);
            btnNext.Click += (_, _) => MoveTo(_currentIndex + 1);
            btnSkip.Click += (_, _) => MoveToRandomContact();
            root.Add(Ui.TaskNavigationCard(btnPrevious, lblPosition, btnSkip, btnNext, wide: false, Accent, Surface));

            Grid cards = Ui.Grid("34*,66*", "390,*");
            cards.Add(BuildContactPanel(), 0, 0, rowSpan: 2);
            cards.Add(BuildNotesPanel(), 0, 1);
            cards.Add(BuildResultPanel(), 1, 1);
            root.Add(cards, 1);
            ContentPanel.Children.Add(root);
        }

        private Control BuildContactPanel()
        {
            Grid layout = Ui.Grid("56,120,34,34,115,38,*");
            layout.Add(lblPracticeName);
            layout.Add(new ScrollViewer { Content = lblPracticeDetails }, 1);
            layout.Add(lnkPhone, 2);
            layout.Add(lnkWebsite, 3);
            layout.Add(CreatePracticeTaskLinks(Accent), 4);
            btnToggleGuide.Click += (_, _) => ToggleGuide();
            layout.Add(btnToggleGuide, 5);
            guidePanel.IsVisible = false;
            guidePanel.Text =
                "Guten Tag, ich rufe wegen einer ADHS-Diagnostik bzw. ADHS-Behandlung im Erwachsenenalter an.\r\n\r\n" +
                "Fragen:\r\n" +
                "- Nehmen Sie aktuell neue Patientinnen und Patienten auf?\r\n" +
                "- Bieten Sie ADHS-Diagnostik im Erwachsenenalter an?\r\n" +
                "- Wie lang ist die ungefähre Wartezeit?\r\n" +
                "- Werden gesetzlich Versicherte, privat Versicherte oder Selbstzahler aufgenommen?\r\n" +
                "- Werden vorab Unterlagen benötigt?\r\n" +
                "- Gibt es feste Telefonzeiten oder eine bessere Erreichbarkeit?";
            layout.Add(guidePanel, 6);

            Control card = CreateTaskCard("Kontaktdaten", Accent, layout, surfaceColor: Surface);
            card.Margin = new Thickness(0, 0, TaskSectionGap, 0);
            return card;
        }

        private Control BuildNotesPanel()
        {
            txtNotes.LostFocus += (_, _) =>
            {
                if (IsResultSelected("Unterlagen erforderlich")) HighlightSaveButton();
            };
            Control card = CreateTaskCard("Gesprächsnotiz", Neutral, txtNotes);
            card.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            return card;
        }

        private Control BuildResultPanel()
        {
            Grid layout = Ui.Grid("142,*,48");
            string[] resultOptions = GetResultOptions();
            for (int index = 0; index < resultOptions.Length; index++)
            {
                string result = resultOptions[index];
                Button tile = Ui.Tile(result);
                tile.FontSize = 12;
                tile.Click += (_, _) => SelectResult(result);
                _resultButtons.Add(tile);
                Ui.AddTaskTile(resultTilePanel, tile, index % 5, index / 5);
            }

            btnSaveResult.Click += (_, _) => _ = SaveResultAsync();
            layout.Add(resultTilePanel);
            layout.Add(new ScrollViewer { Content = dynamicPanel }, 1);
            layout.Add(btnSaveResult, 2);
            return CreateTaskCard("Ergebnis", Neutral, layout);
        }

        private static string[] GetResultOptions() => new[]
        {
            "Nicht erreicht", "Erneut versuchen", "Rückruf vereinbart", "Warteliste", "Termin erhalten",
            "Unterlagen erforderlich", "Absage", "Ungeeignet", "E-Mail-Adresse erhalten", "Ergebnis unklar"
        };

        private static TextBlock CreateSectionLabel(string text) => Ui.Text(text, wrap: false);

        private void LoadData()
        {
            Dictionary<string, PracticeEntry> practicesById = _practiceDataStore.LoadPractices()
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
            btnPrevious.IsEnabled = hasRows && _currentIndex > 0;
            btnNext.IsEnabled = hasRows && _currentIndex < _rows.Count - 1;
            btnSkip.IsEnabled = hasRows && _rows.Count > 1;
            bool canWork = hasRows && CanWorkOnTask(_rows[_currentIndex].Task);
            btnSaveResult.IsEnabled = canWork;
            btnPauseCurrent.IsEnabled = canWork;
            foreach (Button button in _resultButtons) button.IsEnabled = canWork;
            txtNotes.IsReadOnly = !canWork;

            if (!hasRows)
            {
                lblPosition.Text = "0 von 0";
                lblPracticeName.Text = "Keine fällige Telefonaufgabe";
                lblPracticeDetails.Text = "Aktuell ist keine telefonische Erstkontakt-Aufgabe fällig.";
                lnkPhone.Text = "";
                lnkWebsite.Text = "";
                txtNotes.Text = "";
                ShowPracticeTasks(null);
                SelectResult("");
                dynamicPanel.Children.Clear();
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];
            PracticeEntry? practice = row.Practice;
            lblPosition.Text = $"{_currentIndex + 1} von {_rows.Count}";
            lblPracticeName.Text = GetPracticeName(row);
            lblPracticeDetails.Text =
                $"{practice?.Typ ?? ""}\r\n{practice?.Strasse ?? ""}\r\n{FormatLocation(practice)}\r\n" +
                $"Quelle: {practice?.Quelle ?? row.Task.Source}\r\nFällig: {row.Task.DueDateText}";
            lnkPhone.Text = string.IsNullOrWhiteSpace(practice?.Telefon) ? "Telefon: -" : "Telefon: " + practice.Telefon;
            lnkWebsite.Text = string.IsNullOrWhiteSpace(practice?.Website) ? "Website: -" : "Website: " + practice.Website;
            txtNotes.Text = row.Task.Notes;
            ShowPracticeTasks(row.Task, practice);
            SelectResult("");
        }

        private void MoveTo(int index)
        {
            if (_rows.Count == 0) return;
            _currentIndex = Math.Clamp(index, 0, _rows.Count - 1);
            ShowCurrentTask();
        }

        private void PauseCurrentTask()
        {
            if (_rows.Count == 0 || !CanWorkOnTask(_rows[_currentIndex].Task)) return;
            TaskPracticeRow row = _rows[_currentIndex];
            DateTime resumeAt = DateTime.Today.AddDays(GetPhoneRetryDays());
            string note = (txtNotes.Text ?? "").Trim();
            row.Task.DueAt = resumeAt.Date;
            row.Task.Status = PracticeTaskStatus.Waiting;
            row.Task.Notes = AppendNote(row.Task.Notes, CombineNotes($"Telefonische Erstkontaktaufgabe pausiert bis {resumeAt:dd.MM.yyyy}.", note));
            _taskStore.Save(row.Task);
            SavePracticeNote(row.Practice, note, "Telefonischen Erstkontakt fortsetzen", resumeAt);
            LoadData();
        }

        private void MoveToRandomContact()
        {
            if (_rows.Count <= 1) return;
            int nextIndex;
            do nextIndex = _random.Next(_rows.Count);
            while (nextIndex == _currentIndex);
            MoveTo(nextIndex);
        }

        private void OnKeyDown(object? sender, KeyEventArgs e)
        {
            if (FocusManager?.GetFocusedElement() is TextBox) return;
            if (e.Key == Key.Left) { MoveTo(_currentIndex - 1); e.Handled = true; }
            else if (e.Key == Key.Right) { MoveTo(_currentIndex + 1); e.Handled = true; }
        }

        private void ToggleGuide()
        {
            guidePanel.IsVisible = !guidePanel.IsVisible;
            btnToggleGuide.Content = guidePanel.IsVisible ? "Leitfaden ausblenden" : "Leitfaden anzeigen";
        }

        private void UpdateDynamicFields()
        {
            ResetStepHighlight();
            dynamicPanel.Children.Clear();

            if (IsResultSelected("Nicht erreicht") || IsResultSelected("Erneut versuchen"))
            {
                dtpFollowUp = new DateTimeInput(DateTime.Today.AddDays(GetPhoneRetryDays()));
                dynamicPanel.Children.Add(CreateLabeledEditor("Erneut versuchen am", dtpFollowUp));
                HighlightSaveButton();
                return;
            }

            if (IsResultSelected("Rückruf vereinbart"))
            {
                dtpFollowUp = new DateTimeInput(DateTime.Now.AddDays(1));
                dtpFollowUp.ValueChanged += (_, _) => HighlightSaveButton();
                dynamicPanel.Children.Add(CreateLabeledEditor("Rückruf am", dtpFollowUp));
                HighlightEditorStep(dtpFollowUp);
                return;
            }

            if (IsResultSelected("Warteliste"))
            {
                Grid layout = Ui.Grid("34,34", "120,90,120,*");
                numWaitingWeeks = CreateWaitingNumberInput(0, 104);
                numWaitingMonths = CreateWaitingNumberInput(0, 60);
                numWaitingWeeks.ValueChanged += (_, _) => HighlightSaveButton();
                numWaitingMonths.ValueChanged += (_, _) => HighlightSaveButton();
                RadioButton byPhone = new() { Content = "telefonisch nachfragen", IsChecked = true, GroupName = "waitingFollowUp" };
                rbWaitingFollowUpByMail = new RadioButton { Content = "per Mail nachfragen", GroupName = "waitingFollowUp" };
                layout.Add(CreateSectionLabel("Wartezeit Wochen"));
                layout.Add(numWaitingWeeks, 0, 1);
                layout.Add(CreateSectionLabel("Monate"), 0, 2);
                layout.Add(numWaitingMonths, 0, 3);
                layout.Add(CreateSectionLabel("Nachfassen"), 1, 0);
                layout.Add(byPhone, 1, 1, columnSpan: 2);
                layout.Add(rbWaitingFollowUpByMail, 1, 3);
                dynamicPanel.Children.Add(new Border { Child = layout, Padding = new Thickness(4) });
            }

            if (IsResultSelected("Termin erhalten"))
            {
                dtpAppointment = new DateTimeInput(DateTime.Now.AddDays(14));
                dtpAppointment.ValueChanged += (_, _) => HighlightSaveButton();
                txtAppointmentNotes = Ui.MultiLineBox();
                txtAppointmentNotes.MinHeight = 80;
                dynamicPanel.Children.Add(CreateLabeledEditor("Termin am", dtpAppointment, required: true));
                dynamicPanel.Children.Add(CreateSectionLabel("Terminnotiz"));
                dynamicPanel.Children.Add(txtAppointmentNotes);
            }

            if (IsResultSelected("Unterlagen erforderlich")) EnsureDocumentQuestionInNotes();

            if (IsResultSelected("E-Mail-Adresse erhalten"))
            {
                txtEmail = new TextBox();
                txtEmail.TextChanged += (_, _) =>
                {
                    if (!string.IsNullOrWhiteSpace(txtEmail.Text)) HighlightSaveButton();
                };
                dynamicPanel.Children.Add(CreateLabeledEditor("E-Mail-Adresse", txtEmail, required: true));
            }

            if (IsResultSelected("Termin erhalten") && dtpAppointment != null) HighlightEditorStep(dtpAppointment);
            else if (IsResultSelected("E-Mail-Adresse erhalten") && txtEmail != null) HighlightEditorStep(txtEmail);
            else if (IsResultSelected("Warteliste") && numWaitingWeeks != null) HighlightEditorStep(numWaitingWeeks);
            else if (IsResultSelected("Unterlagen erforderlich")) HighlightEditorStep(txtNotes);
            else if (_selectedResults.Count > 0) HighlightSaveButton();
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
                if (!_selectedResults.Add(result)) _selectedResults.Remove(result);
            }

            foreach (Button button in _resultButtons)
                Ui.SetTileSelected(button, IsResultSelected(Ui.GetTileText(button)));

            UpdateDynamicFields();
        }

        private bool IsResultSelected(string result) => _selectedResults.Contains(result);

        private static bool IsExclusiveResult(string result) => result is
            "Nicht erreicht" or "Erneut versuchen" or "Rückruf vereinbart" or "Termin erhalten" or
            "Absage" or "Ungeeignet" or "Ergebnis unklar";

        private static NumericUpDown CreateWaitingNumberInput(int minimum, int maximum) => new()
        {
            Width = 84, Minimum = minimum, Maximum = maximum, Value = 0, Increment = 1, FormatString = "0",
            HorizontalAlignment = HorizontalAlignment.Left, HorizontalContentAlignment = HorizontalAlignment.Right
        };

        private void HighlightEditorStep(Control editor)
        {
            Control target = editor.Parent as Control ?? editor;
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
            _highlightedControl = control;
            switch (control)
            {
                case TemplatedControl templated: templated.Background = HighlightBrush; break;
                case Panel panel: panel.Background = HighlightBrush; break;
                case Border border: border.Background = HighlightBrush; break;
            }
        }

        private void ResetStepHighlight()
        {
            switch (_highlightedControl)
            {
                case TemplatedControl templated: templated.ClearValue(TemplatedControl.BackgroundProperty); break;
                case Panel panel: panel.ClearValue(Panel.BackgroundProperty); break;
                case Border border: border.ClearValue(Border.BackgroundProperty); break;
            }
            _highlightedControl = null;
        }

        private void EnsureDocumentQuestionInNotes()
        {
            string prompt = DateTime.Today.ToString("dd.MM.yyyy") + " Welche Unterlagen";
            string text = txtNotes.Text ?? "";
            if (!text.Contains(prompt, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(text))
                    text += text.EndsWith("\r\n", StringComparison.Ordinal) || text.EndsWith("\n", StringComparison.Ordinal) ? "\r\n" : "\r\n\r\n";
                text += prompt + "\r\n";
                txtNotes.Text = text;
            }

            int promptIndex = text.LastIndexOf(prompt, StringComparison.OrdinalIgnoreCase);
            int cursorIndex = promptIndex >= 0 ? Math.Min(text.Length, promptIndex + prompt.Length + 2) : text.Length;
            txtNotes.Focus();
            txtNotes.CaretIndex = cursorIndex;
        }

        private static Control CreateLabeledEditor(string labelText, Control editor, bool required = false)
        {
            Grid layout = Ui.Grid("Auto", "150,*");
            layout.MinHeight = 34;
            if (required)
            {
                TextBlock label = Ui.RequiredLabel(labelText);
                label.FontWeight = FontWeight.Bold;
                layout.Add(label);
            }
            else layout.Add(CreateSectionLabel(labelText));
            layout.Add(editor, 0, 1);
            return layout;
        }

        private async Task SaveResultAsync()
        {
            if (_rows.Count == 0 || !CanWorkOnTask(_rows[_currentIndex].Task)) return;
            if (_selectedResults.Count == 0)
            {
                await Dialogs.ShowAsync(this, "Bitte wähle zuerst mindestens ein Ergebnis aus.", "Ergebnis fehlt");
                return;
            }

            TaskPracticeRow row = _rows[_currentIndex];
            if (IsResultSelected("E-Mail-Adresse erhalten") && txtEmail != null)
            {
                string email = (txtEmail.Text ?? "").Trim();
                if (string.IsNullOrWhiteSpace(email))
                {
                    await Dialogs.ShowAsync(this, "Bitte trage die erhaltene E-Mail-Adresse ein.", "E-Mail fehlt");
                    return;
                }
                if (!IsPlausibleEmailAddress(email))
                {
                    await Dialogs.ShowAsync(this, "Die E-Mail-Adresse wirkt nicht plausibel. Bitte prüfe Schreibweise, @-Zeichen und Domain.", "E-Mail prüfen");
                    HighlightEditorStep(txtEmail);
                    return;
                }
            }

            if (IsResultSelected("Warteliste") && rbWaitingFollowUpByMail?.IsChecked == true &&
                string.IsNullOrWhiteSpace(row.Practice?.Email) &&
                (!IsResultSelected("E-Mail-Adresse erhalten") || string.IsNullOrWhiteSpace(txtEmail?.Text)))
            {
                await Dialogs.ShowAsync(this, "Für das Nachfassen per Mail fehlt noch eine E-Mail-Adresse.", "E-Mail fehlt");
                return;
            }

            try
            {
                ApplyResult(row);
            }
            catch (Exception error)
            {
                await Dialogs.ShowAsync(this, error.Message, "Ergebnis speichern", DialogIcon.Warning);
            }
            LoadData();
        }

        private void ApplyResult(TaskPracticeRow row)
        {
            PracticeEntry? practice = row.Practice;
            string note = (txtNotes.Text ?? "").Trim();
            if (note.Length == 0) note = string.Join(", ", GetResultOptions().Where(IsResultSelected));
            string todayText = DateTime.Today.ToString("dd.MM.yyyy");

            if (IsResultSelected("Nicht erreicht") || IsResultSelected("Erneut versuchen"))
            {
                DateTime retryAt = dtpFollowUp!.Value;
                row.Task.DueAt = retryAt.Date;
                row.Task.Status = PracticeTaskStatus.Waiting;
                row.Task.Notes = AppendNote(note, $"Telefonisch erneut versuchen am {retryAt:dd.MM.yyyy}.");
                _taskStore.Save(row.Task);
                SavePracticeNote(practice, note, "Telefonisch erneut versuchen", retryAt);
                return;
            }

            if (IsResultSelected("Rückruf vereinbart"))
            {
                DateTime callbackAt = dtpFollowUp!.Value;
                _taskStore.AddIfNoOpenTask(CreateTaskFromPhone(row, PracticeTaskTypes.PhoneCallback, "Telefonischer Rückruf", "Rückruf wie telefonisch vereinbart durchführen.", "Telefon", callbackAt, 75, 4, "PhoneCallback", false, false));
                _taskStore.DeleteTask(row.Task.Id);
                SavePracticeNote(practice, note, "Rückruf vereinbart", callbackAt);
                return;
            }

            if (IsResultSelected("Termin erhalten"))
            {
                DateTime appointmentAt = dtpAppointment!.Value;
                string appointmentNote = (txtAppointmentNotes?.Text ?? "").Trim();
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
                practice.Email = (txtEmail?.Text ?? "").Trim();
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
                bool byMail = rbWaitingFollowUpByMail?.IsChecked == true;
                if (byMail)
                {
                    _taskStore.AddIfNoOpenTask(CreateTaskFromPhone(row, PracticeTaskTypes.FollowUpWaitingList, "Warteliste per Mail nachfassen", "Warteliste telefonisch bestätigt. Nachfassen per Mail.", "Mail", nextCheck, 62, 5, "MailFollowUp", true, true));
                    resultNotes.Add($"Warteliste telefonisch bestätigt. Nachfassen per Mail am {nextCheck:dd.MM.yyyy}.");
                }
                else
                {
                    _taskStore.AddIfNoOpenTask(CreateTaskFromPhone(row, PracticeTaskTypes.PhoneCallback, "Warteliste telefonisch nachfragen", "Warteliste telefonisch bestätigt. Telefonisch nachfragen.", "Telefon", nextCheck, 70, 4, "PhoneCallback", false, true));
                    resultNotes.Add($"Warteliste telefonisch bestätigt. Telefonisch nachfragen am {nextCheck:dd.MM.yyyy}.");
                }

                if (practice != null && !string.IsNullOrWhiteSpace(waitingTimeText)) practice.WartezeitOderTermin = waitingTimeText;
                status = "Warteliste";
                if (!IsResultSelected("Unterlagen erforderlich"))
                {
                    nextAction = byMail ? "Warteliste per Mail nachfassen" : "Warteliste telefonisch nachfassen";
                    nextDate = nextCheck;
                }
                if (!string.IsNullOrWhiteSpace(waitingTimeText)) resultNotes.Add(waitingTimeText);
            }

            if (IsResultSelected("E-Mail-Adresse erhalten") && !IsResultSelected("Unterlagen erforderlich") && !IsResultSelected("Warteliste"))
            {
                _taskStore.AddIfNoOpenTask(CreateTaskFromPhone(row, PracticeTaskTypes.FirstContactMail, "Erstkontakt per Mail", "E-Mail-Adresse wurde telefonisch ermittelt.", "Mail", DateTime.Today, 55, 6, "MailFirstContact", true, false));
                status = "Neu";
                nextAction = "Erstkontakt per Mail";
                nextDate = DateTime.Today;
            }

            _taskStore.DeleteTask(row.Task.Id);
            SavePracticeStatus(practice, status, todayText, nextAction, nextDate, CombineNotes(new[] { note }.Concat(resultNotes).ToArray()));
        }

        private PracticeTask CreateTaskFromPhone(TaskPracticeRow row, string type, string title, string description, string channel,
            DateTime dueAt, int priorityBase, int displayLane, string colorKey, bool isAutomated, bool isFollowUp)
        {
            string practiceName = GetPracticeName(row);
            return new PracticeTask
            {
                PracticeId = row.Task.PracticeId, PracticeName = practiceName, Type = type, Title = title,
                Description = description, Status = PracticeTaskStatus.Open, Channel = channel, DueAt = dueAt,
                CreatedAt = DateTime.Now, PriorityBase = priorityBase, DisplayLane = displayLane, ColorKey = colorKey,
                IsAutomated = isAutomated, IsFollowUp = isFollowUp, Source = "Erstkontakt Telefon",
                CalendarExportEnabled = true, DurationMinutes = channel == "Termin" ? 60 : 30,
                CalendarTitle = title, CalendarDescription = practiceName
            };
        }

        private void SavePracticeNote(PracticeEntry? practice, string note, string nextAction, DateTime nextDate) =>
            SavePracticeStatus(practice, practice?.Status ?? "Neu", "", nextAction, nextDate, note);

        private void SavePracticeStatus(PracticeEntry? practice, string status, string lastRequestDate, string nextAction, DateTime? nextDate, string note)
        {
            if (practice == null) return;
            practice.Status = status;
            practice.NaechsteAktion = nextAction;
            practice.WiedervorlageAm = nextDate.HasValue ? nextDate.Value.ToString("dd.MM.yyyy") : "";
            if (!string.IsNullOrWhiteSpace(lastRequestDate))
            {
                if (string.IsNullOrWhiteSpace(practice.ErsteAnfrageAm)) practice.ErsteAnfrageAm = lastRequestDate;
                practice.LetzteAnfrageAm = lastRequestDate;
            }
            if (!string.IsNullOrWhiteSpace(note)) practice.Notizen = AppendNote(practice.Notizen, "Telefonnotiz: " + note);
            _practiceDataStore.SavePractices(new[] { practice });
        }

        private int GetPhoneRetryDays() => Math.Clamp(_settingsStore.Load().Workflow.PhoneRetryDays, 1, 365);

        private string FormatWaitingTimeText()
        {
            int weeks = (int)(numWaitingWeeks?.Value ?? 0);
            int months = (int)(numWaitingMonths?.Value ?? 0);
            List<string> parts = new();
            if (weeks > 0) parts.Add(weeks == 1 ? "1 Woche" : $"{weeks} Wochen");
            if (months > 0) parts.Add(months == 1 ? "1 Monat" : $"{months} Monate");
            return parts.Count == 0 ? "" : "Wartezeit: " + string.Join(", ", parts);
        }

        private static bool IsPlausibleEmailAddress(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || email.Contains(' ') || email.Contains('\r') || email.Contains('\n')) return false;
            try
            {
                System.Net.Mail.MailAddress address = new(email);
                string domain = address.Host;
                return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase) &&
                    domain.Contains('.') && !domain.StartsWith(".", StringComparison.Ordinal) && !domain.EndsWith(".", StringComparison.Ordinal);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static string AppendNote(string existingNotes, string note)
        {
            string stamp = DateTime.Now.ToString("dd.MM.yyyy HH:mm");
            return string.IsNullOrWhiteSpace(existingNotes) ? $"{stamp}: {note}" : existingNotes.Trim() + "\r\n" + $"{stamp}: {note}";
        }

        private static string CombineNotes(params string[] notes) =>
            string.Join("\r\n", notes.Where(value => !string.IsNullOrWhiteSpace(value)));

        private static string GetPracticeName(TaskPracticeRow row) =>
            !string.IsNullOrWhiteSpace(row.Practice?.Name) ? row.Practice.Name : row.Task.PracticeName;

        private static string FormatLocation(PracticeEntry? practice) => practice == null ? "" :
            string.Join(" ", new[] { practice.PLZ, practice.Ort }.Where(part => !string.IsNullOrWhiteSpace(part)));

        private sealed record TaskPracticeRow(PracticeTask Task, PracticeEntry? Practice);
    }
}
