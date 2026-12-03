namespace TherapieTerminPlaner
{
    public class OnlineSearchProgressForm : Form
    {
        private readonly ListView lvSteps;
        private readonly ProgressBar progressBar;
        private readonly Label lblPercent;

        public OnlineSearchProgressForm()
        {
            Text = "Online-Suche läuft";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(560, 310);
            Padding = new Padding(12);

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };

            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

            lvSteps = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                MultiSelect = false
            };

            lvSteps.Columns.Add("Schritt", 250);
            lvSteps.Columns.Add("Status", 120);
            lvSteps.Columns.Add("Treffer", 80);
            lvSteps.Columns.Add("Hinweis", 90);

            TableLayoutPanel progressLayout = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0, 10, 0, 0)
            };

            progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            progressLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));

            progressBar = new ProgressBar
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 100
            };

            lblPercent = new Label
            {
                Dock = DockStyle.Fill,
                Text = "0 %",
                TextAlign = ContentAlignment.MiddleRight
            };

            progressLayout.Controls.Add(progressBar, 0, 0);
            progressLayout.Controls.Add(lblPercent, 1, 0);

            root.Controls.Add(lvSteps, 0, 0);
            root.Controls.Add(progressLayout, 0, 1);
            Controls.Add(root);
        }

        public void SetSteps(IEnumerable<string> stepNames)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => SetSteps(stepNames)));
                return;
            }

            lvSteps.Items.Clear();

            foreach (string stepName in stepNames)
            {
                ListViewItem item = new(stepName);
                item.SubItems.Add("Wartet");
                item.SubItems.Add("");
                item.SubItems.Add("");
                lvSteps.Items.Add(item);
            }

            SetProgress(0);
        }

        public void UpdateStep(string stepName, string status, int? count = null, string note = "")
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => UpdateStep(stepName, status, count, note)));
                return;
            }

            ListViewItem? item = lvSteps.Items
                .Cast<ListViewItem>()
                .FirstOrDefault(existing => string.Equals(existing.Text, stepName, StringComparison.OrdinalIgnoreCase));

            if (item == null)
            {
                item = new ListViewItem(stepName);
                item.SubItems.Add("");
                item.SubItems.Add("");
                item.SubItems.Add("");
                lvSteps.Items.Add(item);
            }

            item.SubItems[1].Text = status;
            item.SubItems[2].Text = count.HasValue ? count.Value.ToString() : "";
            item.SubItems[3].Text = note;
            item.EnsureVisible();
        }

        public void SetProgress(int percent)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => SetProgress(percent)));
                return;
            }

            int clamped = Math.Max(progressBar.Minimum, Math.Min(progressBar.Maximum, percent));
            progressBar.Value = clamped;
            lblPercent.Text = clamped + " %";
        }
    }
}
