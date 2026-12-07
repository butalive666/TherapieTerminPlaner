using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace TherapieTerminPlaner
{
    /// <summary>Ersatz für DateTimePicker mit Format "dd.MM.yyyy HH:mm" (Datum + Uhrzeit).</summary>
    internal sealed class DateTimeInput : UserControl
    {
        private readonly CalendarDatePicker _date = new() { SelectedDateFormat = CalendarDatePickerFormat.Custom, CustomDateFormatString = "dd.MM.yyyy", Width = 130 };
        private readonly TimePicker _time = new() { ClockIdentifier = "24HourClock", MinuteIncrement = 5 };
        private bool _updating;

        public event EventHandler? ValueChanged;

        public DateTimeInput(DateTime value, bool includeTime = true)
        {
            StackPanel panel = new() { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Left };
            panel.Children.Add(_date);
            if (includeTime) panel.Children.Add(_time);
            Content = panel;
            Value = value;
            _date.SelectedDateChanged += (_, _) => Raise();
            _time.SelectedTimeChanged += (_, _) => Raise();
        }

        public DateTime Value
        {
            get => (_date.SelectedDate ?? DateTime.Today).Date + (_time.SelectedTime ?? TimeSpan.Zero);
            set
            {
                _updating = true;
                _date.SelectedDate = value.Date;
                _time.SelectedTime = new TimeSpan(value.Hour, value.Minute, 0);
                _updating = false;
            }
        }

        private void Raise()
        {
            if (!_updating) ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
