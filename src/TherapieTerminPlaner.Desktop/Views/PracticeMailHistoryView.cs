using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using MimeKit;

namespace TherapieTerminPlaner
{
    internal sealed class PracticeMailHistoryView : UserControl
    {
        private readonly PracticeEntry _practice;
        private readonly MailHistoryStore _store = new();
        private readonly DataGrid _list = Ui.DataGrid();
        private readonly Button _open = Ui.Button("Mail öffnen");
        private readonly Button _reply = Ui.Button("Antwort verfassen");
        private readonly TextBlock _empty = Ui.Text("Keine Mails zu dieser Praxis.");

        internal IReadOnlyList<MailHistoryEntry> Entries { get; private set; } = [];
        internal event Action? MailQueued;

        internal PracticeMailHistoryView(PracticeEntry practice)
        {
            _practice = practice;
            _list.Columns.Add(Ui.Column("Zeitpunkt", nameof(MailHistoryEntry.SentOrReceivedAt), 122));
            _list.Columns.Add(Ui.Column("Richtung", nameof(MailHistoryEntry.Direction), 95));
            _list.Columns.Add(Ui.Column("Typ", nameof(MailHistoryEntry.MailType), 128));
            _list.Columns.Add(Ui.FillColumn("Betreff", nameof(MailHistoryEntry.Subject), 1, 140));
            _list.Columns.Add(Ui.Column("Analyse", nameof(MailHistoryEntry.AnalysisSummary), 220));
            _list.SelectionChanged += (_, _) => UpdateButtons();
            _list.DoubleTapped += async (_, args) =>
            {
                if (args.Source is Visual visual && visual.FindAncestorOfType<DataGridRow>(includeSelf: true) != null)
                    await OpenSelectedAsync();
            };
            _open.Click += async (_, _) => await OpenSelectedAsync();
            _reply.Click += async (_, _) =>
            {
                if (_list.SelectedItem is MailHistoryEntry entry) await QueueReplyAsync(entry);
            };

            Grid layout = Ui.Grid("Auto,*");
            var actions = Ui.Row(6, _open, _reply);
            actions.Margin = new Thickness(0, 0, 0, 6);
            layout.Add(actions);
            layout.Add(_list, 1);
            layout.Add(_empty, 1);
            Content = layout;
            LoadHistory();
        }

        private void LoadHistory()
        {
            string? selected = (_list.SelectedItem as MailHistoryEntry)?.Id;
            Entries = _store.LoadForPractice(_practice, includeLegacy: true);
            _list.ItemsSource = Entries;
            _list.IsVisible = Entries.Count > 0;
            _empty.IsVisible = Entries.Count == 0;
            _list.SelectedItem = Entries.FirstOrDefault(entry => entry.Id == selected) ?? Entries.FirstOrDefault();
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            _open.IsEnabled = _list.SelectedItem is MailHistoryEntry;
            _reply.IsEnabled = _list.SelectedItem is MailHistoryEntry entry && IsIncoming(entry);
        }

        private async Task OpenSelectedAsync()
        {
            if (_list.SelectedItem is not MailHistoryEntry entry || Dialogs.OwnerOf(this) is not { } owner) return;
            var detail = new PracticeHistoryMailWindow(entry, IsIncoming(entry));
            if (await detail.ShowDialog<bool>(owner)) await QueueReplyAsync(entry);
        }

        private async Task QueueReplyAsync(MailHistoryEntry source)
        {
            if (!IsIncoming(source) || Dialogs.OwnerOf(this) is not { } owner) return;
            if (!MailboxAddress.TryParse(source.From, out MailboxAddress? recipient))
            {
                await Dialogs.ShowAsync(owner, "Die ursprüngliche Nachricht enthält keine gültige Antwortadresse.", "Antwort verfassen", DialogIcon.Warning);
                return;
            }

            try
            {
                var reply = new MailReplyDraftWindow(_practice, source, recipient.Address);
                if (!await reply.ShowDialog<bool>(owner)) return;
                _store.Append(reply.DraftEntry);
                LoadHistory();
                MailQueued?.Invoke();
            }
            catch (Exception error)
            {
                await Dialogs.ShowAsync(owner, error.Message, "Antwort konnte nicht vorbereitet werden", DialogIcon.Warning);
            }
        }

        private static bool IsIncoming(MailHistoryEntry entry) =>
            string.Equals(entry.Direction, "Eingehend", StringComparison.OrdinalIgnoreCase);
    }

    internal sealed class PracticeHistoryMailWindow : TaskWorkWindowBase
    {
        internal PracticeHistoryMailWindow(MailHistoryEntry entry, bool canReply) : base("Mailverlauf")
        {
            Width = 800;
            Height = 620;
            MinWidth = 520;
            MinHeight = 420;
            HeaderLabel.Text = string.IsNullOrWhiteSpace(entry.Subject) ? "Ohne Betreff" : entry.Subject;
            CloseButton.IsCancel = true;
            var body = Ui.MultiLineBox(readOnly: true);
            var lines = new List<string>
            {
                $"{entry.Direction} · {entry.SentOrReceivedAt}",
                $"Von: {entry.From}",
                $"An: {entry.To}"
            };
            if (!string.IsNullOrWhiteSpace(entry.MailType)) lines.Add($"Typ: {entry.MailType}");
            if (!string.IsNullOrWhiteSpace(entry.AnalysisSummary)) lines.Add($"Analyse: {entry.AnalysisSummary}");
            if (entry.AttachmentFileNames is { Count: > 0 })
                lines.Add("Anhänge: " + string.Join(", ", entry.AttachmentFileNames));
            body.Text = string.Join("\n", lines) + "\n\n" + entry.BodyText;
            ContentPanel.Children.Add(CreateTaskCard("Nachricht", Ui.Rgb(79, 119, 196), body));

            if (canReply)
            {
                Button reply = Ui.Button("Antwort verfassen", 145);
                reply.Click += (_, _) => Close(true);
                AddBottomActionButton(reply);
            }
        }
    }

    internal sealed class PracticeDocumentsView : UserControl
    {
        private readonly PracticeEntry _practice;
        private readonly DataGrid _list = Ui.DataGrid();
        private readonly Button _open = Ui.Button("Öffnen", 90);
        private readonly TextBlock _empty = Ui.Text("Keine Dokumente zu dieser Praxis.");

        internal PracticeDocumentsView(PracticeEntry practice)
        {
            _practice = practice;
            _list.Columns.Add(Ui.FillColumn("Datei", nameof(DocumentRow.Name), 48, 132));
            _list.Columns.Add(Ui.FillColumn("Zuordnung", nameof(DocumentRow.Origin), 28, 99));
            _list.Columns.Add(Ui.FillColumn("Status", nameof(DocumentRow.Status), 24, 108));
            _list.SelectionChanged += (_, _) => UpdateButton();
            _list.DoubleTapped += async (_, args) =>
            {
                if (args.Source is Visual visual && visual.FindAncestorOfType<DataGridRow>(includeSelf: true) != null)
                    await OpenSelectedAsync();
            };
            _open.Click += async (_, _) => await OpenSelectedAsync();

            Grid layout = Ui.Grid("Auto,*");
            _open.Margin = new Thickness(0, 0, 0, 6);
            layout.Add(_open);
            layout.Add(_list, 1);
            layout.Add(_empty, 1);
            Content = layout;
            UpdateButton();
        }

        internal void LoadFiles(IReadOnlyList<MailHistoryEntry> history)
        {
            List<DocumentRow> rows = [];
            HashSet<string> linkedPaths = new(StringComparer.OrdinalIgnoreCase);
            AddMailFiles("Eingehend", "Empfangen");
            AddMailFiles("Ausgehend", "Gesendet");
            foreach (string path in AttachmentPolicy.GetAllowedFilesFromFolder(AppPaths.GetPracticeDocumentsFolderPath(_practice)))
            {
                if (!linkedPaths.Contains(path)) rows.Add(new DocumentRow(Path.GetFileName(path), "Ohne Versandzuordnung", path));
            }
            _list.ItemsSource = rows;
            _list.IsVisible = rows.Count > 0;
            _empty.IsVisible = rows.Count == 0;
            _list.SelectedItem = rows.FirstOrDefault();
            UpdateButton();

            void AddMailFiles(string direction, string origin)
            {
                HashSet<string> shown = new(StringComparer.OrdinalIgnoreCase);
                foreach (MailHistoryEntry entry in history.Where(mail => !mail.IsQueuedForSend &&
                             string.Equals(mail.Direction, direction, StringComparison.OrdinalIgnoreCase)))
                {
                    List<string> paths = entry.AttachmentPaths ?? [];
                    List<string> names = entry.AttachmentFileNames ?? [];
                    HashSet<string> linkedNames = new(StringComparer.OrdinalIgnoreCase);
                    for (int index = 0; index < paths.Count; index++)
                    {
                        string path = paths[index];
                        if (string.IsNullOrWhiteSpace(path)) continue;
                        linkedPaths.Add(path);
                        string name = names.Count == paths.Count && !string.IsNullOrWhiteSpace(names[index])
                            ? names[index] : Path.GetFileName(path);
                        linkedNames.Add(name);
                        if (shown.Add(path)) rows.Add(new DocumentRow(name, origin, path));
                    }
                    foreach (string name in names)
                    {
                        if (!string.IsNullOrWhiteSpace(name) && !linkedNames.Contains(name) && shown.Add(name))
                            rows.Add(new DocumentRow(name, origin, null));
                    }
                }
            }
        }

        private void UpdateButton() =>
            _open.IsEnabled = _list.SelectedItem is DocumentRow { IsAvailable: true };

        private async Task OpenSelectedAsync()
        {
            if (_list.SelectedItem is not DocumentRow { IsAvailable: true, Path: { } path }) return;
            try
            {
                AttachmentPolicy.OpenAllowedFile(path);
            }
            catch (Exception error)
            {
                await Dialogs.ShowAsync(this, error.Message, "Dokument konnte nicht geöffnet werden", DialogIcon.Warning);
                UpdateButton();
            }
        }

        private sealed record DocumentRow(string Name, string Origin, string? Path)
        {
            public bool IsAvailable => Path != null && File.Exists(Path) && AttachmentPolicy.IsAllowedAttachmentPath(Path);
            public string Status => IsAvailable ? "Verfügbar" : "Nicht verfügbar";
        }
    }
}
