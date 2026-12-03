namespace TherapieTerminPlaner
{
    public class MonthCalendarDashboardControl : UserControl
    {
        private readonly Label lblToday;
        private readonly Label lblMonth;
        private readonly ComboBox cmbYear;
        private readonly Button btnToday;
        private readonly FlowLayoutPanel dayPanel;
        private List<PracticeTask> _tasks = new();
        private DateTime _visibleMonth;
        private bool _showRollingTodayWindow = true;
        private bool _isUpdatingYearSelection;

        public MonthCalendarDashboardControl()
        {
            Dock = DockStyle.Fill;
            BackColor = SystemColors.Control;
            _visibleMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(8, 6, 8, 8)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            TableLayoutPanel header = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 7,
                RowCount = 1
            };

            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 42));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 122));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 440));

            Button btnPrevious = CreateHeaderButton("<", 38);
            Button btnNext = CreateHeaderButton(">", 38);
            btnPrevious.Click += (_, _) => ChangeMonth(-1);
            btnNext.Click += (_, _) => ChangeMonth(1);

            lblMonth = new Label
            {
                AutoSize = false,
                Width = 210,
                Height = 30,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(Font, FontStyle.Bold),
                Margin = new Padding(8, 5, 8, 0)
            };

            cmbYear = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 8, 14, 0)
            };

            int currentYear = DateTime.Today.Year;

            for (int year = currentYear - 5; year <= currentYear + 10; year++)
            {
                cmbYear.Items.Add(year);
            }

            cmbYear.SelectedItem = currentYear;
            cmbYear.SelectedIndexChanged += cmbYear_SelectedIndexChanged;

            btnToday = CreateHeaderButton("Heute", 78);
            btnToday.Margin = new Padding(0, 5, 14, 0);
            btnToday.Click += (_, _) => ShowRollingTodayWindow();

            lblToday = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font(Font.FontFamily, 16f, FontStyle.Bold),
                Margin = new Padding(12, 2, 0, 0)
            };

            header.Controls.Add(btnPrevious, 0, 0);
            header.Controls.Add(lblMonth, 1, 0);
            header.Controls.Add(btnNext, 2, 0);
            header.Controls.Add(cmbYear, 3, 0);
            header.Controls.Add(btnToday, 4, 0);
            header.Controls.Add(lblToday, 6, 0);

            dayPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                AutoScroll = false,
                BackColor = SystemColors.Control,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };

            dayPanel.Resize += (_, _) => RenderDays();

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(dayPanel, 0, 1);
            Controls.Add(root);

            RenderDays();
        }

        public void SetTasks(IEnumerable<PracticeTask> tasks)
        {
            _tasks = tasks.ToList();
            RenderDays();
        }

        private static Button CreateHeaderButton(string text, int width)
        {
            return new Button
            {
                Text = text,
                Width = width,
                Height = 30,
                Margin = new Padding(0, 5, 0, 0)
            };
        }

        private void ChangeMonth(int delta)
        {
            _showRollingTodayWindow = false;
            _visibleMonth = _visibleMonth.AddMonths(delta);

            if (!cmbYear.Items.Contains(_visibleMonth.Year))
            {
                cmbYear.Items.Add(_visibleMonth.Year);
            }

            _isUpdatingYearSelection = true;
            cmbYear.SelectedItem = _visibleMonth.Year;
            _isUpdatingYearSelection = false;
            RenderDays();
        }

        private void cmbYear_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (_isUpdatingYearSelection ||
                cmbYear.SelectedItem is not int selectedYear ||
                selectedYear == _visibleMonth.Year)
            {
                return;
            }

            _showRollingTodayWindow = false;
            _visibleMonth = new DateTime(selectedYear, _visibleMonth.Month, 1);
            RenderDays();
        }

        private void ShowRollingTodayWindow()
        {
            _showRollingTodayWindow = true;
            _visibleMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

            if (!cmbYear.Items.Contains(_visibleMonth.Year))
            {
                cmbYear.Items.Add(_visibleMonth.Year);
            }

            _isUpdatingYearSelection = true;
            cmbYear.SelectedItem = _visibleMonth.Year;
            _isUpdatingYearSelection = false;

            RenderDays();
        }

        private void RenderDays()
        {
            if (dayPanel == null)
            {
                return;
            }

            lblToday.Text = "Heute: " + DateTime.Today.ToString("dd.MM.yyyy, dddd");
            lblMonth.Text = _showRollingTodayWindow
                ? "Aktuelle 30 Tage"
                : _visibleMonth.ToString("MMMM yyyy");

            dayPanel.SuspendLayout();
            dayPanel.Controls.Clear();

            int availableWidth = Math.Max(31, dayPanel.ClientSize.Width - dayPanel.Padding.Horizontal);
            int dayWidth = Math.Max(38, availableWidth / 31);
            int dayHeight = Math.Max(80, dayPanel.ClientSize.Height - 4);
            List<DateTime> dates = _showRollingTodayWindow
                ? Enumerable.Range(0, 30).Select(offset => DateTime.Today.AddDays(offset - 7)).ToList()
                : Enumerable.Range(1, DateTime.DaysInMonth(_visibleMonth.Year, _visibleMonth.Month))
                    .Select(day => new DateTime(_visibleMonth.Year, _visibleMonth.Month, day))
                    .ToList();

            foreach (DateTime date in dates)
            {
                bool isCurrentDay = _showRollingTodayWindow && date.Date == DateTime.Today;

                Panel cell = isCurrentDay
                    ? new CurrentDayPanel()
                    : new Panel();

                cell.Width = dayWidth;
                cell.Height = isCurrentDay ? Math.Max(70, dayHeight - 6) : dayHeight;
                cell.BackColor = HasAppointmentOnDate(date)
                    ? Color.FromArgb(222, 245, 229)
                    : Color.White;
                cell.BorderStyle = isCurrentDay ? BorderStyle.None : BorderStyle.FixedSingle;
                cell.Margin = isCurrentDay ? new Padding(0, 0, 0, 8) : new Padding(0, 8, 0, 0);
                cell.Padding = isCurrentDay ? new Padding(3) : new Padding(0);

                if (cell is CurrentDayPanel currentDayPanel)
                {
                    currentDayPanel.BringToFront();
                }

                Label header = new()
                {
                    Text = date.Day + ".\r\n" + date.ToString("ddd"),
                    Dock = DockStyle.Top,
                    Height = 42,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font(Font.FontFamily, 8.5f, isCurrentDay ? FontStyle.Bold : FontStyle.Regular)
                };

                cell.Controls.Add(header);
                AddTaskLaneMarkers(cell, date, isCurrentDay);

                dayPanel.Controls.Add(cell);
            }

            dayPanel.ResumeLayout();
        }

        private void AddTaskLaneMarkers(Panel cell, DateTime date, bool isCurrentDay)
        {
            List<PracticeTask> dayTasks = _tasks
                .Where(task => IsTaskVisibleOnDate(task, date))
                .GroupBy(task => task.DisplayLane)
                .Select(group => group.OrderByDescending(task => task.PriorityComputed).First())
                .ToList();

            if (dayTasks.Count == 0)
            {
                return;
            }

            int topOffset = 48;
            int laneHeight = 9;
            int laneGap = 4;
            int left = isCurrentDay ? 5 : 3;
            int widthOffset = isCurrentDay ? 10 : 6;

            foreach (PracticeTask task in dayTasks)
            {
                int laneIndex = Math.Clamp(task.DisplayLane, 1, 8) - 1;
                int top = topOffset + laneIndex * (laneHeight + laneGap);

                if (top + laneHeight > cell.Height - 4)
                {
                    continue;
                }

                Panel marker = new()
                {
                    BackColor = GetTaskColor(task),
                    Width = Math.Max(8, cell.Width - widthOffset),
                    Height = laneHeight,
                    Left = left,
                    Top = top
                };

                marker.Tag = task;
                marker.Paint += (_, e) =>
                {
                    using Pen borderPen = new(GetTaskBorderColor(task), IsImportantAppointment(task) ? 2 : task.IsAutomated ? 2 : 1);
                    Rectangle border = marker.ClientRectangle;
                    border.Width -= 1;
                    border.Height -= 1;
                    e.Graphics.DrawRectangle(borderPen, border);

                    if (task.IsAutomated)
                    {
                        using SolidBrush brush = new(Color.FromArgb(70, 70, 70));
                        e.Graphics.FillRectangle(brush, 0, 0, 4, marker.Height);
                    }
                };

                marker.BringToFront();
                cell.Controls.Add(marker);
            }
        }

        private static bool IsTaskVisibleOnDate(PracticeTask task, DateTime date)
        {
            if (task.DueAt.HasValue &&
                task.DueAt.Value.Date > DateTime.Today)
            {
                return date.Date >= task.DueAt.Value.Date;
            }

            DateTime startDate = task.CreatedAt == default
                ? task.DueAt?.Date ?? DateTime.Today
                : task.CreatedAt.Date;

            return date.Date >= startDate;
        }

        private static Color GetTaskColor(PracticeTask task)
        {
            if (IsImportantAppointment(task))
            {
                return Color.FromArgb(83, 176, 112);
            }

            return task.ColorKey switch
            {
                "Appointment" => Color.FromArgb(83, 176, 112),
                "AppointmentBlink" => Color.FromArgb(38, 166, 154),
                "Documents" => Color.FromArgb(156, 119, 210),
                "ReplyReview" => Color.FromArgb(238, 204, 92),
                "PhoneCallback" => Color.FromArgb(231, 126, 55),
                "MailFollowUp" => Color.FromArgb(79, 119, 196),
                "MailFirstContact" => Color.FromArgb(142, 182, 231),
                "PhoneFirstContact" => Color.FromArgb(244, 173, 104),
                "Research" => Color.FromArgb(174, 178, 184),
                _ => Color.FromArgb(160, 170, 180)
            };
        }

        private static Color GetTaskBorderColor(PracticeTask task)
        {
            if (IsImportantAppointment(task))
            {
                return Color.FromArgb(0, 105, 92);
            }

            return task.ColorKey switch
            {
                "Appointment" => Color.FromArgb(39, 117, 70),
                "AppointmentBlink" => Color.FromArgb(0, 105, 92),
                "Documents" => Color.FromArgb(91, 63, 145),
                "ReplyReview" => Color.FromArgb(157, 128, 27),
                "PhoneCallback" => Color.FromArgb(159, 72, 24),
                "MailFollowUp" => Color.FromArgb(36, 74, 151),
                "MailFirstContact" => Color.FromArgb(75, 126, 190),
                "PhoneFirstContact" => Color.FromArgb(183, 100, 34),
                "Research" => Color.FromArgb(111, 116, 123),
                _ => Color.FromArgb(100, 110, 120)
            };
        }

        private static bool IsImportantAppointment(PracticeTask task)
        {
            return string.Equals(task.Type, PracticeTaskTypes.AttendAppointment, StringComparison.OrdinalIgnoreCase);
        }

        private bool HasAppointmentOnDate(DateTime date)
        {
            return _tasks.Any(task =>
                string.Equals(task.Type, PracticeTaskTypes.AttendAppointment, StringComparison.OrdinalIgnoreCase) &&
                task.DueAt.HasValue &&
                task.DueAt.Value.Date == date.Date);
        }

        private sealed class CurrentDayPanel : Panel
        {
            public CurrentDayPanel()
            {
                DoubleBuffered = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);

                using Pen pen = new(Color.FromArgb(19, 54, 112), 4);
                Rectangle border = new(-1, -1, Width + 1, Height + 1);
                e.Graphics.DrawRectangle(pen, border);
            }
        }
    }
}
