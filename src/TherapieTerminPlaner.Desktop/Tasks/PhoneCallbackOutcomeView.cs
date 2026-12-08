using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    internal sealed class PhoneCallbackOutcomeView : UserControl
    {
        private readonly Dictionary<PhoneCallbackOutcome, Button> _tiles = new();
        private readonly TextBlock _dateLabel = Ui.Text(wrap: false);
        private readonly CalendarDatePicker _date = new()
        {
            SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd.MM.yyyy",
            DisplayDateStart = DateTime.Today, SelectedDate = DateTime.Today, Width = 128
        };
        private readonly TextBox _time = new() { Text = "10:00", Watermark = "HH:mm", MaxLength = 5, Width = 70 };
        private readonly TextBlock _choiceLabel = Ui.Text(wrap: false);
        private readonly ComboBox _replyChannel = Choice(["Per E-Mail", "Per Rückruf"]);
        private readonly ComboBox _endReason = Choice(["Ungeeignet", "Absage"]);
        private readonly NumericUpDown _waitingLength = new() { Minimum = 0, Maximum = 365, Increment = 1, FormatString = "0", Width = 86 };
        private readonly ComboBox _waitingUnit = Choice(["Tage", "Wochen", "Monate"], 1);
        private readonly StackPanel _dateRow;
        private readonly StackPanel _choiceRow;
        private readonly StackPanel _waitingRow;
        private readonly DateTime _retryDate;
        private PhoneCallbackOutcome _selected;

        internal PhoneCallbackOutcomeView(Color accent, int retryDays)
        {
            _retryDate = DateTime.Today.AddDays(Math.Clamp(retryDays, 1, 365));
            Grid tiles = Ui.Grid("52,52", "*,*,*");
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
                Button tile = Ui.Tile(text);
                _tiles.Add(outcome, tile);
                Ui.AddTaskTile(tiles, tile, index % 3, index / 3);
                tile.Click += (_, _) => Toggle(outcome);
            }

            AutomationProperties.SetName(_date, "Datum für den Termin oder erneuten Anruf");
            AutomationProperties.SetName(_time, "Uhrzeit für den Termin");
            AutomationProperties.SetName(_waitingLength, "Wartezeit");
            AutomationProperties.SetName(_waitingUnit, "Einheit der Wartezeit");
            AutomationProperties.SetName(_replyChannel, "Erwarteter Kontaktweg");
            AutomationProperties.SetName(_endReason, "Grund für den Kontaktabschluss");
            _dateRow = Ui.Row(6, _dateLabel, _date, _time);
            _choiceRow = Ui.Row(6, _choiceLabel, _replyChannel, _endReason);
            _waitingRow = Ui.Row(6, Ui.Text("Wartezeit (0 = Standardfrist)"), _waitingLength, _waitingUnit);
            StackPanel content = new() { Spacing = 5 };
            content.Children.Add(tiles);
            content.Children.Add(_dateRow);
            content.Children.Add(_choiceRow);
            content.Children.Add(_waitingRow);
            Content = TaskWorkWindowBase.CreateTaskCard("Gesprächsausgang", accent, content);
            Margin = new Thickness(0, TaskWorkWindowBase.TaskSectionGap, 0, 0);
            UpdateSelection();
        }

        internal PhoneCallbackSelection GetSelection()
        {
            if ((_selected & (PhoneCallbackOutcome.Appointment | PhoneCallbackOutcome.Retry)) != 0 &&
                _date.SelectedDate == null)
            {
                throw new InvalidOperationException("Wähle ein Datum für den Termin oder den erneuten Anruf.");
            }
            DateTime date = (_date.SelectedDate ?? DateTime.Today).Date;
            if (_selected.HasFlag(PhoneCallbackOutcome.Appointment))
            {
                if (!TimeOnly.TryParseExact(_time.Text?.Trim(), ["H:mm", "HH:mm"], CultureInfo.InvariantCulture,
                        DateTimeStyles.None, out TimeOnly time))
                {
                    throw new InvalidOperationException("Gib die Uhrzeit für den Termin als HH:mm ein, zum Beispiel 09:30.");
                }
                date = date.Add(time.ToTimeSpan());
            }

            PhoneCallbackWaitingPeriod? period = _selected.HasFlag(PhoneCallbackOutcome.WaitingList) &&
                _waitingLength.Value is > 0 and var length
                ? new((int)length, (WaitingPeriodUnit)_waitingUnit.SelectedIndex)
                : null;
            return new(_selected, date, _replyChannel.SelectedIndex == 1, _endReason.SelectedIndex == 0, period);
        }

        private void Toggle(PhoneCallbackOutcome outcome)
        {
            const PhoneCallbackOutcome exclusive = PhoneCallbackOutcome.Retry | PhoneCallbackOutcome.EndContact;
            if (_selected.HasFlag(outcome))
            {
                _selected &= ~outcome;
            }
            else
            {
                _selected = (outcome & exclusive) != 0 ? outcome : (_selected & ~exclusive) | outcome;
                if (outcome == PhoneCallbackOutcome.Retry) _date.SelectedDate = _retryDate;
                if (outcome == PhoneCallbackOutcome.Appointment) _date.SelectedDate = DateTime.Today.AddDays(1);
            }
            UpdateSelection();
        }

        private void UpdateSelection()
        {
            foreach ((PhoneCallbackOutcome outcome, Button tile) in _tiles)
                Ui.SetTileSelected(tile, _selected.HasFlag(outcome));

            bool retry = _selected.HasFlag(PhoneCallbackOutcome.Retry);
            bool appointment = _selected.HasFlag(PhoneCallbackOutcome.Appointment);
            _dateLabel.Text = retry ? "Erneut anrufen am" : "Termin am";
            _dateRow.IsVisible = retry || appointment;
            _time.IsVisible = appointment;
            bool waiting = _selected.HasFlag(PhoneCallbackOutcome.AwaitReply);
            bool ending = _selected.HasFlag(PhoneCallbackOutcome.EndContact);
            _choiceLabel.Text = waiting ? "Rückmeldung" : "Kontaktabschluss";
            _choiceRow.IsVisible = waiting || ending;
            _replyChannel.IsVisible = waiting;
            _endReason.IsVisible = ending;
            _waitingRow.IsVisible = _selected.HasFlag(PhoneCallbackOutcome.WaitingList);
        }

        private static ComboBox Choice(string[] options, int index = 0) =>
            new() { ItemsSource = options, SelectedIndex = index };
    }
}
