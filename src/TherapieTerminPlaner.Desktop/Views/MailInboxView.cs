using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using MimeKit;

namespace TherapieTerminPlaner
{
    public sealed class InboxRow
    {
        internal InboxRow(MailboxInboxItem item) => Item = item;
        internal MailboxInboxItem Item { get; }
        public string Status => Item.IsRead ? "Gelesen" : "Ungelesen";
        public string Sender => MailInboxView.FormatSender(Item);
        public string Subject => MailInboxView.FormatSubject(Item.Subject);
        public string Date => MailInboxView.FormatDate(Item.Date);
        public FontWeight Weight => Item.IsRead ? FontWeight.Normal : FontWeight.Bold;
    }

    /// <summary>IMAP-Posteingang mit Vorschau, Gelesen-Status, Papierkorb und Anhängen (MailInboxControl).</summary>
    internal sealed class MailInboxView : UserControl
    {
        private readonly MailService _mailService = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly Func<MailSettings, string, CancellationToken, Task<int>> _importReplies;
        private readonly Func<MimeMessage, Task> _prepareReply;
        private readonly CancellationTokenSource _lifetime = new();

        private readonly DataGrid _list = Ui.DataGrid();
        private readonly ComboBox _filter = new() { Width = 160 };
        private readonly TextBox _body = Ui.MultiLineBox(readOnly: true);
        private readonly TextBlock _subject = Ui.Text(bold: true, wrap: false, ellipsis: true);
        private readonly TextBlock _sender = Ui.Text(wrap: false, ellipsis: true);
        private readonly TextBlock _status = Ui.Text(wrap: false, ellipsis: true);
        private readonly ComboBox _attachments = new() { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        private readonly Button _refresh = new() { Content = "Abrufen" };
        private readonly Button _read = new() { Content = "Als gelesen" };
        private readonly Button _unread = new() { Content = "Als ungelesen" };
        private readonly Button _reply = new() { Content = "Antworten" };
        private readonly Button _trash = new() { Content = "In den Papierkorb" };
        private readonly Button _saveAttachment = new() { Content = "Anhang speichern", HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };

        private IReadOnlyList<MailboxInboxItem> _messages = Array.Empty<MailboxInboxItem>();
        private MailSettings? _settings;
        private MimeMessage? _preview;
        private CancellationTokenSource? _previewCancellation;
        private bool _busy;
        private bool _loadingRows;
        private int _mailboxRevision;

        private MailboxInboxItem? SelectedItem => (_list.SelectedItem as InboxRow)?.Item;

        public MailInboxView(Func<MailSettings, string, CancellationToken, Task<int>> importReplies, Func<MimeMessage, Task> prepareReply)
        {
            _importReplies = importReplies;
            _prepareReply = prepareReply;

            Grid layout = Ui.Grid("Auto,43*,57*,24");
            layout.Margin = new Thickness(10);
            _filter.ItemsSource = new[] { "Alle Nachrichten", "Ungelesen" };
            _filter.SelectedIndex = 0;
            StackPanel toolbar = Ui.Row(6, _refresh, _filter, _read, _unread, _reply, _trash);
            toolbar.Margin = new Thickness(0, 0, 0, 6);
            layout.Add(toolbar);

            _list.CanUserSortColumns = false;
            _list.Columns.Add(Ui.Column("Status", nameof(InboxRow.Status), 90));
            _list.Columns.Add(Ui.Column("Von", nameof(InboxRow.Sender), 310));
            _list.Columns.Add(Ui.FillColumn("Betreff", nameof(InboxRow.Subject), 1, 180));
            _list.Columns.Add(Ui.Column("Datum", nameof(InboxRow.Date), 145));
            _list.LoadingRow += (_, args) =>
                args.Row.FontWeight = args.Row.DataContext is InboxRow row ? row.Weight : FontWeight.Normal;
            layout.Add(_list, 1);

            Grid preview = Ui.Grid("24,22,*,36", "*,155");
            preview.Margin = new Thickness(0, 6, 0, 0);
            preview.Add(_subject, 0, 0, 1, 2);
            preview.Add(_sender, 1, 0, 1, 2);
            preview.Add(_body, 2, 0, 1, 2);
            _attachments.Margin = new Thickness(0, 4, 6, 0);
            _saveAttachment.Margin = new Thickness(0, 4, 0, 0);
            preview.Add(_attachments, 3);
            preview.Add(_saveAttachment, 3, 1);
            layout.Add(preview, 2);
            layout.Add(_status, 3);
            Content = layout;

            _refresh.Click += async (_, _) => await RefreshAsync();
            _filter.SelectionChanged += (_, _) => RenderMessages(SelectedItem);
            _list.SelectionChanged += (_, _) => { if (!_loadingRows) StartPreview(); };
            _read.Click += async (_, _) => await SetReadAsync(true);
            _unread.Click += async (_, _) => await SetReadAsync(false);
            _trash.Click += async (_, _) => await MoveToTrashAsync();
            _reply.Click += async (_, _) => { if (_preview != null) await _prepareReply(_preview); };
            _attachments.SelectionChanged += (_, _) => UpdateButtons();
            _saveAttachment.Click += async (_, _) => await SaveAttachmentAsync();
            DetachedFromVisualTree += (_, _) => { };
            UpdateButtons();
        }

        public async Task EnsureLoadedAsync()
        {
            if (_settings == null && !_busy) await RefreshAsync();
        }

        public void ResetMailbox()
        {
            _mailboxRevision++;
            _settings = null;
            _messages = Array.Empty<MailboxInboxItem>();
            RenderMessages();
            _status.Text = "";
        }

        internal Task RefreshAfterAutomaticCheckAsync() => RefreshAsync(analyze: false);

        internal void ShowAutomaticCheckError(string message)
        {
            if (!_busy) _status.Text = message;
        }

        public void Shutdown()
        {
            _lifetime.Cancel();
            _previewCancellation?.Cancel();
            _preview?.Dispose();
        }

        private Task RefreshAsync(bool analyze = true) => RunAsync("Posteingang wird abgerufen …", async token =>
        {
            MailSettings settings = _settingsStore.Load().Mail;
            string password = MailService.GetConfiguredImapPassword(settings);
            MailboxInboxItem? previous = IsSameMailbox(_settings, settings) ? SelectedItem : null;
            int revision = _mailboxRevision;
            IReadOnlyList<MailboxInboxItem> messages = await _mailService.ListInboxAsync(settings, password, token);
            token.ThrowIfCancellationRequested();
            if (revision != _mailboxRevision) return;
            _settings = settings;
            _messages = messages;
            RenderMessages(previous);
            ShowCount();
            if (analyze)
            {
                int count = await _importReplies(settings, password, token);
                token.ThrowIfCancellationRequested();
                if (revision == _mailboxRevision && count > 0) _status.Text += $" | {count} neu ausgewertet";
            }
        }, showErrors: analyze);

        private void RenderMessages(MailboxInboxItem? selected = null)
        {
            _loadingRows = true;
            try
            {
                List<InboxRow> rows = _messages.Where(item => _filter.SelectedIndex != 1 || !item.IsRead)
                    .Select(item => new InboxRow(item)).ToList();
                _list.ItemsSource = rows;
                InboxRow? selection = rows.FirstOrDefault(row =>
                    selected != null && selected.Uid == row.Item.Uid && selected.UidValidity == row.Item.UidValidity) ?? rows.FirstOrDefault();
                _list.SelectedItem = selection;
            }
            finally
            {
                _loadingRows = false;
            }

            StartPreview();
        }

        private async void StartPreview()
        {
            _previewCancellation?.Cancel();
            _previewCancellation?.Dispose();
            _previewCancellation = null;
            _preview?.Dispose();
            _preview = null;
            _attachments.ItemsSource = null;
            MailboxInboxItem? item = SelectedItem;
            _subject.Text = item == null ? "" : FormatSubject(item.Subject);
            _sender.Text = item == null ? "" : $"{FormatSender(item)}   {FormatDate(item.Date)}";
            _body.Text = "";
            UpdateButtons();
            if (item == null || _settings == null) return;

            CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            _previewCancellation = cancellation;
            CancellationToken token = cancellation.Token;
            _body.Text = "Vorschau wird geladen …";
            try
            {
                MailSettings settings = _settings;
                MimeMessage message = await _mailService.ReadInboxMessageAsync(settings, MailService.GetConfiguredImapPassword(settings), item, token);
                if (token.IsCancellationRequested)
                {
                    message.Dispose();
                    return;
                }

                _preview = message;
                _body.Text = _mailService.GetReadableMailBody(message).ReplaceLineEndings(Environment.NewLine);
                List<InboxAttachment> attachments = new();
                foreach (MimePart part in message.Attachments.OfType<MimePart>())
                {
                    string name = Path.GetFileName(part.FileName) ?? "Anhang";
                    if (part.Content != null) attachments.Add(new InboxAttachment(name, part.Content));
                }

                _attachments.ItemsSource = attachments;
                if (attachments.Count > 0) _attachments.SelectedIndex = 0;
                UpdateButtons();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception error)
            {
                if (!token.IsCancellationRequested)
                {
                    MailDiagnostics.Failure(MailDebugArea.Empfang, $"Vorschau für UID {item.Uid.Id} fehlgeschlagen", error);
                    _body.Text = $"Die Vorschau konnte nicht geladen werden. {error.Message}";
                }
            }
        }

        private Task SetReadAsync(bool read) => RunAsync("Gelesen-Status wird gespeichert …", async token =>
        {
            if (SelectedItem is not { } item || _settings is not { } settings) return;
            int revision = _mailboxRevision;
            await _mailService.SetInboxReadAsync(settings, MailService.GetConfiguredImapPassword(settings), item, read, token);
            token.ThrowIfCancellationRequested();
            if (revision != _mailboxRevision) return;
            _messages = _messages.Select(message => message == item ? message with { IsRead = read } : message).ToList();
            RenderMessages(item);
            ShowCount();
        });

        private async Task MoveToTrashAsync()
        {
            if (SelectedItem == null || !await Dialogs.ConfirmAsync(this, "Diese Nachricht in den IMAP-Papierkorb verschieben?", "Posteingang"))
            {
                return;
            }

            await RunAsync("Nachricht wird verschoben …", async token =>
            {
                if (SelectedItem is not { } item || _settings is not { } settings) return;
                int revision = _mailboxRevision;
                await _mailService.MoveInboxMessageToTrashAsync(settings, MailService.GetConfiguredImapPassword(settings), item, token);
                token.ThrowIfCancellationRequested();
                if (revision != _mailboxRevision) return;
                _messages = _messages.Where(message => message != item).ToList();
                RenderMessages();
                ShowCount();
            });
        }

        private async Task SaveAttachmentAsync()
        {
            if (_attachments.SelectedItem is not InboxAttachment attachment) return;
            string? path = await Dialogs.SaveFileAsync(this, "Anhang speichern", attachment.Name);
            if (path == null) return;
            await RunAsync("Anhang wird gespeichert …", async token =>
            {
                await using FileStream destination = File.Create(path);
                await attachment.Content.DecodeToAsync(destination, token);
                token.ThrowIfCancellationRequested();
                _status.Text = "Anhang gespeichert.";
            });
        }

        private async Task RunAsync(string status, Func<CancellationToken, Task> operation, bool showErrors = true)
        {
            if (_busy) return;
            _busy = true;
            _status.Text = status;
            UpdateButtons();
            CancellationToken token = _lifetime.Token;
            try
            {
                await operation(token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception error)
            {
                if (!token.IsCancellationRequested)
                {
                    MailDiagnostics.Failure(MailDebugArea.Empfang, status, error);
                    _status.Text = error.Message;
                    if (showErrors) await Dialogs.ShowAsync(this, error.Message, "Posteingang", DialogIcon.Warning);
                }
            }
            finally
            {
                _busy = false;
                UpdateButtons();
            }
        }

        private void UpdateButtons()
        {
            MailboxInboxItem? item = SelectedItem;
            _refresh.IsEnabled = !_busy;
            _filter.IsEnabled = !_busy;
            _list.IsEnabled = !_busy;
            _read.IsEnabled = !_busy && item is { IsRead: false };
            _unread.IsEnabled = !_busy && item is { IsRead: true };
            _trash.IsEnabled = !_busy && item != null;
            _reply.IsEnabled = !_busy && _preview != null;
            _attachments.IsEnabled = !_busy && _attachments.ItemCount > 0;
            _saveAttachment.IsEnabled = !_busy && _attachments.SelectedItem is InboxAttachment attachment &&
                                       AttachmentPolicy.IsAllowedAttachmentPath(attachment.Name);
        }

        private void ShowCount()
        {
            string account = _settings?.EmailAddress ?? "";
            _status.Text = $"{account} | {_messages.Count} Nachricht(en), {_messages.Count(item => !item.IsRead)} ungelesen";
        }

        private static bool IsSameMailbox(MailSettings? previous, MailSettings next) =>
            previous?.UserName == next.UserName && previous.ImapHost == next.ImapHost &&
            previous.ImapPort == next.ImapPort && previous.ImapUseSsl == next.ImapUseSsl;

        internal static string FormatSender(MailboxInboxItem item) => string.IsNullOrWhiteSpace(item.FromName)
            ? item.FromAddress : $"{item.FromName} <{item.FromAddress}>";

        internal static string FormatSubject(string subject) => string.IsNullOrWhiteSpace(subject) ? "(Ohne Betreff)" : subject;

        internal static string FormatDate(DateTimeOffset date) =>
            date == DateTimeOffset.MinValue ? "" : date.LocalDateTime.ToString("dd.MM.yyyy HH:mm");

        private sealed record InboxAttachment(string Name, IMimeContent Content)
        {
            public override string ToString() => Name;
        }
    }

    public sealed class SentRow
    {
        internal SentRow(MailHistoryEntry entry) => Entry = entry;
        internal MailHistoryEntry Entry { get; }
        public string Date => SentMailView.FormatDate(Entry);
        public string To => Entry.To;
        public string Subject => Entry.Subject;
    }

    /// <summary>Gesendete Mails im Klartext (SentMailControl).</summary>
    internal sealed class SentMailView : UserControl
    {
        private readonly DataGrid _messages = Ui.DataGrid();
        private readonly TextBox _preview = Ui.MultiLineBox(readOnly: true);
        private bool _loading;

        public SentMailView()
        {
            _messages.CanUserSortColumns = false;
            _messages.Columns.Add(Ui.Column("Gesendet", nameof(SentRow.Date), 150));
            _messages.Columns.Add(Ui.Column("An", nameof(SentRow.To), 255));
            _messages.Columns.Add(Ui.FillColumn("Betreff", nameof(SentRow.Subject)));
            Grid layout = Ui.Grid("45*,55*");
            layout.Margin = new Thickness(12);
            layout.Add(_messages);
            _preview.Margin = new Thickness(0, 8, 0, 0);
            layout.Add(_preview, 1);
            Content = layout;
            _messages.SelectionChanged += (_, _) => { if (!_loading) ShowSelectedMessage(); };
        }

        internal void ShowMessages(IReadOnlyList<MailHistoryEntry> history)
        {
            string? previous = (_messages.SelectedItem as SentRow)?.Entry.Id;
            _loading = true;
            try
            {
                List<SentRow> rows = history.Select(entry => new SentRow(entry)).ToList();
                _messages.ItemsSource = rows;
                _messages.SelectedItem = rows.FirstOrDefault(row => row.Entry.Id == previous) ?? rows.FirstOrDefault();
            }
            finally
            {
                _loading = false;
            }

            ShowSelectedMessage();
        }

        private void ShowSelectedMessage()
        {
            if ((_messages.SelectedItem as SentRow)?.Entry is not { } message)
            {
                _preview.Text = "Keine gesendeten Nachrichten.";
                return;
            }

            List<string> lines = new()
            {
                message.Subject, $"Von: {message.From}", $"An: {message.To}", $"Gesendet: {FormatDate(message)}"
            };
            if (message.AttachmentFileNames is { Count: > 0 }) lines.Add("Anhänge: " + string.Join(", ", message.AttachmentFileNames));
            lines.Add("");
            lines.Add((message.BodyText ?? "").ReplaceLineEndings(Environment.NewLine));
            _preview.Text = string.Join(Environment.NewLine, lines);
            _preview.CaretIndex = 0;
        }

        internal static string FormatDate(MailHistoryEntry message) =>
            DateTextFormatter.ParseSortTimestamp(message.SortTimestamp)?.ToString("dd.MM.yyyy HH:mm") ?? message.SentOrReceivedAt;
    }
}
