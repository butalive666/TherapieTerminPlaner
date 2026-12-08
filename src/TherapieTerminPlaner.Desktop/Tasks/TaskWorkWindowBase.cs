using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    /// <summary>Basisfenster aller Aufgabenfenster (TaskWorkFormBase).</summary>
    internal class TaskWorkWindowBase : Window
    {
        protected internal const double TaskSectionGap = Ui.TaskSectionGap;

        private readonly MailService _taskMailService = new();
        private readonly MailHistoryStore _taskMailHistory = new();
        private readonly string? _initialTaskId;
        private ILookup<string, PracticeTask>? _openTasksByPractice;
        private PracticeTaskLinksView? _practiceTaskLinks;
        private Button? _practiceDocumentsButton;
        private PracticeEntry? _documentsPractice;
        private bool _loadingPracticeDocuments;
        private bool _preventClose;

        internal PracticeTask? RequestedTask { get; private set; }
        private string? _initialHelpTaskType;
        internal string? CurrentHelpTaskType { get; private set; }

        protected Panel ContentPanel { get; }
        protected TextBlock HeaderLabel { get; }
        protected StackPanel BottomActionPanel { get; }
        protected Button CloseButton { get; }

        public TaskWorkWindowBase(string title, string? initialTaskId = null)
        {
            _initialTaskId = initialTaskId;
            Title = title;
            MinWidth = 820;
            MinHeight = 560;
            Width = 1050;
            Height = 720;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            Grid root = Ui.Grid("44,*,56");
            root.Margin = new Thickness(14);
            HeaderLabel = Ui.Text(title, size: 18, bold: true, wrap: false, ellipsis: true);
            ContentPanel = new Panel();
            BottomActionPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 8,
                Margin = new Thickness(0, 9, 0, 0)
            };

            CloseButton = new Button { Content = "Schließen", Width = 120, Height = 34 };
            CloseButton.Click += (_, _) => Close();
            BottomActionPanel.Children.Add(CloseButton);

            root.Add(HeaderLabel);
            root.Add(ContentPanel, 1);
            root.Add(BottomActionPanel, 2);
            Content = root;

            Closing += (_, args) =>
            {
                if (_preventClose) args.Cancel = true;
            };
        }

        protected void CloseWithResult(DialogResult result) => Close(result);

        protected IEnumerable<PracticeTask> LoadTasksForWorkList(PracticeTaskStore store, Func<PracticeTask, bool> normallyVisible)
        {
            List<PracticeTask> open = store.LoadOpenTasks();
            _openTasksByPractice = open.ToLookup(task => task.PracticeId, StringComparer.OrdinalIgnoreCase);
            _initialHelpTaskType = _initialTaskId == null ? null : open.FirstOrDefault(task =>
                string.Equals(task.Id, _initialTaskId, StringComparison.OrdinalIgnoreCase))?.Type;
            CurrentHelpTaskType = _initialHelpTaskType;
            return _initialTaskId == null
                ? open.Where(normallyVisible)
                : open.Where(task => string.Equals(task.Id, _initialTaskId, StringComparison.OrdinalIgnoreCase));
        }

        protected bool CanWorkOnTask(PracticeTask task) => _initialTaskId == null || task.IsActionableOn(DateTime.Today);

        protected Control CreatePracticeTaskLinks(Color? documentsAccent = null)
        {
            _practiceTaskLinks = new PracticeTaskLinksView();
            _practiceTaskLinks.TaskSelected += task =>
            {
                RequestedTask = task;
                Close(DialogResult.Retry);
            };
            if (documentsAccent is not Color accent) return _practiceTaskLinks;

            _practiceDocumentsButton = new Button
            {
                Content = "Dateien der Praxis",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 0, 4),
                IsEnabled = false
            };
            _practiceDocumentsButton.Click += async (_, _) => await OpenPracticeDocumentsAsync(accent);
            Grid contactActions = Ui.Grid("36,*");
            contactActions.Add(_practiceDocumentsButton);
            contactActions.Add(_practiceTaskLinks, 1);
            return contactActions;
        }

        protected void ShowPracticeTasks(PracticeTask? current, PracticeEntry? practice = null)
        {
            CurrentHelpTaskType = current?.Type ?? _initialHelpTaskType;
            PracticeTask[] tasks = current != null ? GetOpenPracticeTasks(current.PracticeId).ToArray() : Array.Empty<PracticeTask>();
            _practiceTaskLinks?.ShowTasks(current, tasks);
            _documentsPractice = practice;
            if (_practiceDocumentsButton != null) _practiceDocumentsButton.IsEnabled = practice != null && !_loadingPracticeDocuments;
        }

        private async Task OpenPracticeDocumentsAsync(Color accent)
        {
            if (_loadingPracticeDocuments || _documentsPractice is not { } practice || _practiceDocumentsButton is not { } button) return;
            _loadingPracticeDocuments = true;
            button.IsEnabled = false;
            try
            {
                List<string> files = await Task.Run(() => PracticeAttachmentStore.LoadUniquePaths(practice));
                if (_documentsPractice?.Id != practice.Id) return;
                DocumentSelectionWindow dialog = DocumentSelectionWindow.ForPracticeFiles(accent, practice.Name, files);
                await ShowTaskSideDialogAsync(dialog);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (_documentsPractice?.Id == practice.Id)
                {
                    await Dialogs.ShowAsync(this, error.Message, "Dateien der Praxis", DialogIcon.Warning);
                }
            }
            finally
            {
                _loadingPracticeDocuments = false;
                button.IsEnabled = _documentsPractice != null;
            }
        }

        protected IEnumerable<PracticeTask> GetOpenPracticeTasks(string practiceId) =>
            _openTasksByPractice?[practiceId] ?? Enumerable.Empty<PracticeTask>();

        protected void AddBottomActionButton(Button button)
        {
            button.Height = 34;
            BottomActionPanel.Children.Insert(BottomActionPanel.Children.Count - 1, button);
        }

        protected void ConfigureWideTaskWindow(double height, double minimumHeight)
        {
            MinWidth = 1080;
            MinHeight = minimumHeight;
            Width = 1550;
            Height = height;
            Opened += (_, _) => FitTaskWindowToWorkArea();
        }

        protected void FitTaskWindowToWorkArea()
        {
            Avalonia.Platform.Screen? screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (screen == null) return;
            double scaling = screen.Scaling;
            double availableWidth = screen.WorkingArea.Width / scaling;
            double availableHeight = screen.WorkingArea.Height / scaling;
            MinWidth = Math.Min(MinWidth, availableWidth);
            MinHeight = Math.Min(MinHeight, availableHeight);
            Width = Math.Min(Width, availableWidth);
            Height = Math.Min(Height, availableHeight);
        }

        /// <summary>Zeigt einen Hilfsdialog rechts neben bzw. über dem Kontaktverlauf (ShowTaskSideDialog).</summary>
        protected async Task<DialogResult> ShowTaskSideDialogAsync(Window form, Control? contactHistoryCard = null)
        {
            double scaling = RenderScaling;
            double width = contactHistoryCard != null && contactHistoryCard.Bounds.Width > 0
                ? contactHistoryCard.Bounds.Width
                : Math.Max(320, ClientSize.Width * 0.35);
            double height = ClientSize.Height;
            PixelPoint left = contactHistoryCard?.PointToScreen(new Point(0, 0))
                              ?? ContentPanel.PointToScreen(new Point(ContentPanel.Bounds.Width - width, 0));
            form.WindowStartupLocation = WindowStartupLocation.Manual;
            form.Width = width;
            form.MinWidth = Math.Min(form.MinWidth, width);
            form.Height = height;
            form.Position = new PixelPoint(left.X, Position.Y);
            _ = scaling;
            return await form.ShowDialog<DialogResult>(this);
        }

        private protected async Task<DocumentDeliveryDecision> ConfirmDeliveryAsync(DocumentDispatchPart part)
        {
            DialogResult decision = await Dialogs.ShowAsync(this,
                $"Der letzte Versand von „{part.Subject}“ hat einen unklaren Status. Prüfe die Zustellung mit der folgenden Nachrichten-ID.\n\n" +
                $"{part.MessageId}\n\nIst die Nachricht angekommen?\n\n" +
                "Ja übernimmt sie als gesendet. Wähle Nein nur, wenn der Versand sicher fehlgeschlagen ist. " +
                "Dieser Teil wird dann erneut gesendet. Abbrechen lässt den Status offen.",
                "Zustellung prüfen", DialogIcon.Warning, DialogButtons.YesNoCancel);
            return decision switch
            {
                DialogResult.Yes => DocumentDeliveryDecision.Delivered,
                DialogResult.No => DocumentDeliveryDecision.Resend,
                _ => DocumentDeliveryDecision.Cancel
            };
        }

        protected async Task<string?> ConfirmTaskMailSendAsync(MailSettings settings, int count)
        {
            string password;
            try
            {
                password = MailService.GetConfiguredSmtpPassword(settings);
            }
            catch (InvalidOperationException error)
            {
                await Dialogs.ShowAsync(this, error.Message, "Mailversand", DialogIcon.Warning);
                return null;
            }

            return await Dialogs.ConfirmAsync(this,
                $"Sollen die {count} ausgewählten Mails jetzt über {settings.SmtpHost} gesendet werden?", "Mails senden")
                ? password : null;
        }

        protected MailSendItem? CreateTaskMailItem(MailSettings settings, PracticeTask task, PracticeEntry practice,
            string mailType, string subject, string body, Action<DateTime> advanceTask)
        {
            string receiptId = $"mailaufgabe-{task.Id}-{task.DueAt?.Ticks ?? 0}";
            MailHistoryEntry? receipt = _taskMailHistory.LoadForPractice(practice).FirstOrDefault(entry => entry.Id == receiptId);
            if (receipt != null)
            {
                advanceTask(DateTextFormatter.ParseSortTimestamp(receipt.SortTimestamp) ?? DateTime.Now);
                return null;
            }

            return new MailSendItem(practice.Name, practice.Email,
                () => _taskMailService.CreateMessage(settings, practice.Name, practice.Email, subject, body),
                message =>
                {
                    DateTime sentAt = DateTime.Now;
                    _taskMailHistory.RecordSentMail(practice, message, mailType, sentAt, recordId: receiptId);
                    advanceTask(sentAt);
                });
        }

        protected async Task SendTaskMailsAsync(MailSettings settings, string password, Button sendButton, int count,
            Func<IReadOnlyList<MailSendItem>> prepareItems, Action reload)
        {
            _preventClose = true;
            ContentPanel.IsEnabled = false;
            BottomActionPanel.IsEnabled = false;
            object? originalContent = sendButton.Content;
            sendButton.Content = "Sende …";
            bool completed = false;
            try
            {
                IReadOnlyList<MailSendItem> items = prepareItems();
                MailSendBatchResult result = await _taskMailService.SendBatchAsync(settings, password, items,
                    progress => Avalonia.Threading.Dispatcher.UIThread.Post(() => sendButton.Content = progress.Phase == MailSendPhase.Waiting
                        ? $"Weiter in {progress.SecondsUntilNext} s"
                        : $"Mail {progress.Index + 1} von {items.Count}"));
                completed = result.FailureCount == 0 && result.RecordingFailures.Count == 0 && !result.StoppedEarly;
                string summary = result.FormatSummary();
                if (count > items.Count)
                {
                    summary += $"\nBereits gesendet und lokal nachgetragen: {count - items.Count}";
                }
                await Dialogs.ShowAsync(this, summary, "Mailversand", completed ? DialogIcon.Information : DialogIcon.Warning);
            }
            catch (Exception error)
            {
                await Dialogs.ShowAsync(this, error.Message, "Mailversand konnte nicht abgeschlossen werden", DialogIcon.Error);
            }
            finally
            {
                _preventClose = false;
                ContentPanel.IsEnabled = true;
                BottomActionPanel.IsEnabled = true;
                sendButton.Content = originalContent;
            }

            if (completed) Close();
            else reload();
        }

        protected void AddPlaceholderText(string text)
        {
            ContentPanel.Children.Add(new TextBlock
            {
                Text = text,
                Foreground = Ui.GrayText,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        protected internal static Control CreateTaskCard(string title, Color accentColor, Control content, bool emphasized = false,
            Color? surfaceColor = null) => Ui.TaskCard(title, accentColor, content, emphasized, surfaceColor);
    }
}
