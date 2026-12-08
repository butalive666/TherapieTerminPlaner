using Avalonia.Controls;

namespace TherapieTerminPlaner
{
    public sealed class ContactRow
    {
        internal ContactRow(PracticeContact contact) => Contact = contact;
        internal PracticeContact Contact { get; }
        public string DateText => Contact.DateText;
        public string Channel => Contact.Channel;
        public string Title => Contact.Title;
    }

    /// <summary>Kontaktverlauf einer Praxis aus Mails und Telefonnotizen (PracticeContactHistoryControl).</summary>
    internal sealed class PracticeContactHistoryView : UserControl
    {
        private readonly MailHistoryStore _mailHistory = new();
        private readonly DataGrid _contacts = Ui.DataGrid();
        private readonly TextBlock _heading = Ui.Text(bold: true, wrap: false, ellipsis: true);
        private readonly TextBox _details = Ui.MultiLineBox(readOnly: true);
        private bool _loading;

        public PracticeContactHistoryView()
        {
            _contacts.CanUserSortColumns = false;
            _contacts.Columns.Add(Ui.FillColumn("Datum", nameof(ContactRow.DateText), 28, 75));
            _contacts.Columns.Add(Ui.FillColumn("Kontakt", nameof(ContactRow.Channel), 28, 80));
            _contacts.Columns.Add(Ui.FillColumn("Betreff / Notiz", nameof(ContactRow.Title), 44, 95));
            _contacts.SelectionChanged += (_, _) =>
            {
                if (!_loading) ShowSelection();
            };

            Grid layout = Ui.Grid("38*,34,62*");
            layout.Add(_contacts);
            layout.Add(_heading, 1);
            layout.Add(_details, 2);
            Content = layout;
        }

        public void SetPractice(PracticeEntry? practice)
        {
            List<ContactRow> rows = practice == null
                ? new()
                : PracticeContactHistory.Build(_mailHistory.LoadForPractice(practice, includeLegacy: true), practice.Notizen)
                    .Select(contact => new ContactRow(contact)).ToList();
            _loading = true;
            try
            {
                _contacts.ItemsSource = rows;
                if (rows.Count > 0)
                {
                    _contacts.SelectedItem = rows[^1];
                    _contacts.ScrollIntoView(rows[^1], null);
                }
            }
            finally
            {
                _loading = false;
            }

            ShowSelection();
        }

        public void FocusLatest()
        {
            if (_contacts.SelectedItem != null) _contacts.Focus();
        }

        private void ShowSelection()
        {
            PracticeContact? contact = (_contacts.SelectedItem as ContactRow)?.Contact;
            _heading.Text = contact?.Channel ?? "Keine Kontakte im Verlauf";
            _details.Text = contact?.Details.ReplaceLineEndings(Environment.NewLine) ?? "";
            _details.CaretIndex = 0;
        }
    }
}
