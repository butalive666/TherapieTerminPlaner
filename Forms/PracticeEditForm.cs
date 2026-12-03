namespace TherapieTerminPlaner
{
    public class PracticeEditForm : Form
    {
        private readonly PracticeEntry _practice;
        private TextBox txtName = null!;
        private TextBox txtTyp = null!;
        private TextBox txtEmail = null!;
        private TextBox txtTelefon = null!;
        private TextBox txtWebsite = null!;
        private TextBox txtOpeningHours = null!;
        private TextBox txtStrasse = null!;
        private TextBox txtPLZ = null!;
        private TextBox txtOrt = null!;
        private TextBox txtQuelle = null!;
        private ComboBox cmbStatus = null!;
        private TextBox txtNotizen = null!;

        public PracticeEditForm(PracticeEntry practice)
        {
            _practice = practice;
            InitializeComponent();
            LoadPractice();
        }

        private void InitializeComponent()
        {
            Text = "Rohdatensatz bearbeiten";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(760, 560);
            Size = new Size(860, 640);

            TableLayoutPanel root = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(12)
            };

            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

            TableLayoutPanel fields = new()
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 7
            };

            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            for (int row = 0; row < 6; row++)
            {
                fields.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            }

            fields.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            txtName = CreateTextBox();
            txtTyp = CreateTextBox();
            txtEmail = CreateTextBox();
            txtTelefon = CreateTextBox();
            txtWebsite = CreateTextBox();
            txtOpeningHours = CreateTextBox();
            txtStrasse = CreateTextBox();
            txtPLZ = CreateTextBox();
            txtOrt = CreateTextBox();
            txtQuelle = CreateTextBox();
            cmbStatus = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
            cmbStatus.Items.AddRange(new object[] { "Neu", "Offen", "Kontaktiert", "Absage", "Warteliste", "Terminangebot", "Ungeeignet", "Archiv" });
            txtNotizen = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical
            };

            AddField(fields, "Name", txtName, 0, 0);
            AddField(fields, "Fachrichtung", txtTyp, 2, 0);
            AddField(fields, "E-Mail", txtEmail, 0, 1);
            AddField(fields, "Telefon", txtTelefon, 2, 1);
            AddField(fields, "Website", txtWebsite, 0, 2);
            AddField(fields, "Öffnungszeiten", txtOpeningHours, 2, 2);
            AddField(fields, "Straße", txtStrasse, 0, 3);
            AddField(fields, "PLZ", txtPLZ, 2, 3);
            AddField(fields, "Ort", txtOrt, 0, 4);
            AddField(fields, "Quelle", txtQuelle, 2, 4);
            AddField(fields, "Status", cmbStatus, 0, 5);

            Label notesLabel = CreateLabel("Notizen");
            fields.Controls.Add(notesLabel, 0, 6);
            fields.Controls.Add(txtNotizen, 1, 6);
            fields.SetColumnSpan(txtNotizen, 3);

            Panel buttons = new() { Dock = DockStyle.Fill };
            Button btnSave = new()
            {
                Text = "Speichern",
                Size = new Size(115, 31),
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };

            Button btnCancel = new()
            {
                Text = "Abbrechen",
                Size = new Size(115, 31),
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };

            btnSave.Click += btnSave_Click;
            btnCancel.Click += (_, _) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            buttons.Controls.Add(btnSave);
            buttons.Controls.Add(btnCancel);
            buttons.Resize += (_, _) =>
            {
                btnCancel.Location = new Point(buttons.Width - btnCancel.Width, 8);
                btnSave.Location = new Point(btnCancel.Left - btnSave.Width - 8, 8);
            };

            root.Controls.Add(fields, 0, 0);
            root.Controls.Add(buttons, 0, 1);
            Controls.Add(root);

            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private static TextBox CreateTextBox()
        {
            return new TextBox { Dock = DockStyle.Fill };
        }

        private static Label CreateLabel(string text)
        {
            return new Label
            {
                Text = text,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        private static void AddField(TableLayoutPanel fields, string labelText, Control editor, int column, int row)
        {
            fields.Controls.Add(CreateLabel(labelText), column, row);
            fields.Controls.Add(editor, column + 1, row);
        }

        private void LoadPractice()
        {
            txtName.Text = _practice.Name;
            txtTyp.Text = _practice.Typ;
            txtEmail.Text = _practice.Email;
            txtTelefon.Text = _practice.Telefon;
            txtWebsite.Text = _practice.Website;
            txtOpeningHours.Text = _practice.OpeningHours;
            txtStrasse.Text = _practice.Strasse;
            txtPLZ.Text = _practice.PLZ;
            txtOrt.Text = _practice.Ort;
            txtQuelle.Text = _practice.Quelle;
            cmbStatus.Text = string.IsNullOrWhiteSpace(_practice.Status) ? "Neu" : _practice.Status;
            txtNotizen.Text = _practice.Notizen;
        }

        private void btnSave_Click(object? sender, EventArgs e)
        {
            _practice.Name = txtName.Text.Trim();
            _practice.Typ = txtTyp.Text.Trim();
            _practice.Email = txtEmail.Text.Trim();
            _practice.Telefon = txtTelefon.Text.Trim();
            _practice.Website = txtWebsite.Text.Trim();
            _practice.OpeningHours = txtOpeningHours.Text.Trim();
            _practice.Strasse = txtStrasse.Text.Trim();
            _practice.PLZ = txtPLZ.Text.Trim();
            _practice.Ort = txtOrt.Text.Trim();
            _practice.Quelle = txtQuelle.Text.Trim();
            _practice.Status = string.IsNullOrWhiteSpace(cmbStatus.Text) ? "Neu" : cmbStatus.Text.Trim();
            _practice.Notizen = txtNotizen.Text.Trim();
            _practice.HatAntwort = string.IsNullOrWhiteSpace(_practice.HatAntwort) ? "Nein" : _practice.HatAntwort;

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
