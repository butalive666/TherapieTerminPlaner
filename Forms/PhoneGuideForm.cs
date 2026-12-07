namespace TherapieTerminPlaner
{
    internal sealed class PhoneGuideForm : TaskWorkFormBase
    {
        private readonly Button _done = new() { Text = "Erledigt", Width = 92 };
        private readonly PhoneConversationNoteControl _note = new();
        private bool _busy;

        internal PhoneGuideForm(string title, string practice, AppointmentPhoneContact contact,
            string guide, string savedNote, Action<string> saveNote, bool calendarAvailable, bool calendarSent,
            Func<bool, string, Task> complete)
            : this(title, practice, contact, guide, savedNote, saveNote, CreateCalendarOption(calendarAvailable, calendarSent), complete)
        {
        }

        private PhoneGuideForm(string title, string practice, AppointmentPhoneContact contact, string guide,
            string savedNote, Action<string> saveNote, CheckBox calendar, Func<bool, string, Task> complete)
            : this(title, practice, contact, guide, savedNote, saveNote, Color.FromArgb(83, 176, 112),
                calendar, 42, note => complete(calendar.Checked, note))
        {
        }

        internal PhoneGuideForm(string title, string practice, AppointmentPhoneContact contact, string guide,
            string savedNote, Action<string> saveNote, Color accent, Control outcomes, Action<string> complete)
            : this(title, practice, contact, guide, savedNote, saveNote, accent, outcomes, PhoneCallbackOutcomeControl.PanelHeight, note =>
            {
                complete(note);
                return Task.CompletedTask;
            })
        {
            Size = new Size(720, 868);
            MinimumSize = new Size(550, 748);
            Load += (_, _) => FitTaskWindowToWorkArea();
            _done.Text = "Ergebnis speichern";
            _done.Width = 145;
        }

        private PhoneGuideForm(string title, string practice, AppointmentPhoneContact contact, string guide,
            string savedNote, Action<string> saveNote, Color accent, Control outcomes, int outcomesHeight,
            Func<string, Task> complete)
            : base(title)
        {
            Size = new Size(690, 590);
            MinimumSize = new Size(0, 680);
            MaximizeBox = false;
            HeaderLabel.Text = practice;
            HeaderLabel.AutoEllipsis = true;
            _note.LoadNote(savedNote, saveNote);

            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            int additionalLines = Math.Clamp(contact.Numbers.Count - 1, 0, 3);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150 + (additionalLines == 0 ? 0 : 20 + additionalLines * 17)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, outcomesHeight));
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

            layout.Controls.Add(CreateTaskCard("Gesprächsnotiz", accent, _note), 0, 2);
            layout.Controls.Add(outcomes, 0, 3);
            ContentPanel.Controls.Add(layout);

            AddBottomActionButton(_done);
            Button close = BottomActionPanel.Controls.OfType<Button>().Single(button => button.Text == "Schließen");
            close.Width = 92;
            CancelButton = close;
            _done.Click += async (_, _) =>
            {
                if (!_note.Save()) return;

                _busy = true;
                ContentPanel.Enabled = false;
                BottomActionPanel.Enabled = false;
                try
                {
                    await complete(_note.SavedNote);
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
            FormClosing += (_, e) => { if (_busy || !_note.Save()) e.Cancel = true; };
            Shown += (_, _) => _note.FocusEditor();
        }

        private static CheckBox CreateCalendarOption(bool available, bool sent)
        {
            CheckBox calendar = new()
            {
                Text = sent ? "Kalendereintrag gesendet" : "Kalendereintrag senden",
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 8, 0, 0),
                Appearance = Appearance.Button,
                TextAlign = ContentAlignment.MiddleCenter,
                FlatStyle = FlatStyle.Flat,
                Enabled = available && !sent,
                Checked = sent
            };
            calendar.FlatAppearance.CheckedBackColor = Color.FromArgb(219, 236, 255);
            return calendar;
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

    }
}
