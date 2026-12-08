using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    /// <summary>Dashboard mit „Nächste Aufgabe“ und Aufgabenkacheln (DashboardOverviewControl).</summary>
    internal sealed class DashboardOverviewView : UserControl
    {
        private const double SummaryCardWidth = 190;
        private const double SummaryCardHeight = 108;
        private const double SummaryCardGap = 10;
        private const double NextTaskCardWidth = SummaryCardWidth * 2 + SummaryCardGap;
        private const double NextTaskCardHeight = SummaryCardHeight * 2 + SummaryCardGap;

        private readonly PracticeTaskStore _taskStore = new();
        private readonly AppSettingsStore _settings = new();
        private bool _taskWindowOpen;
        private readonly Canvas _summary = new();
        private readonly ScrollViewer _summaryScroll;
        public event EventHandler? TaskWorkChanged;

        public DashboardOverviewView()
        {
            _summaryScroll = new ScrollViewer { Content = _summary, Margin = new Thickness(10), HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
            _summaryScroll.SizeChanged += (_, _) => LayoutSummaryCards();
            Border groupBorder = new()
            {
                BorderBrush = Ui.BorderGray,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Child = new DockPanel
                {
                    Children =
                    {
                        new TextBlock { Text = "Aufgabenübersicht", Margin = new Thickness(10, 6), [DockPanel.DockProperty] = Dock.Top },
                        _summaryScroll
                    }
                }
            };
            groupBorder.Margin = new Thickness(12);
            Content = groupBorder;
            LoadData();
        }

        public void LoadData()
        {
            PromoteExpiredCallbacks();
            List<PracticeTask> tasks = _taskStore.LoadOpenTasks();
            BuildSummary(tasks);
        }

        internal void RefreshExpiredCallbacks()
        {
            if (PromoteExpiredCallbacks()) TaskWorkChanged?.Invoke(this, EventArgs.Empty);
        }

        private bool PromoteExpiredCallbacks()
        {
            if (_taskWindowOpen) return false;
            try
            {
                return _taskStore.PromoteExpiredCallbackWaits(DateTime.Now, _settings.Load().Workflow.CallbackWaitDays) > 0;
            }
            catch (Exception error)
            {
                MailDiagnostics.Failure(MailDebugArea.Aufgaben, "Abgelaufene Rückrufbitten konnten nicht umgewandelt werden", error);
                return false;
            }
        }

        private void BuildSummary(List<PracticeTask> tasks)
        {
            _summary.Children.Clear();
            _summary.Children.Add(CreateNextTaskCard(tasks));
            DateTime today = DateTime.Today;
            DateTime upcomingLimit = today.AddDays(7);

            foreach (TaskSummaryDefinition definition in TaskCatalog.SummaryDefinitions)
            {
                List<PracticeTask> matching = tasks.Where(task => definition.Matches(task.Type)).ToList();
                bool waitingForPractice = definition.TaskTypes.Any(PracticeTaskTypes.IsWaitingForPractice);
                int active = waitingForPractice ? matching.Count : matching.Count(IsTaskActiveNow);
                int dueToday = matching.Count(task => task.IsActionableOn(DateTime.Today) && task.DueAt.HasValue &&
                                                      task.DueAt.Value.Date == DateTime.Today);
                int overdue = matching.Count(task => task.DueAt.HasValue && task.DueAt.Value.Date < DateTime.Today);
                int planned = matching.Count(task =>
                    !string.Equals(task.Status, PracticeTaskStatus.Waiting, StringComparison.OrdinalIgnoreCase) &&
                    !IsTaskActiveNow(task) && task.DueAt.HasValue && task.DueAt.Value.Date > DateTime.Today);
                int paused = matching.Count(task =>
                    string.Equals(task.Status, PracticeTaskStatus.Waiting, StringComparison.OrdinalIgnoreCase) &&
                    !task.IsActionableOn(DateTime.Today));
                int upcoming = definition.Matches(PracticeTaskTypes.AttendAppointment)
                    ? matching.Count(task => task.Status != PracticeTaskStatus.Waiting &&
                        task.DueAt is { } due && due.Date > today && due.Date <= upcomingLimit)
                    : 0;
                _summary.Children.Add(CreateSummaryCard(definition, active, dueToday, overdue, planned, paused, waitingForPractice, upcoming));
            }

            LayoutSummaryCards();
        }

        private static bool IsTaskActiveNow(PracticeTask task) => task.IsActionableOn(DateTime.Today);

        private Control CreateSummaryCard(TaskSummaryDefinition definition, int active, int dueToday, int overdue,
            int planned, int paused, bool waitingForPractice, int upcoming)
        {
            Grid body = Ui.Grid("32,*", "10,70,*");
            body.Add(new Border { Background = Ui.Brush(definition.Color) }, 0, 0, 2);
            body.Add(new TextBlock
            {
                Text = definition.Title, FontWeight = FontWeight.Bold, Margin = new Thickness(10, 8, 8, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            }, 0, 1, 1, 2);
            TextBlock count = new()
            {
                FontSize = upcoming > 0 ? 20 : 26, FontWeight = FontWeight.Bold, Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Inlines = new InlineCollection { new Run(active.ToString()) }
            };
            if (upcoming > 0)
            {
                count.Inlines!.Add(new Run($" +{upcoming}") { Foreground = Ui.RequiredBrush });
                string appointmentLabel = upcoming == 1 ? "Termin" : "Termine";
                ToolTip.SetTip(count, $"{upcoming} {appointmentLabel} innerhalb der nächsten sieben Tage");
            }
            body.Add(count, 1, 1);
            body.Add(new TextBlock
            {
                Text = waitingForPractice ? "wartend" : $"fällig: {dueToday}\nüberfällig: {overdue}\ngeplant: {planned}\npausiert: {paused}",
                Foreground = Ui.GrayText, FontSize = 11, Margin = new Thickness(0, 4, 8, 0)
            }, 1, 2);

            Border card = new()
            {
                Width = SummaryCardWidth,
                Height = SummaryCardHeight,
                Background = Ui.White,
                BorderBrush = Ui.BorderGray,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = body
            };
            card.PointerReleased += async (_, args) =>
            {
                if (args.InitialPressMouseButton == MouseButton.Left) await RunTaskWindowsAsync(TaskWindows.Create(definition));
            };
            return card;
        }

        private Control CreateNextTaskCard(List<PracticeTask> tasks)
        {
            PracticeTask? nextTask = tasks.Where(IsTaskActiveNow)
                .OrderByDescending(task => task.PriorityComputed)
                .ThenBy(task => task.DueAt ?? DateTime.MaxValue)
                .ThenBy(task => task.PracticeName)
                .FirstOrDefault();

            Grid body = Ui.Grid("58,70,*", "10,*");
            body.Add(new Border
            {
                Background = Ui.Brush(nextTask == null ? Ui.Rgb(150, 150, 150) : TaskCatalog.GetColor(nextTask))
            }, 0, 0, 3);
            body.Add(new TextBlock
            {
                Text = "Nächste Aufgabe", FontSize = 22, FontWeight = FontWeight.Bold, Margin = new Thickness(16, 14, 12, 0)
            }, 0, 1);
            body.Add(new TextBlock
            {
                Text = nextTask?.Title ?? "Keine aktive Aufgabe", FontSize = 18, Margin = new Thickness(16, 8, 16, 0),
                TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis
            }, 1, 1);
            body.Add(new TextBlock
            {
                Text = nextTask == null ? "0 aktive Aufgaben" : BuildNextTaskDetails(nextTask, tasks),
                FontSize = 14, FontWeight = FontWeight.Bold, Foreground = Ui.GrayText, Margin = new Thickness(16, 4, 16, 12)
            }, 2, 1);

            Border card = new()
            {
                Width = NextTaskCardWidth,
                Height = NextTaskCardHeight,
                Background = Ui.White,
                BorderBrush = Ui.BorderGray,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                ClipToBounds = true,
                Child = body
            };
            if (nextTask != null)
            {
                card.Cursor = new Cursor(StandardCursorType.Hand);
                card.PointerReleased += async (_, args) =>
                {
                    if (args.InitialPressMouseButton == MouseButton.Left) await RunTaskWindowsAsync(TaskWindows.Create(nextTask));
                };
            }

            return card;
        }

        private static string BuildNextTaskDetails(PracticeTask task, List<PracticeTask> tasks)
        {
            TaskSummaryDefinition? definition = TaskCatalog.FindDefinition(task.Type);
            int count = definition == null ? 1 : tasks.Count(candidate => definition.Matches(candidate.Type) && IsTaskActiveNow(candidate));
            return $"Anzahl: {count}";
        }

        private void LayoutSummaryCards()
        {
            if (_summary.Children.Count == 0) return;
            double availableWidth = Math.Max(SummaryCardWidth, _summaryScroll.Bounds.Width - 20);
            int columns = Math.Max(1, (int)((availableWidth + SummaryCardGap) / (SummaryCardWidth + SummaryCardGap)));
            double maxBottom = 0;

            Control nextTaskCard = _summary.Children[0];
            Canvas.SetLeft(nextTaskCard, 0);
            Canvas.SetTop(nextTaskCard, 0);
            maxBottom = NextTaskCardHeight;

            int column = columns >= 3 ? 2 : 0;
            int row = columns >= 3 ? 0 : 2;
            for (int index = 1; index < _summary.Children.Count; index++)
            {
                while (columns >= 3 && row < 2 && column < 2) Advance(columns, ref column, ref row);
                if (column >= columns)
                {
                    column = 0;
                    row++;
                }

                Control card = _summary.Children[index];
                double left = column * (SummaryCardWidth + SummaryCardGap);
                double top = row * (SummaryCardHeight + SummaryCardGap);
                Canvas.SetLeft(card, left);
                Canvas.SetTop(card, top);
                maxBottom = Math.Max(maxBottom, top + SummaryCardHeight);
                Advance(columns, ref column, ref row);
            }

            _summary.Height = maxBottom + SummaryCardGap;
            _summary.Width = Math.Max(NextTaskCardWidth, columns * (SummaryCardWidth + SummaryCardGap));
        }

        private static void Advance(int columns, ref int column, ref int row)
        {
            column++;
            if (column >= columns)
            {
                column = 0;
                row++;
            }
        }

        internal async Task OpenTaskAsync(PracticeTask task)
        {
            if (_taskWindowOpen) return;
            PromoteExpiredCallbacks();
            PracticeTask? current = _taskStore.LoadOpenTasks().FirstOrDefault(candidate =>
                candidate.Id.Equals(task.Id, StringComparison.OrdinalIgnoreCase));
            if (current == null)
            {
                await Dialogs.ShowAsync(Dialogs.OwnerOf(this), "Die ausgewählte Aufgabe ist nicht mehr offen.", "Aufgaben");
                return;
            }
            await RunTaskWindowsAsync(TaskWindows.Create(current));
        }

        private async Task RunTaskWindowsAsync(TaskWorkWindowBase window)
        {
            if (_taskWindowOpen || Dialogs.OwnerOf(this) is not { } owner) return;
            _taskWindowOpen = true;
            try
            {
                while (await window.ShowDialog<DialogResult>(owner) == DialogResult.Retry &&
                       window.RequestedTask is { } requested)
                {
                    PracticeTask? next = _taskStore.LoadOpenTasks().FirstOrDefault(task =>
                        string.Equals(task.Id, requested.Id, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(task.PracticeId, requested.PracticeId, StringComparison.OrdinalIgnoreCase));
                    if (next == null)
                    {
                        await Dialogs.ShowAsync(owner, "Die ausgewählte Aufgabe ist nicht mehr offen.", "Aufgaben");
                        break;
                    }
                    window = TaskWindows.Create(next);
                }
            }
            finally
            {
                _taskWindowOpen = false;
                TaskWorkChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
