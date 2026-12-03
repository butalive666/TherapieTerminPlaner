using MailKit;
using MimeKit;

namespace TherapieTerminPlaner
{
    internal sealed class MailInboxControl : UserControl
    {
        private readonly MailService _mailService = new();
        private readonly AppSettingsStore _settingsStore = new();
        private readonly Func<MailSettings, string, CancellationToken, Task<int>> _importReplies;
        private readonly Action<MimeMessage> _prepareReply;
        private readonly CancellationTokenSource _lifetime = new();

        private readonly DataGridView _list = new()
        {
            Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = SystemColors.Window
        };
        private readonly ComboBox _filter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 135 };
        private readonly TextBox _body = new()
        {
            Dock = DockStyle.Fill, ReadOnly = true, Multiline = true,
            ScrollBars = ScrollBars.Vertical, BackColor = SystemColors.Window
        };
        private readonly Label _subject = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label _sender = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label _status = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly ComboBox _attachments = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Button _refresh = new() { Text = "Abrufen", AutoSize = true };
        private readonly Button _read = new() { Text = "Als gelesen", AutoSize = true };
        private readonly Button _unread = new() { Text = "Als ungelesen", AutoSize = true };
        private readonly Button _reply = new() { Text = "Antworten", AutoSize = true };
        private readonly Button _trash = new() { Text = "In den Papierkorb", AutoSize = true };
        private readonly Button _saveAttachment = new() { Text = "Anhang speichern", Dock = DockStyle.Fill };
        private readonly Font _unreadFont;

        private IReadOnlyList<MailboxInboxItem> _messages = Array.Empty<MailboxInboxItem>();
        private MailSettings? _settings;
        private MimeMessage? _preview;
        private CancellationTokenSource? _previewCancellation;
        private bool _busy;
        private bool _loadingRows;
        private int _mailboxRevision;

        private MailboxInboxItem? SelectedItem => _list.CurrentRow?.Tag as MailboxInboxItem;

        public MailInboxControl(Func<MailSettings, string, CancellationToken, Task<int>> importReplies, Action<MimeMessage> prepareReply)
        {
            _importReplies = importReplies;
            _prepareReply = prepareReply;
            _unreadFont = new Font(_list.Font, FontStyle.Bold);
            Dock = DockStyle.Fill;
            BuildLayout();
            UpdateButtons();
        }

        public async Task EnsureLoadedAsync()
        {
            if (_settings == null && !_busy && !IsDisposed)
            {
                await RefreshAsync();
            }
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
            if (!_busy && !IsDisposed) _status.Text = message;
        }

        private void BuildLayout()
        {
            TableLayoutPanel layout = new() { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1, Padding = new Padding(10) };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 43));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 57));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));

            FlowLayoutPanel toolbar = new() { AutoSize = true, Dock = DockStyle.Fill };
            _filter.Items.AddRange(new object[] { "Alle Nachrichten", "Ungelesen" });
            _filter.SelectedIndex = 0;
            toolbar.Controls.AddRange(new Control[] { _refresh, _filter, _read, _unread, _reply, _trash });

            _list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Status", Width = 85, SortMode = DataGridViewColumnSortMode.NotSortable });
            _list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Von", Width = 310, SortMode = DataGridViewColumnSortMode.NotSortable });
            _list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Betreff", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 180, SortMode = DataGridViewColumnSortMode.NotSortable });
            _list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Datum", Width = 145, SortMode = DataGridViewColumnSortMode.NotSortable });

            TableLayoutPanel preview = new() { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 2 };
            preview.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            preview.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
            preview.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
            preview.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            preview.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            preview.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            preview.Controls.Add(_subject, 0, 0);
            preview.Controls.Add(_sender, 0, 1);
            preview.Controls.Add(_body, 0, 2);
            preview.SetColumnSpan(_subject, 2);
            preview.SetColumnSpan(_sender, 2);
            preview.SetColumnSpan(_body, 2);
            preview.Controls.Add(_attachments, 0, 3);
            preview.Controls.Add(_saveAttachment, 1, 3);

            layout.Controls.Add(toolbar, 0, 0);
            layout.Controls.Add(_list, 0, 1);
            layout.Controls.Add(preview, 0, 2);
            layout.Controls.Add(_status, 0, 3);
            Controls.Add(layout);

            _refresh.Click += async (_, _) => await RefreshAsync();
            _filter.SelectedIndexChanged += (_, _) => RenderMessages(SelectedItem);
            _list.SelectionChanged += (_, _) => { if (!_loadingRows) StartPreview(); };
            _read.Click += async (_, _) => await SetReadAsync(true);
            _unread.Click += async (_, _) => await SetReadAsync(false);
            _trash.Click += async (_, _) => await MoveToTrashAsync();
            _reply.Click += (_, _) => { if (_preview != null) _prepareReply(_preview); };
            _attachments.SelectedIndexChanged += (_, _) => UpdateButtons();
            _saveAttachment.Click += async (_, _) => await SaveAttachmentAsync();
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
                if (revision == _mailboxRevision && count > 0)
                    _status.Text += $" | {count} neu ausgewertet";
            }
        }, showErrors: analyze);

        private void RenderMessages(MailboxInboxItem? selected = null)
        {
            _loadingRows = true;
            try
            {
                _list.Rows.Clear();
                DataGridViewRow? selection = null;
                foreach (MailboxInboxItem item in _messages.Where(item => _filter.SelectedIndex != 1 || !item.IsRead))
                {
                    int index = _list.Rows.Add(item.IsRead ? "Gelesen" : "Ungelesen",
                        FormatSender(item), FormatSubject(item.Subject), FormatDate(item.Date));
                    DataGridViewRow row = _list.Rows[index];
                    row.Tag = item;
                    if (!item.IsRead)
                    {
                        row.DefaultCellStyle.Font = _unreadFont;
                    }

                    if (selected?.Uid == item.Uid && selected.UidValidity == item.UidValidity)
                    {
                        selection = row;
                    }
                }

                selection ??= _list.Rows.Count > 0 ? _list.Rows[0] : null;
                if (selection != null)
                {
                    _list.CurrentCell = selection.Cells[0];
                    selection.Selected = true;
                }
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
            _attachments.Items.Clear();
            MailboxInboxItem? item = SelectedItem;
            _subject.Text = item == null ? "" : FormatSubject(item.Subject);
            _sender.Text = item == null ? "" : $"{FormatSender(item)}   {FormatDate(item.Date)}";
            _body.Clear();
            UpdateButtons();
            if (item == null || _settings == null || IsDisposed)
            {
                return;
            }

            var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            _previewCancellation = cancellation;
            CancellationToken token = cancellation.Token;
            _body.Text = "Vorschau wird geladen …";
            try
            {
                MailSettings settings = _settings;
                MimeMessage message = await _mailService.ReadInboxMessageAsync(settings,
                    MailService.GetConfiguredImapPassword(settings), item, token);
                if (token.IsCancellationRequested)
                {
                    message.Dispose();
                    return;
                }
                _preview = message;
                _body.Text = _mailService.GetReadableMailBody(message).ReplaceLineEndings(Environment.NewLine);
                foreach (MimePart part in message.Attachments.OfType<MimePart>())
                {
                    string name = Path.GetFileName(part.FileName) ?? "Anhang";
                    if (part.Content != null)
                    {
                        _attachments.Items.Add(new InboxAttachment(name, part.Content));
                    }
                }
                if (_attachments.Items.Count > 0)
                {
                    _attachments.SelectedIndex = 0;
                }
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

        private Task MoveToTrashAsync()
        {
            if (SelectedItem == null || MessageBox.Show(this, "Diese Nachricht in den IMAP-Papierkorb verschieben?",
                    "Posteingang", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                return Task.CompletedTask;
            }

            return RunAsync("Nachricht wird verschoben …", async token =>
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

        private Task SaveAttachmentAsync()
        {
            if (_attachments.SelectedItem is not InboxAttachment attachment) return Task.CompletedTask;

            using SaveFileDialog dialog = new() { FileName = attachment.Name, Title = "Anhang speichern" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return Task.CompletedTask;
            string path = dialog.FileName;

            return RunAsync("Anhang wird gespeichert …", async token =>
            {
                await using FileStream destination = File.Create(path);
                await attachment.Content.DecodeToAsync(destination, token);
                token.ThrowIfCancellationRequested();
                _status.Text = "Anhang gespeichert.";
            });
        }

        private async Task RunAsync(
            string status, Func<CancellationToken, Task> operation, bool showErrors = true)
        {
            if (_busy || IsDisposed) return;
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
                    if (showErrors)
                        MessageBox.Show(this, error.Message, "Posteingang", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            finally
            {
                _busy = false;
                if (!IsDisposed) UpdateButtons();
            }
        }

        private void UpdateButtons()
        {
            MailboxInboxItem? item = SelectedItem;
            _refresh.Enabled = !_busy;
            _filter.Enabled = !_busy;
            _list.Enabled = !_busy;
            _read.Enabled = !_busy && item is { IsRead: false };
            _unread.Enabled = !_busy && item is { IsRead: true };
            _trash.Enabled = !_busy && item != null;
            _reply.Enabled = !_busy && _preview != null;
            _attachments.Enabled = !_busy && _attachments.Items.Count > 0;
            _saveAttachment.Enabled = !_busy && _attachments.SelectedItem is InboxAttachment attachment &&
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

        private static string FormatSender(MailboxInboxItem item) => string.IsNullOrWhiteSpace(item.FromName)
            ? item.FromAddress : $"{item.FromName} <{item.FromAddress}>";

        private static string FormatSubject(string subject) => string.IsNullOrWhiteSpace(subject) ? "(Ohne Betreff)" : subject;
        private static string FormatDate(DateTimeOffset date) => date == DateTimeOffset.MinValue ? "" : date.LocalDateTime.ToString("dd.MM.yyyy HH:mm");

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed)
            {
                _lifetime.Cancel();
                _previewCancellation?.Cancel();
                _previewCancellation?.Dispose();
                _preview?.Dispose();
                _lifetime.Dispose();
                _unreadFont.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed record InboxAttachment(string Name, IMimeContent Content)
        {
            public override string ToString() => Name;
        }
    }
}
