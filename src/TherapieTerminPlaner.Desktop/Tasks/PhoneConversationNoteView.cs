using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace TherapieTerminPlaner
{
    internal sealed class PhoneConversationNoteView : UserControl
    {
        private readonly TextBox _editor = Ui.MultiLineBox();
        private readonly TextBlock _status = Ui.Text(wrap: false);
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(350) };
        private Action<string>? _save;

        internal PhoneConversationNoteView()
        {
            Grid layout = Ui.Grid("*,22");
            AutomationProperties.SetName(_editor, "Gesprächsnotiz");
            layout.Add(_editor);
            layout.Add(_status, 1);
            Content = layout;

            _editor.TextChanged += (_, _) =>
            {
                if (_save == null || _editor.Text == SavedNote) return;
                _status.Text = "Wird gespeichert …";
                _status.Foreground = Ui.TextBrush;
                _timer.Stop();
                _timer.Start();
            };
            _timer.Tick += (_, _) => Save();
            DetachedFromVisualTree += (_, _) => _timer.Stop();
        }

        internal string SavedNote { get; private set; } = "";

        internal void LoadNote(string note, Action<string>? save)
        {
            _timer.Stop();
            _save = null;
            SavedNote = note;
            _editor.Text = note;
            _save = save;
            _editor.IsReadOnly = save == null;
            _status.Text = save == null ? "" : note.Length == 0 ? "Wird automatisch gespeichert" : "Gespeichert";
            _status.Foreground = Ui.TextBrush;
        }

        internal bool Save()
        {
            _timer.Stop();
            string text = _editor.Text ?? "";
            if (_save == null) return true;
            try
            {
                if (text != SavedNote)
                {
                    _save(text);
                    SavedNote = text;
                }
                _status.Text = "Gespeichert";
                _status.Foreground = Ui.TextBrush;
                return true;
            }
            catch (Exception)
            {
                _status.Text = "Speichern fehlgeschlagen. Bitte erneut versuchen.";
                _status.Foreground = Brushes.Firebrick;
                _editor.Focus();
                return false;
            }
        }

        internal void FocusEditor()
        {
            _editor.Focus();
            _editor.CaretIndex = _editor.Text?.Length ?? 0;
        }
    }
}
