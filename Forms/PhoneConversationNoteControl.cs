namespace TherapieTerminPlaner
{
    internal sealed class PhoneConversationNoteControl : UserControl
    {
        private readonly TextBox _editor = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, Multiline = true, AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical, AccessibleName = "Gesprächsnotiz", ReadOnly = true
        };
        private readonly Label _status = new()
        {
            Dock = DockStyle.Fill, Margin = Padding.Empty, TextAlign = ContentAlignment.MiddleLeft
        };
        private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 350 };
        private Action<string>? _save;

        internal PhoneConversationNoteControl()
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            layout.Controls.Add(_editor, 0, 0);
            layout.Controls.Add(_status, 0, 1);
            Controls.Add(layout);

            _editor.TextChanged += (_, _) =>
            {
                if (_save == null) return;
                _status.Text = "Wird gespeichert …";
                _status.ForeColor = SystemColors.ControlText;
                _saveTimer.Stop();
                _saveTimer.Start();
            };
            _saveTimer.Tick += (_, _) => Save();
            Disposed += (_, _) => _saveTimer.Dispose();
        }

        internal string SavedNote { get; private set; } = "";

        internal void LoadNote(string note, Action<string>? save)
        {
            _saveTimer.Stop();
            _save = null;
            _editor.Text = note;
            SavedNote = _editor.Text;
            _save = save;
            _editor.ReadOnly = save == null;
            _status.Text = save == null ? "" : note.Length == 0 ? "Wird automatisch gespeichert" : "Gespeichert";
            _status.ForeColor = SystemColors.ControlText;
        }

        internal bool Save()
        {
            _saveTimer.Stop();
            if (_save == null || _editor.Text == SavedNote) return true;
            try
            {
                _save(_editor.Text);
                SavedNote = _editor.Text;
                _status.Text = "Gespeichert";
                _status.ForeColor = SystemColors.ControlText;
                return true;
            }
            catch (Exception)
            {
                _status.Text = "Speichern fehlgeschlagen. Bitte erneut versuchen.";
                _status.ForeColor = Color.Firebrick;
                _editor.Focus();
                return false;
            }
        }

        internal void FocusEditor()
        {
            _editor.Focus();
            _editor.Select(_editor.TextLength, 0);
        }
    }
}
