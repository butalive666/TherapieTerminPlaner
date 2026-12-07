using System.Globalization;

namespace TherapieTerminPlaner
{
    internal sealed class PhoneCallbackOutcomeControl : UserControl
    {
        internal const int PanelHeight = 212;
        private readonly Dictionary<PhoneCallbackOutcome, CheckBox> _tiles = new();
        private readonly TableLayoutPanel _details = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3 };
        private readonly Label _dateLabel = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label _choiceLabel = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label _waitingLabel = new()
        {
            Text = "Wartezeit (0 = Standardfrist)", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft
        };
        private readonly DateTimePicker _date = new()
        {
            Dock = DockStyle.Fill, Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy", MinDate = DateTime.Today,
            AccessibleName = "Datum für den Termin oder erneuten Anruf"
        };
        private readonly TextBox _time = new()
        {
            Dock = DockStyle.Fill, PlaceholderText = "HH:mm", MaxLength = 5, Text = "10:00",
            AccessibleName = "Uhrzeit für den Termin"
        };
        private readonly NumericUpDown _waitingLength = new()
        {
            Dock = DockStyle.Fill, Minimum = 0, Maximum = 365, AccessibleName = "Wartezeit"
        };
        private readonly ComboBox _waitingUnit = new()
        {
            Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Einheit der Wartezeit"
        };
        private readonly ComboBox _replyChannel = new()
        {
            Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Erwarteter Kontaktweg"
        };
        private readonly ComboBox _endReason = new()
        {
            Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Grund für den Kontaktabschluss"
        };
        private readonly DateTime _retryDate;
        private bool _changing;

        internal PhoneCallbackOutcomeControl(Color accent, int retryDays)
        {
            _retryDate = DateTime.Today.AddDays(Math.Clamp(retryDays, 1, 365));
            Dock = DockStyle.Fill;
            Margin = new Padding(0, TaskWorkFormBase.TaskSectionGap, 0, 0);

            var layout = new TableLayoutPanel { ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));
            var tiles = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = Padding.Empty };
            for (int column = 0; column < 3; column++)
                tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            for (int row = 0; row < 2; row++)
                tiles.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            (PhoneCallbackOutcome Outcome, string Text)[] definitions =
            [
                (PhoneCallbackOutcome.Appointment, "Termin vereinbart"),
                (PhoneCallbackOutcome.Documents, "Unterlagen angefordert"),
                (PhoneCallbackOutcome.WaitingList, "Warteliste"),
                (PhoneCallbackOutcome.Retry, "Erneut anrufen / Nicht erreicht"),
                (PhoneCallbackOutcome.AwaitReply, "Rückmeldung abwarten"),
                (PhoneCallbackOutcome.EndContact, "Ungeeignet / Absage")
            ];
            for (int index = 0; index < definitions.Length; index++)
            {
                (PhoneCallbackOutcome outcome, string text) = definitions[index];
                CheckBox tile = new()
                {
                    Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                    Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat
                };
                tile.FlatAppearance.CheckedBackColor = Color.FromArgb(219, 236, 255);
                _tiles.Add(outcome, tile);
                TaskWorkFormBase.AddTaskTile(tiles, tile, index % 3, index / 3);
                tile.CheckedChanged += (_, _) => SelectOutcome(outcome, tile.Checked);
            }
            layout.Controls.Add(tiles, 0, 0);

            _details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            _details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            for (int row = 0; row < 3; row++)
                _details.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 3));
            _replyChannel.Items.AddRange(["Per E-Mail", "Per Rückruf"]);
            _replyChannel.SelectedIndex = 0;
            _endReason.Items.AddRange(["Ungeeignet", "Absage"]);
            _endReason.SelectedIndex = 0;
            _waitingUnit.Items.AddRange(["Tage", "Wochen", "Monate"]);
            _waitingUnit.SelectedIndex = 1;
            _details.Controls.Add(_dateLabel, 0, 0);
            _details.Controls.Add(PairFields(_date, _time, 60), 1, 0);
            _details.Controls.Add(_choiceLabel, 0, 1);
            Panel choices = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
            choices.Controls.Add(_replyChannel);
            choices.Controls.Add(_endReason);
            _details.Controls.Add(choices, 1, 1);
            _details.Controls.Add(_waitingLabel, 0, 2);
            _details.Controls.Add(PairFields(_waitingLength, _waitingUnit, 40), 1, 2);
            layout.Controls.Add(_details, 0, 1);
            Controls.Add(TaskWorkFormBase.CreateTaskCard("Gesprächsausgang", accent, layout));
            ShowDetails();
        }

        private static TableLayoutPanel PairFields(Control first, Control second, int firstWidth)
        {
            TableLayoutPanel pair = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, firstWidth));
            pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 - firstWidth));
            pair.Controls.Add(first, 0, 0);
            pair.Controls.Add(second, 1, 0);
            return pair;
        }

        internal PhoneCallbackSelection GetSelection()
        {
            PhoneCallbackOutcome outcomes = _tiles.Where(pair => pair.Value.Checked)
                .Aggregate(PhoneCallbackOutcome.None, (result, pair) => result | pair.Key);
            DateTime date = _date.Value.Date;
            if (outcomes.HasFlag(PhoneCallbackOutcome.Appointment))
            {
                if (!TimeOnly.TryParseExact(_time.Text.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out TimeOnly time))
                {
                    throw new InvalidOperationException("Gib die Uhrzeit für den Termin als HH:mm ein, zum Beispiel 09:30.");
                }
                date = date.Add(time.ToTimeSpan());
            }
            PhoneCallbackWaitingPeriod? period = outcomes.HasFlag(PhoneCallbackOutcome.WaitingList) && _waitingLength.Value > 0
                ? new((int)_waitingLength.Value, (WaitingPeriodUnit)_waitingUnit.SelectedIndex)
                : null;
            return new(outcomes, date, _replyChannel.SelectedIndex == 1, _endReason.SelectedIndex == 0, period);
        }

        private void SelectOutcome(PhoneCallbackOutcome outcome, bool selected)
        {
            if (_changing) return;
            if (selected)
            {
                _changing = true;
                bool exclusive = IsExclusive(outcome);
                foreach ((PhoneCallbackOutcome other, CheckBox tile) in _tiles)
                {
                    if (other != outcome && (exclusive || IsExclusive(other))) tile.Checked = false;
                }
                _changing = false;
                if (outcome == PhoneCallbackOutcome.Retry) _date.Value = _retryDate;
                if (outcome == PhoneCallbackOutcome.Appointment)
                    _date.Value = DateTime.Today.AddDays(1);
            }
            ShowDetails();
        }

        private static bool IsExclusive(PhoneCallbackOutcome outcome) =>
            outcome is PhoneCallbackOutcome.Retry or PhoneCallbackOutcome.EndContact;

        private void ShowDetails()
        {
            bool retry = _tiles[PhoneCallbackOutcome.Retry].Checked;
            bool appointment = _tiles[PhoneCallbackOutcome.Appointment].Checked;
            _dateLabel.Text = retry ? "Erneut anrufen am" : "Termin am";
            _dateLabel.Visible = _date.Visible = retry || appointment;
            _time.Visible = appointment;
            bool waiting = _tiles[PhoneCallbackOutcome.AwaitReply].Checked;
            bool ending = _tiles[PhoneCallbackOutcome.EndContact].Checked;
            _choiceLabel.Text = waiting ? "Rückmeldung" : "Kontaktabschluss";
            _replyChannel.Visible = waiting;
            _endReason.Visible = ending;
            _choiceLabel.Visible = waiting || ending;
            _waitingLabel.Visible = _waitingLength.Visible = _waitingUnit.Visible = _tiles[PhoneCallbackOutcome.WaitingList].Checked;
        }
    }
}
