using System.Globalization;
using System.Net.Mail;
using System.Text;
using MimeKit;

namespace TherapieTerminPlaner
{
    public class AppointmentAttendanceTaskForm : TaskWorkFormBase
    {
        private static readonly Color Accent = Color.FromArgb(83, 176, 112);
        private static readonly string[] FormatNames = ["Noch offen", "Vor Ort", "Online (Video)"];
        private readonly PracticeTaskStore _taskStore = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly MailService _mailService = new();
        private readonly MailHistoryStore _mailHistoryStore = new();
        private readonly DataGridView _appointments = new()
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            BackgroundColor = SystemColors.Window,
            ReadOnly = true,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal
        };
        private readonly ComboBox _format = new()
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Terminformat"
        };
        private readonly Label _saveStatus = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true
        };
        private readonly Button _sendChecklist = new() { Text = "Checkliste senden", Width = 160, Enabled = false };
        private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 350 };
        private readonly List<ChecklistField> _fields = new();
        private TableLayoutPanel _checklistFields = null!;
        private AppointmentRow? _selectedAppointment;
        private bool _updatingSelection;
        private bool _dirty;
        private bool _sending;

        public AppointmentAttendanceTaskForm(string? initialTaskId = null)
            : base("Termin wahrnehmen", initialTaskId)
        {
            ConfigureWideTaskWindow(805, 690);
            LoadAppointments();
            BuildLayout();

            _saveTimer.Tick += (_, _) => SavePreparation();
            _appointments.CurrentCellChanged += (_, _) => SelectAppointment();
            _format.SelectedIndexChanged += (_, _) => ScheduleSave();
            _sendChecklist.Click += async (_, _) => await SendChecklistAsync();
            AddBottomActionButton(_sendChecklist);
            FormClosing += (_, e) => { if (_sending || !SavePreparation()) e.Cancel = true; };
            Disposed += (_, _) =>
            {
                _saveTimer.Dispose();
                if (!_appointments.IsDisposed) _appointments.Dispose();
            };
            if (_appointments.Rows.Count > 0) _appointments.CurrentCell = _appointments.Rows[0].Cells[0];
            SelectAppointment();
        }

        private void LoadAppointments()
        {
            _appointments.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _appointments.DefaultCellStyle.Padding = new Padding(6);
            _appointments.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
            _appointments.DefaultCellStyle.SelectionBackColor = Color.FromArgb(221, 241, 228);
            _appointments.DefaultCellStyle.SelectionForeColor = SystemColors.ControlText;
            _appointments.EnableHeadersVisualStyles = false;
            _appointments.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _appointments.ColumnHeadersHeight = 32;
            Color columnHeader = Color.FromArgb(235, 244, 238);
            _appointments.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                Padding = new Padding(6, 0, 6, 0),
                BackColor = columnHeader,
                SelectionBackColor = columnHeader,
                SelectionForeColor = SystemColors.ControlText,
                Alignment = DataGridViewContentAlignment.MiddleLeft
            };
            _appointments.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Termin / Resttage", Width = 126, SortMode = DataGridViewColumnSortMode.NotSortable
            });
            _appointments.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Praxis, Kontakt, Adresse", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 120, SortMode = DataGridViewColumnSortMode.NotSortable
            });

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
                var row = new AppointmentRow(appointment, name, FormatAppointment(appointment, practice), contact, address);
                int index = _appointments.Rows.Add(JoinPresent("\r\n", row.Date, FormatRestDays(appointment.DueAt, today)),
                    JoinPresent("\r\n", row.Name, row.Contact, row.Address));
                _appointments.Rows[index].Tag = row;
            }
        }

        private void BuildLayout()
        {
            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
            Control appointmentList = _appointments.Rows.Count == 0
                ? new Label { Text = "Keine offenen Termine.", TextAlign = ContentAlignment.TopLeft }
                : _appointments;
            Control appointmentCard = CreateTaskCard("Anstehende Termine", Accent, appointmentList, emphasized: true);
            appointmentCard.Margin = new Padding(0, 0, TaskSectionGap, 0);
            layout.Controls.Add(appointmentCard, 0, 0);
            layout.Controls.Add(CreateTaskCard("Checkliste zur Vorbereitung", Accent, BuildChecklist()), 1, 0);
            ContentPanel.Controls.Add(layout);
        }

        private Control BuildChecklist()
        {
            TableLayoutPanel layout = new() { ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            Panel scroll = new() { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
            _checklistFields = new TableLayoutPanel
            {
                Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Enabled = false, Margin = Padding.Empty
            };
            _format.Items.AddRange(FormatNames);
            _format.SelectedIndex = 0;
            TableLayoutPanel formatRow = new()
            {
                Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 0, 0, TaskSectionGap)
            };
            formatRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            formatRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            formatRow.Controls.Add(new Label
            {
                Text = "Terminformat", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 10, 0)
            }, 0, 0);
            _format.Margin = Padding.Empty;
            formatRow.Controls.Add(_format, 1, 0);
            AddChecklistRow(formatRow, 34);
            AddChecklistField("questions", "Eigene Fragen notiert", "Welche Fragen möchte ich stellen?", 58);
            AddChecklistField("documents", "Unterlagen vorbereitet", "Welche Unterlagen brauche ich?", 52);
            AddChecklistField("location", "Adresse und Treffpunkt bekannt");
            AddChecklistField("route", "Anfahrt geplant", "Wie komme ich hin?");
            AddChecklistField("video", "Link oder Einladung zum Videotermin vorhanden", "Meeting-Link oder Hinweise zur Einladung");
            scroll.Controls.Add(_checklistFields);
            layout.Controls.Add(scroll, 0, 0);
            layout.Controls.Add(_saveStatus, 0, 1);
            return layout;
        }

        private void AddChecklistField(string key, string title, string? prompt = null, int detailsHeight = 42)
        {
            CheckBox check = new() { Text = title, Dock = DockStyle.Fill, Margin = Padding.Empty };
            check.CheckedChanged += (_, _) => ScheduleSave();
            AddChecklistRow(check, 28);
            TextBox? detail = null;
            if (prompt != null)
            {
                detail = new TextBox
                {
                    AccessibleName = prompt, PlaceholderText = prompt, Multiline = true, ScrollBars = ScrollBars.Vertical,
                    Dock = DockStyle.Fill, Margin = new Padding(20, 0, 0, 8)
                };
                detail.TextChanged += (_, _) => ScheduleSave();
                AddChecklistRow(detail, detailsHeight);
            }
            _fields.Add(new ChecklistField(key, check, detail));
        }

        private void AddChecklistRow(Control control, int height)
        {
            int row = _checklistFields.RowCount;
            _checklistFields.RowCount++;
            _checklistFields.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            _checklistFields.Controls.Add(control, 0, row);
        }

        private void SelectAppointment()
        {
            if (_updatingSelection || _appointments.CurrentRow?.Tag is not AppointmentRow next || next == _selectedAppointment)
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
                    field.Check.Checked = item?.Done == true;
                    if (field.Details != null) field.Details.Text = item?.Details ?? "";
                }
                _selectedAppointment = next;
                _checklistFields.Enabled = true;
                _sendChecklist.Enabled = true;
                SetStatus("");
            }
            catch (Exception error)
            {
                RestoreSelection();
                SetStatus("Checkliste konnte nicht geladen werden.", isError: true);
                MessageBox.Show(this, error.Message, "Checkliste laden", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _updatingSelection = false;
            }
        }

        private void RestoreSelection()
        {
            AppointmentRow? selected = _selectedAppointment;
            if (selected == null || !_appointments.IsHandleCreated) return;
            _appointments.BeginInvoke(() =>
            {
                if (IsDisposed || selected != _selectedAppointment) return;
                DataGridViewRow? previous = _appointments.Rows.Cast<DataGridViewRow>()
                    .FirstOrDefault(row => row.Tag is AppointmentRow item && item == selected);
                if (previous != null) _appointments.CurrentCell = previous.Cells[0];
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
            Format = (AppointmentFormat)_format.SelectedIndex,
            Items = _fields.ToDictionary(field => field.Key,
                field => new AppointmentPreparationItem(field.Check.Checked, field.Details?.Text ?? ""))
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
            BottomActionPanel.Enabled = false;
            ContentPanel.Enabled = false;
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
                MessageBox.Show(this, error.Message, "Checkliste senden", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                _sending = false;
                BottomActionPanel.Enabled = true;
                ContentPanel.Enabled = true;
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
                body.AppendLine((item.Done ? "[x] " : "[ ] ") + field.Check.Text);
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
            _saveStatus.ForeColor = isError ? Color.Firebrick : SystemColors.ControlText;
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
            if (task.DueAt is not DateTime date)
            {
                return "–";
            }

            if (task.DueAtIncludesTime)
            {
                return date.ToString("dd.MM.yyyy HH:mm");
            }

            if (DateTime.TryParseExact(practice?.WartezeitOderTermin, "dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime legacyAppointment) && legacyAppointment.Date == date.Date)
            {
                return legacyAppointment.ToString("dd.MM.yyyy HH:mm");
            }

            return date.ToString("dd.MM.yyyy");
        }

        private sealed record ChecklistField(string Key, CheckBox Check, TextBox? Details);
        private sealed record AppointmentRow(PracticeTask Task, string Name, string Date, string Contact, string Address);
    }
}
