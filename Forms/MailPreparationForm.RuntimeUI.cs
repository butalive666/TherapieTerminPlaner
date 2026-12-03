namespace TherapieTerminPlaner
{
    public partial class MailPreparationForm
    {
        private GroupBox grpMailType = null!;
        private RadioButton rdoFollowUp = null!;
        private RadioButton rdoFirstContact = null!;
        private RadioButton rdoNoResponseFollowUp = null!;
        private Label label1 = null!;
        private TextBox txtFileName = null!;
        private Label label2 = null!;
        private TextBox txtMailSubject = null!;
        private Label label3 = null!;
        private TextBox txtMailTemplate = null!;
        private GroupBox grpPlaceholders = null!;
        private FlowLayoutPanel flpPlaceholders = null!;
        private Button btnSaveTemplate = null!;
        private Button btnCancel = null!;
        private Button btnOpenTemplate = null!;

        private void InitializeComponent()
        {
            SuspendLayout();

            Text = "Mailvorlagen";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(780, 650);
            Size = new Size(900, 720);

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 6,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            grpMailType = new GroupBox
            {
                Text = "Mailart",
                Dock = DockStyle.Fill
            };

            FlowLayoutPanel mailTypePanel = new()
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(8, 8, 8, 0)
            };

            rdoFirstContact = new RadioButton { Text = "Erstkontaktmail", AutoSize = true, Margin = new Padding(0, 7, 18, 0) };
            rdoFollowUp = new RadioButton { Text = "Nachfrage wegen Warteliste", AutoSize = true, Margin = new Padding(0, 7, 18, 0) };
            rdoNoResponseFollowUp = new RadioButton { Text = "Nachfrage bei keiner Antwort", AutoSize = true, Margin = new Padding(0, 7, 18, 0) };

            mailTypePanel.Controls.AddRange(new Control[] { rdoFirstContact, rdoFollowUp, rdoNoResponseFollowUp });
            grpMailType.Controls.Add(mailTypePanel);

            label1 = CreateLabel("Dateiname");
            txtFileName = new TextBox { Dock = DockStyle.Fill };
            Panel fileRow = CreateLabeledRow(label1, txtFileName);

            label2 = CreateLabel("Betreff");
            txtMailSubject = new TextBox { Dock = DockStyle.Fill };
            Panel subjectRow = CreateLabeledRow(label2, txtMailSubject);

            label3 = CreateLabel("Mailtext");
            txtMailTemplate = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                AcceptsReturn = true,
                AcceptsTab = true
            };

            grpPlaceholders = new GroupBox
            {
                Text = "Platzhalter",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };

            flpPlaceholders = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true
            };

            grpPlaceholders.Controls.Add(flpPlaceholders);

            Panel buttonPanel = new()
            {
                Dock = DockStyle.Fill
            };

            btnOpenTemplate = new Button
            {
                Text = "Vorlage öffnen",
                Location = new Point(0, 8),
                Size = new Size(125, 30)
            };

            btnSaveTemplate = new Button
            {
                Text = "Vorlagen speichern",
                Location = new Point(135, 8),
                Size = new Size(145, 30)
            };

            btnCancel = new Button
            {
                Text = "Schließen",
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(720, 8),
                Size = new Size(120, 30)
            };

            buttonPanel.Controls.AddRange(new Control[] { btnOpenTemplate, btnSaveTemplate, btnCancel });
            buttonPanel.Resize += (_, _) => btnCancel.Left = buttonPanel.Width - btnCancel.Width;

            root.Controls.Add(grpMailType, 0, 0);
            root.Controls.Add(fileRow, 0, 1);
            root.Controls.Add(subjectRow, 0, 2);
            root.Controls.Add(txtMailTemplate, 0, 3);
            root.Controls.Add(grpPlaceholders, 0, 4);
            root.Controls.Add(buttonPanel, 0, 5);

            Controls.Add(root);

            ResumeLayout(false);
        }

        private Label CreateLabel(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Left,
                TextAlign = ContentAlignment.MiddleLeft,
                Width = 90
            };
        }

        private Panel CreateLabeledRow(Label label, Control editor)
        {
            Panel panel = new()
            {
                Dock = DockStyle.Fill
            };

            panel.Controls.Add(editor);
            panel.Controls.Add(label);

            return panel;
        }
    }
}
