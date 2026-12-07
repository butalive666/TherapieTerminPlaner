namespace TherapieTerminPlaner
{
    public class TaskWorkFormBase : Form
    {
        protected internal const int TaskSectionGap = 10;

        private readonly MailService _taskMailService = new();
        private readonly MailHistoryStore _taskMailHistory = new();
        private readonly string? _initialTaskId;
        private ILookup<string, PracticeTask>? _openTasksByPractice;
        private PracticeTaskLinksControl? _practiceTaskLinks;
        private Button? _practiceDocumentsButton;
        private PracticeEntry? _documentsPractice;
        private bool _loadingPracticeDocuments;

        internal PracticeTask? RequestedTask { get; private set; }
        internal string? CurrentHelpTaskType { get; private set; }

        protected Panel ContentPanel { get; private set; } = null!;
        protected Label HeaderLabel { get; private set; } = null!;
        protected FlowLayoutPanel BottomActionPanel { get; private set; } = null!;

        public TaskWorkFormBase(string title, string? initialTaskId = null)
        {
            _initialTaskId = initialTaskId;
            Text = title;
            MinimumSize = new Size(820, 560);
            Size = new Size(1050, 720);
            StartPosition = FormStartPosition.CenterParent;

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(14)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));

            HeaderLabel = new Label
            {
                Text = title,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 14f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            ContentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };

            BottomActionPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 9, 0, 0)
            };

            Button btnClose = new()
            {
                Text = "Schließen",
                Size = new Size(120, 34),
                Margin = new Padding(8, 0, 0, 0)
            };

            btnClose.Click += (_, _) => Close();
            BottomActionPanel.Controls.Add(btnClose);

            root.Controls.Add(HeaderLabel, 0, 0);
            root.Controls.Add(ContentPanel, 0, 1);
            root.Controls.Add(BottomActionPanel, 0, 2);

            Controls.Add(root);
        }

        protected IEnumerable<PracticeTask> LoadTasksForWorkList(
            PracticeTaskStore store, Func<PracticeTask, bool> normallyVisible)
        {
            List<PracticeTask> open = store.LoadOpenTasks();
            _openTasksByPractice = open.ToLookup(task => task.PracticeId, StringComparer.OrdinalIgnoreCase);
            return _initialTaskId == null
                ? open.Where(normallyVisible)
                : open.Where(task => string.Equals(task.Id, _initialTaskId, StringComparison.OrdinalIgnoreCase));
        }

        protected bool CanWorkOnTask(PracticeTask task) => _initialTaskId == null || task.IsActionableOn(DateTime.Today);

        protected Control CreatePracticeTaskLinks(Color? documentsAccent = null)
        {
            _practiceTaskLinks = new PracticeTaskLinksControl();
            _practiceTaskLinks.TaskSelected += task =>
            {
                RequestedTask = task;
                DialogResult = DialogResult.Retry;
                Close();
            };
            if (documentsAccent is not Color accent) return _practiceTaskLinks;

            _practiceDocumentsButton = new Button
            {
                Text = "Dateien der Praxis", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 4), Enabled = false
            };
            _practiceDocumentsButton.Click += async (_, _) => await OpenPracticeDocumentsAsync(accent);
            TableLayoutPanel contactActions = new()
            {
                Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 1, RowCount = 2
            };
            contactActions.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            contactActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            contactActions.Controls.Add(_practiceDocumentsButton, 0, 0);
            contactActions.Controls.Add(_practiceTaskLinks, 0, 1);
            return contactActions;
        }

        protected void ShowPracticeTasks(PracticeTask? current, PracticeEntry? practice = null)
        {
            CurrentHelpTaskType = current?.Type;
            PracticeTask[] tasks = current != null
                ? GetOpenPracticeTasks(current.PracticeId).ToArray()
                : [];
            _practiceTaskLinks?.ShowTasks(current, tasks);
            _documentsPractice = practice;
            if (_practiceDocumentsButton != null) _practiceDocumentsButton.Enabled = practice != null && !_loadingPracticeDocuments;
        }

        private async Task OpenPracticeDocumentsAsync(Color accent)
        {
            if (_loadingPracticeDocuments || _documentsPractice is not { } practice || _practiceDocumentsButton is not { } button) return;
            _loadingPracticeDocuments = true;
            button.Enabled = false;
            try
            {
                List<string> files = await Task.Run(() => PracticeAttachmentStore.LoadUniquePaths(practice));
                if (IsDisposed || _documentsPractice?.Id != practice.Id) return;

                using DocumentSelectionForm dialog = new(accent, practice.Name, files);
                ShowTaskSideDialog(dialog);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                if (!IsDisposed && _documentsPractice?.Id == practice.Id)
                {
                    MessageBox.Show(this, error.Message, "Dateien der Praxis", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                _loadingPracticeDocuments = false;
                if (!IsDisposed) button.Enabled = _documentsPractice != null;
            }
        }

        protected IEnumerable<PracticeTask> GetOpenPracticeTasks(string practiceId) =>
            _openTasksByPractice?[practiceId] ?? [];

        protected void AddBottomActionButton(Button button)
        {
            button.Height = 34;
            button.Margin = new Padding(8, 0, 0, 0);
            BottomActionPanel.Controls.Add(button);
            BottomActionPanel.Controls.SetChildIndex(button, 1);
        }

        protected void ConfigureWideTaskWindow(int height, int minimumHeight)
        {
            MinimumSize = new Size(1080, minimumHeight);
            Size = new Size(1550, height);
            Load += (_, _) => FitTaskWindowToWorkArea();
        }

        protected void FitTaskWindowToWorkArea()
        {
            Size available = Screen.FromControl(Owner ?? this).WorkingArea.Size;
            MinimumSize = new Size(Math.Min(MinimumSize.Width, available.Width), Math.Min(MinimumSize.Height, available.Height));
            Size = new Size(Math.Min(Width, available.Width), Math.Min(Height, available.Height));
        }

        protected DialogResult ShowTaskSideDialog(Form form, Control? contactHistoryCard = null)
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            int width = Math.Min(contactHistoryCard?.Width ?? Math.Max(320, ClientSize.Width * 35 / 100), work.Width);
            int height = Math.Min(Height, work.Height);
            int left = contactHistoryCard == null
                ? ContentPanel.RectangleToScreen(ContentPanel.ClientRectangle).Right - width
                : contactHistoryCard.PointToScreen(Point.Empty).X;
            form.StartPosition = FormStartPosition.Manual;
            form.MinimumSize = new Size(width, Math.Min(form.MinimumSize.Height, height));
            form.MaximumSize = new Size(width, height);
            form.Bounds = new Rectangle(Math.Clamp(left, work.Left, work.Right - width),
                Math.Clamp(Top, work.Top, work.Bottom - height), width, height);
            return form.ShowDialog(this);
        }

        protected static Control CreateTaskNavigationCard(Button previous, Label position, Button random, Button next,
            bool wide, Color accentColor, Color surfaceColor)
        {
            TableLayoutPanel layout = new()
            {
                Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Padding = new Padding(18, 8, 18, 8)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide ? 120 : 86));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide ? 130 : 140));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, wide ? 120 : 86));
            previous.Margin = new Padding(0, 0, TaskSectionGap, 0);
            position.Margin = Padding.Empty;
            random.Margin = new Padding(0, 0, TaskSectionGap, 0);
            next.Margin = Padding.Empty;
            layout.Controls.Add(previous, 0, 0);
            layout.Controls.Add(position, 1, 0);
            layout.Controls.Add(random, 2, 0);
            layout.Controls.Add(next, 3, 0);
            Control card = CreateTaskSurface(accentColor, surfaceColor, layout);
            card.Margin = new Padding(0, 0, 0, TaskSectionGap);
            return card;
        }

        protected internal static void AddTaskTile(TableLayoutPanel layout, Control tile, int column, int row, int columnSpan = 1)
        {
            const int gap = 8;
            tile.Margin = new Padding(0, 0, column + columnSpan == layout.ColumnCount ? 0 : gap,
                row + 1 == layout.RowCount ? 0 : gap);
            layout.Controls.Add(tile, column, row);
            if (columnSpan > 1)
            {
                layout.SetColumnSpan(tile, columnSpan);
            }
        }

        private protected DocumentDeliveryDecision ConfirmDelivery(DocumentDispatchPart part)
        {
            DialogResult decision = MessageBox.Show(this,
                $"Der letzte Versand von „{part.Subject}“ hat einen unklaren Status. Prüfe die Zustellung mit der folgenden Nachrichten-ID.\n\n" +
                $"{part.MessageId}\n\nIst die Nachricht angekommen?\n\n" +
                "Ja übernimmt sie als gesendet. Wähle Nein nur, wenn der Versand sicher fehlgeschlagen ist. " +
                "Dieser Teil wird dann erneut gesendet. Abbrechen lässt den Status offen.",
                "Zustellung prüfen", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button3);
            return decision switch
            {
                DialogResult.Yes => DocumentDeliveryDecision.Delivered,
                DialogResult.No => DocumentDeliveryDecision.Resend,
                _ => DocumentDeliveryDecision.Cancel
            };
        }

        protected string? ConfirmTaskMailSend(MailSettings settings, int count)
        {
            string password;
            try
            {
                password = MailService.GetConfiguredSmtpPassword(settings);
            }
            catch (InvalidOperationException error)
            {
                MessageBox.Show(this, error.Message, "Mailversand", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            return MessageBox.Show(this,
                $"Sollen die {count} ausgewählten Mails jetzt über {settings.SmtpHost} gesendet werden?",
                "Mails senden", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
                == DialogResult.Yes ? password : null;
        }

        protected MailSendItem? CreateTaskMailItem(
            MailSettings settings, PracticeTask task, PracticeEntry practice,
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

        protected async Task SendTaskMailsAsync(
            MailSettings settings, string password, Button sendButton, int count,
            Func<IReadOnlyList<MailSendItem>> prepareItems, Action reload)
        {
            void PreventClose(object? sender, FormClosingEventArgs args) => args.Cancel = true;
            FormClosing += PreventClose;
            ContentPanel.Enabled = false;
            BottomActionPanel.Enabled = false;
            sendButton.Text = "Sende …";
            bool completed = false;
            try
            {
                IReadOnlyList<MailSendItem> items = prepareItems();
                MailSendBatchResult result = await _taskMailService.SendBatchAsync(settings, password, items,
                    progress => sendButton.Text = progress.Phase == MailSendPhase.Waiting
                        ? $"Weiter in {progress.SecondsUntilNext} s"
                        : $"Mail {progress.Index + 1} von {items.Count}");
                completed = result.FailureCount == 0 && result.RecordingFailures.Count == 0 && !result.StoppedEarly;
                string summary = result.FormatSummary();
                if (count > items.Count)
                {
                    summary += $"\nBereits gesendet und lokal nachgetragen: {count - items.Count}";
                }
                MessageBox.Show(this, summary, "Mailversand", MessageBoxButtons.OK,
                    completed ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception error)
            {
                MessageBox.Show(this, error.Message, "Mailversand konnte nicht abgeschlossen werden",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                FormClosing -= PreventClose;
                ContentPanel.Enabled = true;
                BottomActionPanel.Enabled = true;
            }

            if (completed)
            {
                Close();
            }
            else
            {
                reload();
            }
        }

        protected void AddPlaceholderText(string text)
        {
            Label label = new()
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = SystemColors.GrayText
            };

            ContentPanel.Controls.Add(label);
        }

        protected internal static Control CreateTaskCard(string title, Color accentColor, Control content, bool emphasized = false,
            Color? surfaceColor = null)
        {
            TableLayoutPanel body = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(14, 0, 14, 14)
            };

            body.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            Label titleLabel = new()
            {
                Text = title,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };

            content.Dock = DockStyle.Fill;
            content.Margin = Padding.Empty;

            body.Controls.Add(titleLabel, 0, 0);
            body.Controls.Add(content, 0, 1);
            return CreateTaskSurface(accentColor, surfaceColor ?? (emphasized ? Color.FromArgb(248, 251, 255) : Color.White), body);
        }

        private static Control CreateTaskSurface(Color accentColor, Color surfaceColor, Control content)
        {
            Panel card = new()
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = new Padding(1),
                BackColor = Color.FromArgb(215, 215, 215)
            };

            TableLayoutPanel shell = new()
            {
                Dock = DockStyle.Fill,
                BackColor = surfaceColor,
                ColumnCount = 2,
                RowCount = 1
            };

            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 10));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.Controls.Add(new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = accentColor }, 0, 0);
            content.Dock = DockStyle.Fill;
            content.Margin = Padding.Empty;
            shell.Controls.Add(content, 1, 0);
            card.Controls.Add(shell);
            return card;
        }
    }
}
