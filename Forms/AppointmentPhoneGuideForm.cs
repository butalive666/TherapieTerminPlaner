namespace TherapieTerminPlaner
{
    internal sealed class AppointmentPhoneGuideForm : TaskWorkFormBase
    {
        private readonly CheckBox _calendar = new()
        {
            Text = "Kalendereintrag senden", Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0),
            Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter, FlatStyle = FlatStyle.Flat
        };
        private readonly Button _done = new() { Text = "Erledigt", Width = 92 };
        private readonly TextBox _note = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, Multiline = true, AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical, AccessibleName = "Gesprächsnotiz"
        };
        private readonly Label _noteStatus = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft
        };
        private readonly System.Windows.Forms.Timer _noteTimer = new() { Interval = 350 };
        private readonly Action<string> _saveNote;
        private string _savedNote;
        private bool _busy;

        internal AppointmentPhoneGuideForm(string title, string practice, AppointmentPhoneContact contact,
            string guide, string savedNote, Action<string> saveNote, bool calendarAvailable, bool calendarSent,
            Func<bool, string, Task> complete)
            : base(title)
        {
            Size = new Size(690, 590);
            MinimumSize = new Size(0, 680);
            MaximizeBox = false;
            HeaderLabel.Text = practice;
            HeaderLabel.AutoEllipsis = true;
            _saveNote = saveNote;
            _note.Text = savedNote;
            _savedNote = _note.Text;
            _noteStatus.Text = savedNote.Length > 0 ? "Gespeichert" : "Wird automatisch gespeichert";
            _note.TextChanged += (_, _) =>
            {
                _noteStatus.Text = "Wird gespeichert …";
                _noteTimer.Stop();
                _noteTimer.Start();
            };
            _noteTimer.Tick += (_, _) => SaveNote();

            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            Color accent = Color.FromArgb(83, 176, 112);
            int additionalLines = Math.Clamp(contact.Numbers.Count - 1, 0, 3);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150 + (additionalLines == 0 ? 0 : 20 + additionalLines * 17)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            Control contactCard = BuildContactCard(contact, accent);
            contactCard.Margin = new Padding(0, 0, 0, TaskSectionGap);
            layout.Controls.Add(contactCard, 0, 0);
            Control guideCard = CreateTaskCard("Gesprächsleitfaden", accent, new TextBox
            {
                Text = guide, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
                BackColor = SystemColors.Window
            });
            guideCard.Margin = new Padding(0, 0, 0, TaskSectionGap);
            layout.Controls.Add(guideCard, 0, 1);

            TableLayoutPanel noteLayout = new() { ColumnCount = 1, RowCount = 2 };
            noteLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            noteLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            noteLayout.Controls.Add(_note, 0, 0);
            noteLayout.Controls.Add(_noteStatus, 0, 1);
            layout.Controls.Add(CreateTaskCard("Gesprächsnotiz", accent, noteLayout), 0, 2);
            layout.Controls.Add(_calendar, 0, 3);
            ContentPanel.Controls.Add(layout);

            _calendar.Enabled = calendarAvailable && !calendarSent;
            _calendar.Checked = calendarSent;
            if (calendarSent) _calendar.Text = "Kalendereintrag gesendet";
            _calendar.FlatAppearance.CheckedBackColor = Color.FromArgb(219, 236, 255);
            AddBottomActionButton(_done);
            Button close = BottomActionPanel.Controls.OfType<Button>().Single(button => button.Text == "Schließen");
            close.Width = 92;
            CancelButton = close;
            _done.Click += async (_, _) =>
            {
                if (!SaveNote()) return;

                _busy = true;
                ContentPanel.Enabled = false;
                BottomActionPanel.Enabled = false;
                try
                {
                    await complete(_calendar.Checked, _savedNote);
                }
                catch (Exception error)
                {
                    MessageBox.Show(this, error.Message, "Telefonaufgabe", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                finally
                {
                    _busy = false;
                    ContentPanel.Enabled = true;
                    BottomActionPanel.Enabled = true;
                }
                DialogResult = DialogResult.OK;
            };
            FormClosing += (_, e) => { if (_busy || !SaveNote()) e.Cancel = true; };
            Shown += (_, _) =>
            {
                _note.Focus();
                _note.Select(_note.TextLength, 0);
            };
            Disposed += (_, _) => _noteTimer.Dispose();
        }

        private static Control BuildContactCard(AppointmentPhoneContact contact, Color accent)
        {
            Color surface = Color.FromArgb(248, 251, 255);
            AppointmentPhoneNumber? main = contact.Numbers.FirstOrDefault();
            string alternatives = string.Join("\r\n", contact.Numbers.Skip(1).Select(number => $"{number.Number}  ·  {number.Source}"));
            TableLayoutPanel details = new() { ColumnCount = 1, RowCount = 5 };
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 23));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
            details.RowStyles.Add(new RowStyle(SizeType.Absolute, alternatives.Length > 0 ? 21 : 0));
            details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            details.Controls.Add(new Label
            {
                Text = string.IsNullOrWhiteSpace(contact.Name) ? "Keine Kontaktperson gefunden" : contact.Name,
                Dock = DockStyle.Fill, Margin = Padding.Empty, Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
                AutoEllipsis = true
            }, 0, 0);
            details.Controls.Add(new TextBox
            {
                Text = main?.Number ?? "Keine Telefonnummer gefunden",
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = surface, Margin = Padding.Empty,
                ReadOnly = true, Font = new Font(SystemFonts.DefaultFont.FontFamily, main == null ? 11 : 19, FontStyle.Bold),
                AccessibleName = "Hauptnummer"
            }, 0, 1);
            details.Controls.Add(new Label
            {
                Text = main?.Source ?? "", Dock = DockStyle.Fill, Margin = Padding.Empty, ForeColor = SystemColors.GrayText
            }, 0, 2);
            if (alternatives.Length > 0)
            {
                details.Controls.Add(new Label
                {
                    Text = "Alternative Nummern", Dock = DockStyle.Fill, Margin = Padding.Empty,
                    Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold)
                }, 0, 3);
                details.Controls.Add(new TextBox
                {
                    Text = alternatives, Dock = DockStyle.Fill, Margin = Padding.Empty, Multiline = true,
                    BorderStyle = BorderStyle.None, BackColor = surface, ReadOnly = true,
                    ScrollBars = contact.Numbers.Count > 4 ? ScrollBars.Vertical : ScrollBars.None,
                    AccessibleName = "Alternative Nummern"
                }, 0, 4);
            }

            return CreateTaskCard("Ansprechpartner", accent, details, surfaceColor: surface);
        }

        private bool SaveNote()
        {
            _noteTimer.Stop();
            if (_note.Text == _savedNote)
            {
                _noteStatus.Text = "Gespeichert";
                _noteStatus.ForeColor = SystemColors.ControlText;
                return true;
            }

            try
            {
                _saveNote(_note.Text);
                _savedNote = _note.Text;
                _noteStatus.Text = "Gespeichert";
                _noteStatus.ForeColor = SystemColors.ControlText;
                return true;
            }
            catch (Exception)
            {
                _noteStatus.Text = "Speichern fehlgeschlagen. Bitte erneut versuchen.";
                _noteStatus.ForeColor = Color.Firebrick;
                _note.Focus();
                return false;
            }
        }
    }
}
