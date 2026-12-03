using System.Text;

namespace TherapieTerminPlaner
{
    public partial class MailPreparationForm : Form
    {
        private const string FirstContactKey = "FirstContact";
        private const string FollowUpKey = "FollowUp";
        private const string NoResponseFollowUpKey = "NoResponseFollowUp";

        private readonly Dictionary<string, MailTemplateState> _templates = new();
        private readonly string _ownName = new AppSettingsStore().Load().Mail.DisplayName;

        private string _currentTemplateKey = FirstContactKey;
        private bool _isLoadingTemplate;
        private bool _wasSaved;

        public string FirstContactSubject => _templates[FirstContactKey].Subject;
        public string FirstContactBody => _templates[FirstContactKey].Body;

        public string FollowUpSubject => _templates[FollowUpKey].Subject;
        public string FollowUpBody => _templates[FollowUpKey].Body;

        public string NoResponseFollowUpSubject => _templates[NoResponseFollowUpKey].Subject;
        public string NoResponseFollowUpBody => _templates[NoResponseFollowUpKey].Body;

        public MailPreparationForm()
        {
            InitializeComponent();

            InitializeDefaultTemplates(
                firstContactSubject: "Anfrage ADHS-Diagnostik und Behandlung",
                firstContactBody:
                    "Sehr geehrte Damen und Herren,\r\n\r\n" +
                    "ich suche eine Möglichkeit zur ADHS-Diagnostik im Erwachsenenalter sowie gegebenenfalls eine anschließende ärztliche Behandlung.\r\n\r\n" +
                    "Können Sie mir mitteilen, ob Ihre Praxis aktuell entsprechende Diagnostik anbietet und ob eine Aufnahme neuer Patientinnen und Patienten möglich ist?\r\n\r\n" +
                    "Falls ja, würde mich interessieren:\r\n" +
                    "- mit welcher Wartezeit ungefähr zu rechnen ist\r\n" +
                    "- ob gesetzlich Versicherte, privat Versicherte oder Selbstzahler aufgenommen werden\r\n" +
                    "- ob vorab Unterlagen benötigt werden\r\n\r\n" +
                    "Mit freundlichen Grüßen\r\n",

                followUpSubject: "Nachfrage zur Warteliste ADHS-Diagnostik",
                followUpBody:
                    "Sehr geehrte Damen und Herren,\r\n\r\n" +
                    "ich hatte Sie zuletzt am {LetzteAnfrageAm} bezüglich einer ADHS-Diagnostik im Erwachsenenalter kontaktiert.\r\n\r\n" +
                    "Da mir mitgeteilt wurde, dass es eine Warteliste bzw. längere Wartezeit gibt, wollte ich freundlich nachfragen, ob sich inzwischen eine Möglichkeit für einen Termin oder eine Aufnahme ergeben hat.\r\n\r\n" +
                    "Der bisherige Stand war:\r\n" +
                    "{WartezeitOderTermin}\r\n\r\n" +
                    "Ich würde mich über eine kurze Rückmeldung freuen.\r\n\r\n" +
                    "Mit freundlichen Grüßen\r\n",

                noResponseSubject: "Nachfrage zu meiner Anfrage zur ADHS-Diagnostik",
                noResponseBody:
                    "Sehr geehrte Damen und Herren,\r\n\r\n" +
                    "ich hatte Sie am {LetzteAnfrageAm} bezüglich einer ADHS-Diagnostik im Erwachsenenalter kontaktiert.\r\n\r\n" +
                    "Da ich bisher keine Rückmeldung erhalten habe, wollte ich freundlich nachfragen, ob meine Anfrage bei Ihnen eingegangen ist und ob grundsätzlich eine Diagnostik bzw. Aufnahme möglich wäre.\r\n\r\n" +
                    "Ich würde mich über eine kurze Rückmeldung freuen.\r\n\r\n" +
                    "Mit freundlichen Grüßen\r\n"
            );

            InitializeFormLogic();
        }

        public MailPreparationForm(
            string firstContactSubject,
            string firstContactBody,
            string followUpSubject,
            string followUpBody)
        {
            InitializeComponent();

            InitializeDefaultTemplates(
                firstContactSubject,
                firstContactBody,
                followUpSubject,
                followUpBody,
                noResponseSubject: "Nachfrage zu meiner Anfrage zur ADHS-Diagnostik",
                noResponseBody:
                    "Sehr geehrte Damen und Herren,\r\n\r\n" +
                    "ich hatte Sie am {LetzteAnfrageAm} bezüglich einer ADHS-Diagnostik im Erwachsenenalter kontaktiert.\r\n\r\n" +
                    "Da ich bisher keine Rückmeldung erhalten habe, wollte ich freundlich nachfragen, ob meine Anfrage bei Ihnen eingegangen ist und ob grundsätzlich eine Diagnostik bzw. Aufnahme möglich wäre.\r\n\r\n" +
                    "Ich würde mich über eine kurze Rückmeldung freuen.\r\n\r\n" +
                    "Mit freundlichen Grüßen\r\n"
            );

            InitializeFormLogic();
        }

        public MailPreparationForm(
            string firstContactSubject,
            string firstContactBody,
            string followUpSubject,
            string followUpBody,
            string noResponseSubject,
            string noResponseBody)
        {
            InitializeComponent();

            InitializeDefaultTemplates(
                firstContactSubject,
                firstContactBody,
                followUpSubject,
                followUpBody,
                noResponseSubject,
                noResponseBody
            );

            InitializeFormLogic();
        }

        private void InitializeDefaultTemplates(
            string firstContactSubject,
            string firstContactBody,
            string followUpSubject,
            string followUpBody,
            string noResponseSubject,
            string noResponseBody)
        {
            _templates.Clear();

            _templates[FirstContactKey] = new MailTemplateState
            {
                DisplayName = "Erstkontaktmail",
                FileSuffix = "erstkontakt",
                Subject = firstContactSubject,
                Body = MailTemplateService.EnsureOwnNameSignature(firstContactBody, _ownName)
            };

            _templates[FollowUpKey] = new MailTemplateState
            {
                DisplayName = "Nachfrage wegen Warteliste",
                FileSuffix = "warteliste",
                Subject = followUpSubject,
                Body = MailTemplateService.EnsureOwnNameSignature(followUpBody, _ownName)
            };

            _templates[NoResponseFollowUpKey] = new MailTemplateState
            {
                DisplayName = "Nachfrage bei keiner Antwort",
                FileSuffix = "keine_antwort",
                Subject = noResponseSubject,
                Body = MailTemplateService.EnsureOwnNameSignature(noResponseBody, _ownName)
            };
        }

        private void InitializeFormLogic()
        {
            InitializeEvents();
            InitializePlaceholderLinks();

            txtFileName.Text = "adhs_mailvorlage";

            _currentTemplateKey = FirstContactKey;

            _isLoadingTemplate = true;
            rdoFirstContact.Checked = true;
            rdoFollowUp.Checked = false;
            rdoNoResponseFollowUp.Checked = false;
            _isLoadingTemplate = false;

            LoadTemplate(FirstContactKey);
        }

        private void InitializeEvents()
        {
            rdoFirstContact.CheckedChanged -= rdoMailType_CheckedChanged;
            rdoFirstContact.CheckedChanged += rdoMailType_CheckedChanged;

            rdoFollowUp.CheckedChanged -= rdoMailType_CheckedChanged;
            rdoFollowUp.CheckedChanged += rdoMailType_CheckedChanged;

            rdoNoResponseFollowUp.CheckedChanged -= rdoMailType_CheckedChanged;
            rdoNoResponseFollowUp.CheckedChanged += rdoMailType_CheckedChanged;

            btnSaveTemplate.Click -= btnSaveTemplate_Click;
            btnSaveTemplate.Click += btnSaveTemplate_Click;

            btnOpenTemplate.Click -= btnOpenTemplate_Click;
            btnOpenTemplate.Click += btnOpenTemplate_Click;

            btnCancel.Click -= btnCancel_Click;
            btnCancel.Click += btnCancel_Click;
        }

        private void InitializePlaceholderLinks()
        {
            flpPlaceholders.Controls.Clear();

            string[] placeholders =
            {
                MailTemplateService.OwnNamePlaceholder,
                "{PraxisName}",
                "{Typ}",
                "{Ort}",
                "{PLZ}",
                "{Email}",
                "{ErsteAnfrageAm}",
                "{LetzteAnfrageAm}",
                "{LetzteAntwortAm}",
                "{WartezeitOderTermin}",
                "{NaechsteAktion}",
                "{WiedervorlageAm}"
            };

            foreach (string placeholder in placeholders)
            {
                LinkLabel link = new()
                {
                    Text = placeholder,
                    AutoSize = true,
                    Margin = new Padding(5),
                    LinkBehavior = LinkBehavior.HoverUnderline
                };

                link.Click += (_, _) => InsertPlaceholderAtCursor(placeholder);

                flpPlaceholders.Controls.Add(link);
            }
        }

        private void rdoMailType_CheckedChanged(object? sender, EventArgs e)
        {
            if (_isLoadingTemplate)
            {
                return;
            }

            if (rdoFirstContact.Checked)
            {
                SwitchTemplate(FirstContactKey);
            }
            else if (rdoFollowUp.Checked)
            {
                SwitchTemplate(FollowUpKey);
            }
            else if (rdoNoResponseFollowUp.Checked)
            {
                SwitchTemplate(NoResponseFollowUpKey);
            }
        }

        private void SwitchTemplate(string newTemplateKey)
        {
            if (_currentTemplateKey == newTemplateKey)
            {
                return;
            }

            SaveCurrentEditorToMemory();

            _currentTemplateKey = newTemplateKey;

            LoadTemplate(newTemplateKey);
        }

        private void LoadTemplate(string templateKey)
        {
            if (!_templates.TryGetValue(templateKey, out MailTemplateState? template))
            {
                return;
            }

            _isLoadingTemplate = true;

            txtMailSubject.Text = template.Subject;
            txtMailTemplate.Text = template.Body;

            _isLoadingTemplate = false;
        }

        private void SaveCurrentEditorToMemory()
        {
            if (!_templates.TryGetValue(_currentTemplateKey, out MailTemplateState? template))
            {
                return;
            }

            template.Subject = txtMailSubject.Text;
            template.Body = txtMailTemplate.Text;
        }

        private void InsertPlaceholderAtCursor(string placeholder)
        {
            int selectionStart = txtMailTemplate.SelectionStart;

            txtMailTemplate.Text = txtMailTemplate.Text.Insert(selectionStart, placeholder);
            txtMailTemplate.SelectionStart = selectionStart + placeholder.Length;
            txtMailTemplate.Focus();
        }

        private void btnSaveTemplate_Click(object? sender, EventArgs e)
        {
            SaveCurrentEditorToMemory();

            string baseFileName = SanitizeFileName(txtFileName.Text.Trim());

            if (string.IsNullOrWhiteSpace(baseFileName))
            {
                MessageBox.Show(
                    "Bitte gib einen Dateinamen ein.",
                    "Dateiname fehlt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                return;
            }

            string folderPath = GetTemplateFolderPath();
            Directory.CreateDirectory(folderPath);

            List<string> savedFiles = new();

            SaveTemplateToFile(folderPath, baseFileName, FirstContactKey, savedFiles);
            SaveTemplateToFile(folderPath, baseFileName, FollowUpKey, savedFiles);
            SaveTemplateToFile(folderPath, baseFileName, NoResponseFollowUpKey, savedFiles);

            _wasSaved = true;

            MessageBox.Show(
                "Die Vorlagen wurden gespeichert:\n\n" + string.Join("\n", savedFiles),
                "Vorlagen gespeichert",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }

        private void SaveTemplateToFile(
            string folderPath,
            string baseFileName,
            string templateKey,
            List<string> savedFiles)
        {
            if (!_templates.TryGetValue(templateKey, out MailTemplateState? template))
            {
                return;
            }

            string fileName = $"{baseFileName}_{template.FileSuffix}.txt";
            string filePath = Path.Combine(folderPath, fileName);

            string fileContent =
                $"Mailart: {template.DisplayName}\r\n" +
                $"Betreff:\r\n{template.Subject}\r\n\r\n" +
                $"Mailtext:\r\n{template.Body}\r\n";

            File.WriteAllText(
                filePath,
                fileContent,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)
            );

            savedFiles.Add(filePath);
        }

        private void btnOpenTemplate_Click(object? sender, EventArgs e)
        {
            using OpenFileDialog dialog = new()
            {
                Filter = "Textdateien (*.txt)|*.txt|Alle Dateien (*.*)|*.*",
                Title = "Mailvorlage öffnen",
                InitialDirectory = Directory.Exists(GetTemplateFolderPath())
                    ? GetTemplateFolderPath()
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                string fileContent = File.ReadAllText(dialog.FileName, Encoding.UTF8);

                string templateKey = DetectTemplateKeyFromFileName(dialog.FileName);

                if (templateKey == "")
                {
                    templateKey = _currentTemplateKey;
                }

                MailTemplateFile parsedTemplate = ParseTemplateFile(fileContent);

                if (_templates.TryGetValue(templateKey, out MailTemplateState? template))
                {
                    template.Subject = parsedTemplate.Subject;
                    template.Body = MailTemplateService.EnsureOwnNameSignature(parsedTemplate.Body, _ownName);
                }

                txtFileName.Text = GetBaseFileNameWithoutTemplateSuffix(dialog.FileName);

                SelectTemplateRadioButton(templateKey);
                _currentTemplateKey = templateKey;
                LoadTemplate(templateKey);

                MessageBox.Show(
                    "Die Vorlage wurde geladen.",
                    "Vorlage geöffnet",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Die Vorlage konnte nicht geöffnet werden.\n\n" + ex.Message,
                    "Fehler beim Öffnen",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private string DetectTemplateKeyFromFileName(string filePath)
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath).ToLowerInvariant();

            if (fileName.EndsWith("_erstkontakt"))
            {
                return FirstContactKey;
            }

            if (fileName.EndsWith("_warteliste"))
            {
                return FollowUpKey;
            }

            if (fileName.EndsWith("_keine_antwort"))
            {
                return NoResponseFollowUpKey;
            }

            return "";
        }

        private string GetBaseFileNameWithoutTemplateSuffix(string filePath)
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);

            if (fileName.EndsWith("_erstkontakt", StringComparison.OrdinalIgnoreCase))
            {
                return fileName[..^"_erstkontakt".Length];
            }

            if (fileName.EndsWith("_warteliste", StringComparison.OrdinalIgnoreCase))
            {
                return fileName[..^"_warteliste".Length];
            }

            if (fileName.EndsWith("_keine_antwort", StringComparison.OrdinalIgnoreCase))
            {
                return fileName[..^"_keine_antwort".Length];
            }

            return fileName;
        }

        private MailTemplateFile ParseTemplateFile(string fileContent)
        {
            string subject = "";
            string body = "";

            string subjectMarker = "Betreff:";
            string bodyMarker = "Mailtext:";

            int subjectIndex = fileContent.IndexOf(subjectMarker, StringComparison.OrdinalIgnoreCase);
            int bodyIndex = fileContent.IndexOf(bodyMarker, StringComparison.OrdinalIgnoreCase);

            if (subjectIndex >= 0 && bodyIndex > subjectIndex)
            {
                int subjectStart = subjectIndex + subjectMarker.Length;

                subject = fileContent
                    .Substring(subjectStart, bodyIndex - subjectStart)
                    .Trim();

                body = fileContent
                    .Substring(bodyIndex + bodyMarker.Length)
                    .Trim();
            }
            else
            {
                body = fileContent.Trim();
            }

            return new MailTemplateFile
            {
                Subject = subject,
                Body = body
            };
        }

        private void SelectTemplateRadioButton(string templateKey)
        {
            _isLoadingTemplate = true;

            rdoFirstContact.Checked = templateKey == FirstContactKey;
            rdoFollowUp.Checked = templateKey == FollowUpKey;
            rdoNoResponseFollowUp.Checked = templateKey == NoResponseFollowUpKey;

            _isLoadingTemplate = false;
        }

        private string GetTemplateFolderPath()
        {
            return AppPaths.TemplateFolderPath;
        }

        private string SanitizeFileName(string fileName)
        {
            foreach (char invalidChar in Path.GetInvalidFileNameChars())
            {
                fileName = fileName.Replace(invalidChar, '_');
            }

            return fileName;
        }

        private void btnCancel_Click(object? sender, EventArgs e)
        {
            DialogResult = _wasSaved ? DialogResult.OK : DialogResult.Cancel;
            Close();
        }

        private class MailTemplateState
        {
            public string DisplayName { get; set; } = "";
            public string FileSuffix { get; set; } = "";
            public string Subject { get; set; } = "";
            public string Body { get; set; } = "";
        }

        private class MailTemplateFile
        {
            public string Subject { get; set; } = "";
            public string Body { get; set; } = "";
        }
    }
}
