using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    /// <summary>Monatsleiste unter dem Arbeitsbereich (MonthCalendarDashboardControl).</summary>
    internal sealed class MonthCalendarView : UserControl
    {
        private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
        private readonly TextBlock _today = Ui.Text(size: 16, bold: true, wrap: false);
        private readonly TextBlock _month = Ui.Text(bold: true, wrap: false);
        private readonly ComboBox _year = new()
        {
            Margin = new Thickness(0, 0, 14, 0), HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center, Height = 30
        };
        private readonly Grid _days = new();
        private List<PracticeTask> _tasks = new();
        private DateTime _visibleMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
        private bool _showRollingTodayWindow = true;
        private bool _updatingYear;

        /// <summary>Wird ausgelöst, wenn im Tages-Popup eine Aufgabe zum Öffnen gewählt wird.</summary>
        public event Action<PracticeTask>? TaskRequested;

        public MonthCalendarView()
        {
            Background = Ui.Control;
            Grid root = Ui.Grid("46,*");
            root.Margin = new Thickness(8, 6, 8, 8);

            Grid header = Ui.Grid("*", "42,230,42,122,86,*,Auto");
            Button previous = Ui.Button("<", 38, 30, (_, _) => ChangeMonth(-1));
            Button next = Ui.Button(">", 38, 30, (_, _) => ChangeMonth(1));
            Button today = Ui.Button("Heute", 78, 30, (_, _) => ShowRollingTodayWindow());
            today.Margin = new Thickness(0, 0, 14, 0);
            _month.HorizontalAlignment = HorizontalAlignment.Center;
            _month.VerticalAlignment = _today.VerticalAlignment = VerticalAlignment.Center;

            int currentYear = DateTime.Today.Year;
            for (int year = currentYear - 5; year <= currentYear + 10; year++) _year.Items.Add(year);
            _year.SelectedItem = currentYear;
            _year.SelectionChanged += (_, _) =>
            {
                if (_updatingYear || _year.SelectedItem is not int selectedYear || selectedYear == _visibleMonth.Year) return;
                _showRollingTodayWindow = false;
                _visibleMonth = new DateTime(selectedYear, _visibleMonth.Month, 1);
                RenderDays();
            };

            header.Add(previous);
            header.Add(_month, 0, 1);
            header.Add(next, 0, 2);
            header.Add(_year, 0, 3);
            header.Add(today, 0, 4);
            header.Add(_today, 0, 6);

            root.Add(header);
            root.Add(_days, 1);
            Content = root;
            RenderDays();
        }

        public void SetTasks(IEnumerable<PracticeTask> tasks)
        {
            _tasks = tasks.ToList();
            RenderDays();
        }

        private void ChangeMonth(int delta)
        {
            _showRollingTodayWindow = false;
            _visibleMonth = _visibleMonth.AddMonths(delta);
            SelectYear();
            RenderDays();
        }

        private void ShowRollingTodayWindow()
        {
            _showRollingTodayWindow = true;
            _visibleMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            SelectYear();
            RenderDays();
        }

        private void SelectYear()
        {
            if (!_year.Items.Contains(_visibleMonth.Year)) _year.Items.Add(_visibleMonth.Year);
            _updatingYear = true;
            _year.SelectedItem = _visibleMonth.Year;
            _updatingYear = false;
        }

        private void RenderDays()
        {
            _today.Text = "Heute: " + DateTime.Today.ToString("dd.MM.yyyy, dddd", German);
            _month.Text = _showRollingTodayWindow ? "Aktuelle 30 Tage" : _visibleMonth.ToString("MMMM yyyy", German);

            List<DateTime> dates = _showRollingTodayWindow
                ? Enumerable.Range(0, 30).Select(offset => DateTime.Today.AddDays(offset - 7)).ToList()
                : Enumerable.Range(1, DateTime.DaysInMonth(_visibleMonth.Year, _visibleMonth.Month))
                    .Select(day => new DateTime(_visibleMonth.Year, _visibleMonth.Month, day)).ToList();

            _days.Children.Clear();
            _days.ColumnDefinitions.Clear();
            for (int index = 0; index < 31; index++) _days.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

            for (int index = 0; index < dates.Count; index++)
            {
                DateTime date = dates[index];
                bool isCurrentDay = _showRollingTodayWindow && date.Date == DateTime.Today;

                StackPanel stack = new() { Spacing = 4 };
                stack.Children.Add(new TextBlock
                {
                    Text = date.Day + ".\n" + date.ToString("ddd", German),
                    TextAlignment = TextAlignment.Center,
                    FontSize = 11,
                    FontWeight = isCurrentDay ? FontWeight.Bold : FontWeight.Normal,
                    Margin = new Thickness(0, 4, 0, 2)
                });
                AddTaskLaneMarkers(stack, date, isCurrentDay);

                Border cell = new()
                {
                    Background = HasAppointmentOnDate(date) ? Ui.TintBrush(Ui.Rgb(222, 245, 229), 28) : Ui.White,
                    BorderBrush = isCurrentDay ? Ui.AccentBrush : Ui.BorderGray,
                    BorderThickness = isCurrentDay ? new Thickness(2) : new Thickness(1),
                    Margin = isCurrentDay ? new Thickness(1, 0, 1, 8) : new Thickness(1, 8, 1, 0),
                    MinWidth = 30,
                    ClipToBounds = true,
                    Child = stack
                };
                ToolTip.SetTip(cell, BuildToolTip(date));
                cell.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
                cell.Classes.Add("calendar-day");
                cell.PointerReleased += (_, args) =>
                {
                    if (args.InitialPressMouseButton != Avalonia.Input.MouseButton.Left) return;
                    ShowDayFlyout(cell, date);
                };
                _days.Add(cell, 0, index);
            }
        }

        private void ShowDayFlyout(Control anchor, DateTime date)
        {
            List<PracticeTask> tasks = _tasks.Where(task => IsTaskVisibleOnDate(task, date))
                .OrderByDescending(task => task.PriorityComputed).ToList();
            StackPanel panel = new() { Spacing = 6, MinWidth = 300, MaxWidth = 420 };
            panel.Children.Add(Ui.Text(date.ToString("dddd, dd. MMMM yyyy", German), size: 15, bold: true));
            if (tasks.Count == 0)
            {
                panel.Children.Add(Ui.Text("An diesem Tag stehen keine Aufgaben an.", foreground: Ui.GrayText));
            }
            Flyout flyout = new() { Placement = PlacementMode.Top };
            foreach (PracticeTask task in tasks.Take(15))
            {
                Grid row = Ui.Grid("Auto,Auto", "6,*");
                row.Add(new Border { Background = Ui.Brush(GetTaskColor(task)), CornerRadius = new CornerRadius(3) }, 0, 0, rowSpan: 2);
                row.Add(Ui.Text(task.Title, bold: true, wrap: false, ellipsis: true), 0, 1).Margin = new Thickness(8, 0, 0, 0);
                string due = task.DueAt.HasValue ? " · fällig " + task.DueAt.Value.ToString("dd.MM.yyyy", German) : "";
                row.Add(Ui.Text(task.PracticeName + due, foreground: Ui.GrayText, wrap: false, ellipsis: true), 1, 1).Margin = new Thickness(8, 0, 0, 0);
                Button open = new()
                {
                    Content = row,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(8, 6)
                };
                open.Classes.Add("flat");
                PracticeTask captured = task;
                open.Click += (_, _) =>
                {
                    flyout.Hide();
                    TaskRequested?.Invoke(captured);
                };
                panel.Children.Add(open);
            }
            if (tasks.Count > 15) panel.Children.Add(Ui.Text($"… und {tasks.Count - 15} weitere", foreground: Ui.GrayText));
            flyout.Content = panel;
            flyout.ShowAt(anchor);
        }

        private string? BuildToolTip(DateTime date)
        {
            List<PracticeTask> tasks = _tasks.Where(task => IsTaskVisibleOnDate(task, date)).ToList();
            if (tasks.Count == 0) return date.ToString("dddd, dd.MM.yyyy", German);
            return date.ToString("dddd, dd.MM.yyyy", German) + "\n" + string.Join("\n",
                tasks.OrderByDescending(task => task.PriorityComputed).Take(12)
                    .Select(task => $"• {task.Title} – {task.PracticeName}"));
        }

        private void AddTaskLaneMarkers(StackPanel cell, DateTime date, bool isCurrentDay)
        {
            Dictionary<int, PracticeTask> byLane = _tasks.Where(task => IsTaskVisibleOnDate(task, date))
                .GroupBy(task => task.DisplayLane)
                .Select(group => group.OrderByDescending(task => task.PriorityComputed).First())
                .ToDictionary(task => Math.Clamp(task.DisplayLane, 1, 8));

            if (byLane.Count == 0) return;
            int maxLane = byLane.Keys.Max();
            for (int lane = 1; lane <= maxLane; lane++)
            {
                if (!byLane.TryGetValue(lane, out PracticeTask? task))
                {
                    cell.Children.Add(new Border { Height = 9 });
                    continue;
                }

                Grid marker = Ui.Grid("*", "Auto,*");
                if (task.IsAutomated)
                {
                    marker.Add(new Border { Width = 4, Background = Ui.Brush(Ui.Rgb(70, 70, 70)) });
                }
                cell.Children.Add(new Border
                {
                    Height = 9,
                    Margin = new Thickness(isCurrentDay ? 2 : 3, 0),
                    Background = Ui.Brush(GetTaskColor(task)),
                    BorderBrush = Ui.Brush(GetTaskBorderColor(task)),
                    BorderThickness = new Thickness(IsImportantAppointment(task) || task.IsAutomated ? 2 : 1),
                    Child = marker
                });
            }
        }

        private static bool IsTaskVisibleOnDate(PracticeTask task, DateTime date)
        {
            if (task.DueAt.HasValue && task.DueAt.Value.Date > DateTime.Today)
            {
                return date.Date >= task.DueAt.Value.Date;
            }

            DateTime startDate = task.CreatedAt == default ? task.DueAt?.Date ?? DateTime.Today : task.CreatedAt.Date;
            return date.Date >= startDate;
        }

        internal static Color GetTaskColor(PracticeTask task)
        {
            if (IsImportantAppointment(task)) return Ui.Rgb(83, 176, 112);
            return task.ColorKey switch
            {
                "Appointment" => Ui.Rgb(83, 176, 112),
                "AppointmentBlink" => Ui.Rgb(38, 166, 154),
                "Documents" => Ui.Rgb(156, 119, 210),
                "ReplyReview" => Ui.Rgb(238, 204, 92),
                "PhoneCallback" => Ui.Rgb(231, 126, 55),
                "MailFollowUp" => Ui.Rgb(79, 119, 196),
                "MailFirstContact" => Ui.Rgb(142, 182, 231),
                "PhoneFirstContact" => Ui.Rgb(244, 173, 104),
                "Research" => Ui.Rgb(174, 178, 184),
                _ => Ui.Rgb(160, 170, 180)
            };
        }

        private static Color GetTaskBorderColor(PracticeTask task)
        {
            if (IsImportantAppointment(task)) return Ui.Rgb(0, 105, 92);
            return task.ColorKey switch
            {
                "Appointment" => Ui.Rgb(39, 117, 70),
                "AppointmentBlink" => Ui.Rgb(0, 105, 92),
                "Documents" => Ui.Rgb(91, 63, 145),
                "ReplyReview" => Ui.Rgb(157, 128, 27),
                "PhoneCallback" => Ui.Rgb(159, 72, 24),
                "MailFollowUp" => Ui.Rgb(36, 74, 151),
                "MailFirstContact" => Ui.Rgb(75, 126, 190),
                "PhoneFirstContact" => Ui.Rgb(183, 100, 34),
                "Research" => Ui.Rgb(111, 116, 123),
                _ => Ui.Rgb(100, 110, 120)
            };
        }

        private static bool IsImportantAppointment(PracticeTask task) =>
            string.Equals(task.Type, PracticeTaskTypes.AttendAppointment, StringComparison.OrdinalIgnoreCase);

        private bool HasAppointmentOnDate(DateTime date) => _tasks.Any(task =>
            string.Equals(task.Type, PracticeTaskTypes.AttendAppointment, StringComparison.OrdinalIgnoreCase) &&
            task.DueAt.HasValue && task.DueAt.Value.Date == date.Date);
    }
}
