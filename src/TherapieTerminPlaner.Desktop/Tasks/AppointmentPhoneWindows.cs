using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace TherapieTerminPlaner
{
    internal sealed record AppointmentPhoneQuestions(bool RequestCall, bool RequestMail, IReadOnlyList<string> Questions);

    internal sealed class PhoneGuideWindow : TaskWorkWindowBase
    {
        private readonly Button _done = new() { Content = "Erledigt", Width = 92 };
        private readonly PhoneConversationNoteView _note = new();
        private bool _busy;

        internal PhoneGuideWindow(string title, string practice, AppointmentPhoneContact contact,
            string guide, string savedNote, Action<string> saveNote, bool calendarAvailable, bool calendarSent,
            Func<bool, string, Task> complete)
            : this(title, practice, contact, guide, savedNote, saveNote, Ui.Rgb(83, 176, 112),
                CalendarOption(calendarAvailable, calendarSent), complete)
        {
        }

        private PhoneGuideWindow(string title, string practice, AppointmentPhoneContact contact,
            string guide, string savedNote, Action<string> saveNote, Color accent, ToggleButton calendar,
            Func<bool, string, Task> complete)
            : this(title, practice, contact, guide, savedNote, saveNote, accent, calendar,
                note => complete(calendar.IsChecked == true, note))
        {
        }

        internal PhoneGuideWindow(string title, string practice, AppointmentPhoneContact contact, string guide,
            string savedNote, Action<string> saveNote, Color accent, PhoneCallbackOutcomeView outcomes, Action<string> complete)
            : this(title, practice, contact, guide, savedNote, saveNote, accent, outcomes, note =>
            {
                complete(note);
                return Task.CompletedTask;
            })
        {
            Width = 720;
            Height = 868;
            MinWidth = 550;
            MinHeight = 660;
            _done.Content = "Ergebnis speichern";
            _done.Width = 155;
            Opened += (_, _) => FitTaskWindowToWorkArea();
        }

        private PhoneGuideWindow(string title, string practice, AppointmentPhoneContact contact, string guide,
            string savedNote, Action<string> saveNote, Color accent, Control outcome, Func<string, Task> complete) : base(title)
        {
            Width = 690;
            Height = 680;
            MinWidth = 420;
            MinHeight = 600;
            HeaderLabel.Text = practice;
            _note.LoadNote(savedNote, saveNote);

            int additionalLines = Math.Clamp(contact.Numbers.Count - 1, 0, 3);
            Grid layout = Ui.Grid($"{150 + (additionalLines == 0 ? 0 : 20 + additionalLines * 17)},58*,42*,Auto");
            Control contactCard = BuildContactCard(contact, accent);
            contactCard.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            layout.Add(contactCard);
            TextBox guideBox = Ui.MultiLineBox(readOnly: true);
            guideBox.Text = guide;
            Control guideCard = CreateTaskCard("Gesprächsleitfaden", accent, guideBox);
            guideCard.Margin = new Thickness(0, 0, 0, TaskSectionGap);
            layout.Add(guideCard, 1);
            layout.Add(CreateTaskCard("Gesprächsnotiz", accent, _note), 2);
            layout.Add(outcome, 3);
            ContentPanel.Children.Add(layout);
            AddBottomActionButton(_done);
            CloseButton.Width = 92;
            _done.Click += async (_, _) =>
            {
                if (_busy || !_note.Save()) return;
                _busy = true;
                ContentPanel.IsEnabled = false;
                BottomActionPanel.IsEnabled = false;
                try
                {
                    await complete(_note.SavedNote);
                }
                catch (Exception error)
                {
                    await Dialogs.ShowAsync(this, error.Message, "Telefonaufgabe", DialogIcon.Warning);
                    return;
                }
                finally
                {
                    _busy = false;
                    ContentPanel.IsEnabled = true;
                    BottomActionPanel.IsEnabled = true;
                }
                CloseWithResult(DialogResult.Ok);
            };
            Closing += (_, e) => { if (_busy || !_note.Save()) e.Cancel = true; };
            KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
            Opened += (_, _) => _note.FocusEditor();
        }

        private static Control BuildContactCard(AppointmentPhoneContact contact, Color accent)
        {
            Color surface = Color.FromRgb(248, 251, 255);
            AppointmentPhoneNumber? main = contact.Numbers.FirstOrDefault();
            string alternatives = string.Join("\n", contact.Numbers.Skip(1).Select(number => $"{number.Number}  ·  {number.Source}"));
            StackPanel details = new() { Spacing = 2 };
            details.Children.Add(Ui.Text(string.IsNullOrWhiteSpace(contact.Name) ? "Keine Kontaktperson gefunden" : contact.Name,
                bold: true, wrap: false, ellipsis: true));
            details.Children.Add(new SelectableTextBlock
            {
                Text = main?.Number ?? "Keine Telefonnummer gefunden", FontWeight = FontWeight.Bold,
                FontSize = main == null ? 15 : 25
            });
            details.Children.Add(Ui.Text(main?.Source ?? "", foreground: Ui.GrayText));
            if (alternatives.Length > 0)
            {
                details.Children.Add(Ui.Text("Alternative Nummern", bold: true));
                details.Children.Add(new SelectableTextBlock { Text = alternatives });
            }
            return CreateTaskCard("Ansprechpartner", accent, new ScrollViewer { Content = details }, surfaceColor: surface);
        }

        private static ToggleButton CalendarOption(bool available, bool sent) => new()
        {
            Content = sent ? "Kalendereintrag gesendet" : "Kalendereintrag senden",
            Height = 34, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0),
            IsEnabled = available && !sent, IsChecked = sent
        };
    }

    internal sealed class AppointmentPhoneQuestionsWindow : TaskWorkWindowBase
    {
        private readonly CheckBox _requestCall = new() { Content = "Rückrufbitte" };
        private readonly CheckBox _requestMail = new() { Content = "Antwort per Mail erbitten" };
        private readonly TextBox _question = new();
        private readonly ObservableCollection<string> _items = new();
        private readonly ListBox _questions = new();
        private readonly Button _next = new() { Content = "Zum Leitfaden", Width = 140, IsEnabled = false };
        private readonly Button _remove = new() { Content = "Entfernen", Width = 110, IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Right };

        internal AppointmentPhoneQuestionsWindow() : base("Rückfragen auswählen")
        {
            Width = 660;
            Height = 570;
            MinWidth = 500;
            MinHeight = 430;
            _questions.ItemsSource = _items;
            _requestCall.IsCheckedChanged += (_, _) => UpdateNext();
            _requestMail.IsCheckedChanged += (_, _) => UpdateNext();

            Grid layout = Ui.Grid("70,22,36,*,34");
            StackPanel presets = new() { Spacing = 4 };
            presets.Children.Add(_requestCall);
            presets.Children.Add(_requestMail);
            layout.Add(presets);
            layout.Add(Ui.Text("Meine Frage/n:"), 1);
            Grid input = Ui.Grid("Auto", "*,40");
            Button add = new() { Content = "+", HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(6, 0, 0, 0) };
            ToolTip.SetTip(add, "Frage hinzufügen");
            add.Click += (_, _) => AddQuestion();
            _question.KeyDown += (_, e) =>
            {
                if (e.Key != Key.Enter) return;
                e.Handled = true;
                AddQuestion();
            };
            input.Add(_question);
            input.Add(add, 0, 1);
            layout.Add(input, 2);
            layout.Add(_questions, 3);
            layout.Add(_remove, 4);
            _questions.SelectionChanged += (_, _) => _remove.IsEnabled = _questions.SelectedIndex >= 0;
            _remove.Click += (_, _) =>
            {
                if (_questions.SelectedIndex >= 0) _items.RemoveAt(_questions.SelectedIndex);
                _remove.IsEnabled = _questions.SelectedIndex >= 0;
                UpdateNext();
            };

            ContentPanel.Children.Add(CreateTaskCard("Fragen für das Telefonat", Color.FromRgb(83, 176, 112), layout, emphasized: true));
            AddBottomActionButton(_next);
            KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
            _next.Click += (_, _) => CloseWithResult(DialogResult.Ok);
        }

        internal AppointmentPhoneQuestions Selection =>
            new(_requestCall.IsChecked == true, _requestMail.IsChecked == true, _items.ToArray());

        private void AddQuestion()
        {
            string text = (_question.Text ?? "").Trim();
            if (text.Length == 0) return;
            if (!_items.Contains(text, StringComparer.CurrentCultureIgnoreCase)) _items.Add(text);
            _question.Text = "";
            _question.Focus();
            UpdateNext();
        }

        private void UpdateNext() =>
            _next.IsEnabled = _requestCall.IsChecked == true || _requestMail.IsChecked == true || _items.Count > 0;
    }
}
