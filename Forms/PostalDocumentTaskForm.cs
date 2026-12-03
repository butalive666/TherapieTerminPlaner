namespace TherapieTerminPlaner
{
    internal sealed class PostalDocumentTaskForm : GuidedTaskFormBase
    {
        private readonly PracticeTaskStore _tasks = new();

        internal PostalDocumentTaskForm(string? initialTaskId = null)
            : base(PostalDocumentReminder.Title, DocumentRequestTaskForm.DocumentsColor,
                [PracticeTaskTypes.ReviewPostalDocuments], ["Erledigt"],
                showContactHistory: true, initialTaskId: initialTaskId, taskCardHeightPercent: 33f)
        {
            ActionEditor.AccessibleName = "Checkliste und Empfängeradresse";
            ActionEditor.ReadOnly = true;
            CurrentTaskChanged += (_, _) => ActionEditor.ReadOnly = true;
            ActionButtons[0].Click += (_, _) => CompleteReminder();
        }

        private void CompleteReminder()
        {
            if (CurrentTask is not { } task || !CanWorkOnTask(task)) return;
            try
            {
                task.Status = PracticeTaskStatus.Done;
                task.CompletedAt = DateTime.Now;
                _tasks.Save(task);
                LoadData();
            }
            catch (Exception error)
            {
                SelectAction("");
                MessageBox.Show(this, error.Message, "Postversand prüfen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
