using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace TherapieTerminPlaner
{
    internal sealed class PracticeEditWindow : TaskWorkWindowBase
    {
        private readonly List<Action<PracticeEntry>> _edits = new();

        internal event Action? MailQueued;

        internal PracticeEditWindow(PracticeEntry practice, Action<PracticeEditWindow>? saveExisting = null)
            : base(saveExisting == null ? "Praxis hinzufügen" : "Praxisdetails")
        {
            bool existing = saveExisting != null;
            Width = 1120;
            SizeToContent = SizeToContent.Height;
            MinWidth = 740;
            MinHeight = 510;
            HeaderLabel.Text = existing ? practice.Name : "Praxis hinzufügen";
            Opened += (_, _) => FitPracticeWindowToWorkArea();

            TextBox name = Field(practice.Name, (entry, value) => entry.Name = value);
            TextBox hours = Field(practice.OpeningHours, (entry, value) => entry.OpeningHours = value, multiline: true);
            hours.MinHeight = 42;

            Grid contact = Fields(
                ("Name", name),
                ("Fachrichtung", Field(practice.Typ, (entry, value) => entry.Typ = value)),
                ("E-Mail", Field(practice.Email, (entry, value) => entry.Email = value)),
                ("Telefon", Field(practice.Telefon, (entry, value) => entry.Telefon = value)),
                ("Website", Field(practice.Website, (entry, value) => entry.Website = value)),
                ("Straße", Field(practice.Strasse, (entry, value) => entry.Strasse = value)),
                ("PLZ", Field(practice.PLZ, (entry, value) => entry.PLZ = value)),
                ("Ort", Field(practice.Ort, (entry, value) => entry.Ort = value)),
                ("Quelle", Field(practice.Quelle, (entry, value) => entry.Quelle = value)),
                ("Öffnungszeiten", hours));
            Grid status = Fields(
                ("Status", Choice(practice.Status, PracticeRules.Statuses, (entry, value) =>
                    entry.Status = value.Length == 0 ? "Neu" : value)),
                ("Erstkontakt", Field(practice.ErsteAnfrageAm, (entry, value) => entry.ErsteAnfrageAm = value)),
                ("Letzte Anfrage", Field(practice.LetzteAnfrageAm, (entry, value) => entry.LetzteAnfrageAm = value)),
                ("Antwort?", Choice(practice.HatAntwort, ["Ja", "Nein"], (entry, value) => entry.HatAntwort = value)),
                ("Letzte Antwort", Field(practice.LetzteAntwortAm, (entry, value) => entry.LetzteAntwortAm = value)),
                ("Wartezeit / Termin", Field(practice.WartezeitOderTermin, (entry, value) => entry.WartezeitOderTermin = value)),
                ("Nächste Aktion", Field(practice.NaechsteAktion, (entry, value) => entry.NaechsteAktion = value)),
                ("Wiedervorlage", Field(practice.WiedervorlageAm, (entry, value) => entry.WiedervorlageAm = value)),
                ("Priorität", new TextBox { Text = practice.Prioritaet.ToString(), IsReadOnly = true }),
                ("Datenqualität", new TextBox { Text = practice.QualityScore.ToString(), IsReadOnly = true }));

            Grid cards = Ui.Grid(existing ? "Auto,138,238" : "Auto,138", "*,*");
            cards.Add(DetailsCard("Praxis und Kontakt", Ui.Rgb(79, 119, 196), contact), 0, 0);
            cards.Add(DetailsCard("Status und Wiedervorlage", Ui.Rgb(83, 176, 112), status), 0, 1);
            TextBox notes = Field(practice.Notizen, (entry, value) => entry.Notizen = value, multiline: true);
            AutomationProperties.SetName(notes, "Notizen");
            cards.Add(DetailsCard("Notizen", Ui.Rgb(238, 204, 92), notes), 1, 0, 1, existing ? 1 : 2);
            if (existing)
            {
                var history = new PracticeMailHistoryView(practice);
                var documents = new PracticeDocumentsView(practice);
                documents.LoadFiles(history.Entries);
                history.MailQueued += () =>
                {
                    documents.LoadFiles(history.Entries);
                    MailQueued?.Invoke();
                };
                cards.Add(DetailsCard("Offene Aufgaben", Ui.Rgb(231, 126, 55), OpenTasks(practice.Id)), 1, 1);
                cards.Add(DetailsCard("Mailverlauf", Ui.Rgb(79, 119, 196), history), 2, 0);
                cards.Add(DetailsCard("Dokumente", Ui.Rgb(156, 119, 210), documents), 2, 1);
            }
            ContentPanel.Children.Add(new ScrollViewer
            {
                Content = cards,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
            });

            Button save = Ui.Button("Speichern", 110);
            save.IsDefault = true;
            save.Classes.Add("accent");
            AddBottomActionButton(save);
            CloseButton.Content = "Abbrechen";
            CloseButton.IsCancel = true;
            save.Click += async (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(name.Text))
                {
                    await Dialogs.ShowAsync(this, "Bitte gib einen Namen für die Praxis ein.", "Praxis speichern", DialogIcon.Warning);
                    name.Focus();
                    return;
                }
                try
                {
                    if (saveExisting == null) ApplyChangesTo(practice);
                    else saveExisting(this);
                    Close(true);
                }
                catch (Exception error)
                {
                    await Dialogs.ShowAsync(this, error.Message, "Praxis konnte nicht gespeichert werden", DialogIcon.Warning);
                }
            };
        }

        private void FitPracticeWindowToWorkArea()
        {
            var screen = Screens.ScreenFromWindow(this) ?? Screens.Primary;
            if (screen == null) return;

            var frame = FrameSize ?? ClientSize;
            double availableWidth = screen.WorkingArea.Width / screen.Scaling - Math.Max(0, frame.Width - ClientSize.Width);
            double availableHeight = screen.WorkingArea.Height / screen.Scaling - Math.Max(0, frame.Height - ClientSize.Height);
            MinWidth = Math.Min(MinWidth, availableWidth);
            MinHeight = Math.Min(MinHeight, availableHeight);
            Width = Math.Min(Width, availableWidth);
            MaxHeight = availableHeight;
        }

        internal void ApplyChangesTo(PracticeEntry practice)
        {
            foreach (Action<PracticeEntry> edit in _edits) edit(practice);
        }

        private TextBox Field(string text, Action<PracticeEntry, string> save, bool multiline = false)
        {
            TextBox input = multiline ? Ui.MultiLineBox() : new TextBox();
            input.Text = text;
            TrackField(text, () => input.Text, save);
            return input;
        }

        private AutoCompleteBox Choice(string text, IEnumerable<string> values, Action<PracticeEntry, string> save)
        {
            AutoCompleteBox input = new()
            {
                ItemsSource = values, FilterMode = AutoCompleteFilterMode.None, Text = text
            };
            TrackField(text, () => input.Text, save);
            return input;
        }

        private void TrackField(string initial, Func<string?> read, Action<PracticeEntry, string> save)
        {
            string original = initial?.Trim() ?? "";
            _edits.Add(practice =>
            {
                string value = read()?.Trim() ?? "";
                if (!string.Equals(value, original, StringComparison.Ordinal)) save(practice, value);
            });
        }

        private static Grid Fields(params (string Label, Control Input)[] fields)
        {
            Grid grid = Ui.Grid(string.Join(",", Enumerable.Repeat("Auto", fields.Length)), "130,*");
            for (int index = 0; index < fields.Length; index++)
            {
                (string label, Control field) = fields[index];
                TextBlock caption = label == "Name" ? Ui.RequiredLabel(label) : Ui.Text(label, wrap: false);
                caption.VerticalAlignment = VerticalAlignment.Center;
                field.Margin = new Thickness(0, 1);
                AutomationProperties.SetName(field, label);
                grid.Add(caption, index);
                grid.Add(field, index, 1);
            }
            return grid;
        }

        private static Control DetailsCard(string title, Avalonia.Media.Color accent, Control content)
        {
            Control card = CreateTaskCard(title, accent, content);
            card.Margin = new Thickness(0, 0, TaskSectionGap, TaskSectionGap);
            return card;
        }

        private static Control OpenTasks(string practiceId)
        {
            PracticeTask[] tasks = new PracticeTaskStore().LoadOpenTasks()
                .Where(task => task.PracticeId.Equals(practiceId, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (tasks.Length == 0) return Ui.Text("Keine offenen Aufgaben.");

            DataGrid list = Ui.DataGrid();
            list.Columns.Add(Ui.FillColumn("Aufgabe", nameof(PracticeTask.Title), 50, 130));
            list.Columns.Add(Ui.FillColumn("Status", nameof(PracticeTask.Status), 25, 70));
            list.Columns.Add(Ui.FillColumn("Fällig", nameof(PracticeTask.DueDateText), 25, 92));
            list.ItemsSource = tasks;
            return list;
        }
    }
}
