namespace TherapieTerminPlaner
{
    internal sealed record AppointmentPhoneQuestions(bool RequestCall, bool RequestMail, IReadOnlyList<string> Questions);

    internal sealed class AppointmentPhoneQuestionsForm : TaskWorkFormBase
    {
        private readonly CheckedListBox _presets = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, CheckOnClick = true
        };
        private readonly TextBox _question = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Padding.Empty };
        private readonly ListBox _questions = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        private readonly Button _next = new() { Text = "Zum Leitfaden", Width = 140, Enabled = false };
        private readonly Button _remove = new() { Text = "Entfernen", Width = 110, Enabled = false };

        internal AppointmentPhoneQuestionsForm() : base("Rückfragen auswählen")
        {
            Size = new Size(660, 570);
            MinimumSize = new Size(500, 430);
            _presets.Items.AddRange(["Rückrufbitte", "Antwort per Mail erbitten"]);
            _presets.ItemCheck += (_, e) => UpdateNext(e.NewValue == CheckState.Checked ||
                _presets.CheckedIndices.Cast<int>().Any(index => index != e.Index));

            TableLayoutPanel layout = new() { ColumnCount = 1, RowCount = 5 };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.Controls.Add(_presets, 0, 0);
            layout.Controls.Add(new Label
            {
                Text = "Meine Frage/n:", Dock = DockStyle.Fill, Margin = Padding.Empty, TextAlign = ContentAlignment.BottomLeft
            }, 0, 1);

            TableLayoutPanel input = new() { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = 2 };
            input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            input.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40));
            Button add = new() { Text = "+", AccessibleName = "Frage hinzufügen", Dock = DockStyle.Fill, Margin = new Padding(6, 3, 0, 3) };
            add.Click += (_, _) => AddQuestion();
            _question.KeyDown += (_, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                AddQuestion();
            };
            input.Controls.Add(_question, 0, 0);
            input.Controls.Add(add, 1, 0);
            layout.Controls.Add(input, 0, 2);
            layout.Controls.Add(_questions, 0, 3);
            _remove.Anchor = AnchorStyles.Right;
            _remove.Margin = Padding.Empty;
            layout.Controls.Add(_remove, 0, 4);
            _questions.SelectedIndexChanged += (_, _) => _remove.Enabled = _questions.SelectedIndex >= 0;
            _remove.Click += (_, _) =>
            {
                if (_questions.SelectedIndex >= 0) _questions.Items.RemoveAt(_questions.SelectedIndex);
                _remove.Enabled = _questions.SelectedIndex >= 0;
                UpdateNext(_presets.CheckedItems.Count > 0);
            };

            ContentPanel.Controls.Add(CreateTaskCard("Fragen für das Telefonat", Color.FromArgb(83, 176, 112), layout, emphasized: true));
            AddBottomActionButton(_next);
            CancelButton = BottomActionPanel.Controls.OfType<Button>().Single(button => button.Text == "Schließen");
            _next.Click += (_, _) => DialogResult = DialogResult.OK;
        }

        internal AppointmentPhoneQuestions Selection => new(_presets.GetItemChecked(0), _presets.GetItemChecked(1),
            _questions.Items.Cast<string>().ToArray());

        private void AddQuestion()
        {
            string text = _question.Text.Trim();
            if (text.Length == 0) return;
            if (!_questions.Items.Cast<string>().Contains(text, StringComparer.CurrentCultureIgnoreCase))
                _questions.Items.Add(text);
            _question.Clear();
            _question.Focus();
            UpdateNext(_presets.CheckedItems.Count > 0);
        }

        private void UpdateNext(bool hasPreset) => _next.Enabled = hasPreset || _questions.Items.Count > 0;
    }
}
