using System.Globalization;
using System.Net.Mail;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MimeKit;

namespace TherapieTerminPlaner
{
    internal sealed class AppointmentAttendanceTaskWindow : TaskWorkWindowBase
    {
        private static readonly Color Accent = Color.FromRgb(83, 176, 112);
        private static readonly string[] FormatNames = { "Noch offen", "Vor Ort", "Online (Video)" };
        private readonly PracticeTaskStore _taskStore = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly MailService _mailService = new();
        private readonly MailHistoryStore _mailHistoryStore = new();
        private readonly ListBox _appointments = new();
        private readonly List<AppointmentRow> _rows = new();
        private readonly ComboBox _format = new() { ItemsSource = FormatNames, HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly TextBlock _saveStatus = Ui.Text("", wrap: false, ellipsis: true);
        private readonly Button _sendChecklist = new() { Content = "Checkliste senden", Width = 160, IsEnabled = false };
        private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
        private readonly List<ChecklistField> _fields = new();
        private readonly StackPanel _checklistFields = new() { Spacing = 4, IsEnabled = false };
        private AppointmentRow? _selectedAppointment;
        private bool _updatingSelection;
        private bool _dirty;
        private bool _sending;

        public AppointmentAttendanceTaskWindow(string? initialTaskId = null) : base("Termin wahrnehmen", initialTaskId)
        {
            ConfigureWideTaskWindow(805, 690);
            LoadAppointments();
            BuildLayout();

            _saveTimer.Tick += (_, _) => SavePreparation();
            _appointments.SelectionChanged += (_, _) => SelectAppointment();
            _format.SelectionChanged += (_, _) => ScheduleSave();
            _sendChecklist.Click += async (_, _) => await SendChecklistAsync();
            AddBottomActionButton(_sendChecklist);
            Closing += (_, e) => { if (_sending || !SavePreparation()) e.Cancel = true; };
            Closed += (_, _) => _saveTimer.Stop();
            if (_rows.Count > 0) _appointments.SelectedIndex = 0;
            SelectAppointment();
        }

        private void LoadAppointments()
        {
            DateTime today = DateTime.Today;
            List<PracticeTask> appointments = LoadTasksForWorkList(_taskStore, _ => true)
                .Where(task => task.Type == PracticeTaskTypes.AttendAppointment)
                .OrderBy(task => task.DueAt is { } date && date.Date < today)
                .ThenBy(task => task.DueAt ?? DateTime.MaxValue)
                .ThenBy(task => task.PracticeName)
                .ToList();
            var practices = new PracticeDataStore().LoadPractices()
                .ToDictionary(practice => practice.Id, StringComparer.OrdinalIgnoreCase);

            foreach (PracticeTask appointment in appointments)
            {
                practices.TryGetValue(appointment.PracticeId, out PracticeEntry? practice);
                string city = JoinPresent(" ", practice?.PLZ, practice?.Ort);
                string address = JoinPresent(", ", practice?.Strasse, city);
                string contact = JoinPresent("\r\n", practice?.Telefon, practice?.Email);
                string name = practice?.Name ?? appointment.PracticeName;
                AppointmentRow row = new(appointment, name, FormatAppointment(appointment, practice), contact, address,
                    FormatRestDays(appointment.DueAt, today));
                _rows.Add(row);
            }

            _appointments.ItemsSource = _rows;
            _appointments.ItemTemplate = new FuncDataTemplate<AppointmentRow>((row, _) =>
            {
                if (row == null) return new TextBlock();
                Grid grid = Ui.Grid("Auto", "126,*");
                grid.Margin = new Thickness(0, 4);
                grid.Add(Ui.Text(JoinPresent("\n", row.Date, row.RestDays)));
                TextBlock details = Ui.Text(JoinPresent("\n", row.Name, row.Contact, row.Address));
                grid.Add(details, 0, 1);
                return grid;
            });
        }

        private void BuildLayout()
        {
            Grid layout = Ui.Grid("*", "42*,58*");
            Control appointmentList = _rows.Count == 0
                ? new TextBlock { Text = "Keine offenen Termine.", VerticalAlignment = VerticalAlignment.Top }
                : WithHeader(_appointments);
            Control appointmentCard = CreateTaskCard("Anstehende Termine", Accent, appointmentList, emphasized: true);
            appointmentCard.Margin = new Thickness(0, 0, TaskSectionGap, 0);
            layout.Add(appointmentCard);
            layout.Add(CreateTaskCard("Checkliste zur Vorbereitung", Accent, BuildChecklist()), 0, 1);
            ContentPanel.Children.Add(layout);
        }

        private static Control WithHeader(Control list)
        {
            Grid header = Ui.Grid("32", "126,*");
            header.Background = Ui.TintBrush(Color.FromRgb(235, 244, 238), 24);
            header.Add(Ui.Text("Termin / Resttage")).Margin = new Thickness(6, 0);
            header.Add(Ui.Text("Praxis, Kontakt, Adresse"), 0, 1).Margin = new Thickness(6, 0);
            Grid grid = Ui.Grid("Auto,*");
            grid.Add(header);
            grid.Add(list, 1);
            return grid;
        }

        private Control BuildChecklist()
        {
            Grid formatRow = Ui.Grid("Auto", "Auto,*");
            formatRow.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            formatRow.Add(Ui.Text("Terminformat")).Margin = new Thickness(0, 0, 10, 0);
            formatRow.Add(_format, 0, 1);
            _format.SelectedIndex = 0;
            _checklistFields.Children.Add(formatRow);
            AddChecklistField("questions", "Eigene Fragen notiert", "Welche Fragen möchte ich stellen?", 58);
            AddChecklistField("documents", "Unterlagen vorbereitet", "Welche Unterlagen brauche ich?", 52);
            AddChecklistField("location", "Adresse und Treffpunkt bekannt");
            AddChecklistField("route", "Anfahrt geplant", "Wie komme ich hin?");
            AddChecklistField("video", "Link oder Einladung zum Videotermin vorhanden", "Meeting-Link oder Hinweise zur Einladung");

            Grid layout = Ui.Grid("*,26");
            layout.Add(new ScrollViewer { Content = _checklistFields });
            layout.Add(_saveStatus, 1);
            return layout;
        }

        private void AddChecklistField(string key, string title, string? prompt = null, double detailsHeight = 42)
        {
            CheckBox check = new() { Content = title };
            check.IsCheckedChanged += (_, _) => ScheduleSave();
            _checklistFields.Children.Add(check);
            TextBox? detail = null;
            if (prompt != null)
            {
                detail = new TextBox
                {
                    Watermark = prompt, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                    MinHeight = detailsHeight, Margin = new Thickness(20, 0, 0, 8)
                };
                detail.TextChanged += (_, _) => ScheduleSave();
                _checklistFields.Children.Add(detail);
            }
            _fields.Add(new ChecklistField(key, title, check, detail));
        }

        private void SelectAppointment()
        {
            if (_updatingSelection || _appointments.SelectedItem is not AppointmentRow next || next == _selectedAppointment)
            {
                return;
            }

            _updatingSelection = true;
            try
            {
                if (!SavePreparation())
                {
                    RestoreSelection();
                    return;
                }

                AppointmentPreparation preparation = _taskStore.LoadAppointmentPreparation(next.Task.Id);
                _format.SelectedIndex = Enum.IsDefined(preparation.Format) ? (int)preparation.Format : 0;
                foreach (ChecklistField field in _fields)
                {
                    preparation.Items.TryGetValue(field.Key, out AppointmentPreparationItem? item);
                    field.Check.IsChecked = item?.Done == true;
                    if (field.Details != null) field.Details.Text = item?.Details ?? "";
                }
                _selectedAppointment = next;
                _checklistFields.IsEnabled = true;
                _sendChecklist.IsEnabled = true;
                SetStatus("");
            }
            catch (Exception error)
            {
                RestoreSelection();
                SetStatus("Checkliste konnte nicht geladen werden.", isError: true);
                _ = Dialogs.ShowAsync(this, error.Message, "Checkliste laden", DialogIcon.Warning);
            }
            finally
            {
                _updatingSelection = false;
            }
        }

        private void RestoreSelection()
        {
            AppointmentRow? selected = _selectedAppointment;
            if (selected == null) return;
            Dispatcher.UIThread.Post(() =>
            {
                if (selected != _selectedAppointment) return;
                _updatingSelection = true;
                _appointments.SelectedItem = selected;
                _updatingSelection = false;
            });
        }

        private void ScheduleSave()
        {
            if (_updatingSelection || _selectedAppointment == null) return;
            _dirty = true;
            _saveTimer.Stop();
            _saveTimer.Start();
            SetStatus("Wird gespeichert …");
        }

        private AppointmentPreparation ReadPreparation() => new()
        {
            Format = (AppointmentFormat)Math.Max(0, _format.SelectedIndex),
            Items = _fields.ToDictionary(field => field.Key,
                field => new AppointmentPreparationItem(field.Check.IsChecked == true, field.Details?.Text ?? ""))
        };

        private bool SavePreparation()
        {
            _saveTimer.Stop();
            if (!_dirty || _selectedAppointment == null) return true;
            try
            {
                _taskStore.SaveAppointmentPreparation(_selectedAppointment.Task.Id, ReadPreparation());
                _dirty = false;
                SetStatus("Checkliste gespeichert");
                return true;
            }
            catch (Exception)
            {
                SetStatus("Speichern fehlgeschlagen. Bitte erneut versuchen.", isError: true);
                return false;
            }
        }

        private async Task SendChecklistAsync()
        {
            if (_sending || _selectedAppointment is not AppointmentRow appointment || !SavePreparation()) return;

            _sending = true;
            BottomActionPanel.IsEnabled = false;
            ContentPanel.IsEnabled = false;
            SetStatus("Checkliste wird gesendet …");
            bool accepted = false;
            try
            {
                MailSettings settings = _settingsStore.Load().Mail;
                if (!MailAddress.TryCreate(settings.CalendarExportRecipient, out MailAddress? recipient))
                {
                    throw new InvalidOperationException("Trage unter Einstellungen → Mail bei „Kalenderexport an“ eine gültige E-Mail-Adresse ein.");
                }

                string password = MailService.GetConfiguredSmtpPassword(settings);
                AppointmentPreparation preparation = ReadPreparation();
                string subject = $"Terminvorbereitung – {appointment.Name} ({appointment.Date})";
                using MimeMessage message = _mailService.CreateMessage(settings, recipient.DisplayName, recipient.Address,
                    subject, BuildChecklistMail(appointment, preparation));
                await _mailService.SendMessageAsync(settings, password, message);
                accepted = true;
                _mailHistoryStore.RecordSentMail(null, message, "Terminvorbereitung", DateTime.Now);
                SetStatus($"Checkliste an {recipient.Address} gesendet.");
            }
            catch (Exception error)
            {
                SetStatus(accepted ? "Checkliste gesendet, Ablage im Verlauf fehlgeschlagen." :
                    "Checkliste konnte nicht gesendet werden.", isError: true);
                await Dialogs.ShowAsync(this, error.Message, "Checkliste senden", DialogIcon.Warning);
            }
            finally
            {
                _sending = false;
                BottomActionPanel.IsEnabled = true;
                ContentPanel.IsEnabled = true;
            }
        }

        private string BuildChecklistMail(AppointmentRow appointment, AppointmentPreparation preparation)
        {
            StringBuilder body = new();
            body.AppendLine(JoinPresent("\r\n", appointment.Name, appointment.Date, appointment.Contact, appointment.Address));
            body.AppendLine($"Terminformat – {FormatNames[(int)preparation.Format]}");
            body.AppendLine();
            body.AppendLine("Checkliste zur Vorbereitung");
            foreach (ChecklistField field in _fields)
            {
                AppointmentPreparationItem item = preparation.Items[field.Key];
                body.AppendLine((item.Done ? "[x] " : "[ ] ") + field.Title);
                if (!string.IsNullOrWhiteSpace(item.Details))
                {
                    body.AppendLine(item.Details.Trim());
                    body.AppendLine();
                }
            }
            return body.ToString().TrimEnd();
        }

        private void SetStatus(string text, bool isError = false)
        {
            _saveStatus.Text = text;
            _saveStatus.Foreground = isError ? Brushes.Firebrick : Ui.TextBrush;
        }

        private static string FormatRestDays(DateTime? appointment, DateTime today)
        {
            if (!appointment.HasValue) return "";
            int days = (appointment.Value.Date - today).Days;
            return days switch
            {
                0 => "Heute",
                1 => "Noch 1 Tag",
                -1 => "Vor 1 Tag",
                > 1 => $"Noch {days} Tage",
                _ => $"Vor {-days} Tagen"
            };
        }

        private static string JoinPresent(string separator, params string?[] values) =>
            string.Join(separator, values.Where(value => !string.IsNullOrWhiteSpace(value)));

        private static string FormatAppointment(PracticeTask task, PracticeEntry? practice)
        {
            if (task.DueAt is not DateTime date) return "–";
            if (task.DueAtIncludesTime) return date.ToString("dd.MM.yyyy HH:mm");
            if (DateTime.TryParseExact(practice?.WartezeitOderTermin, "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime legacyAppointment) && legacyAppointment.Date == date.Date)
            {
                return legacyAppointment.ToString("dd.MM.yyyy HH:mm");
            }
            return date.ToString("dd.MM.yyyy");
        }

        private sealed record ChecklistField(string Key, string Title, CheckBox Check, TextBox? Details);
        internal sealed record AppointmentRow(PracticeTask Task, string Name, string Date, string Contact, string Address, string RestDays);
    }
}
