using System.Text;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    public class MailTemplateService
    {
        public const string OwnNamePlaceholder = "{EigenerName}";

        private static readonly Regex ClosingLine = new(
            @"^[ \t]*(?:(?:vielen dank und[ \t]+)?(?:mit[ \t]+)?(?:(?:freundlichen?|freundlichem|besten?|vielen?|lieben?|herzlichen?|schönen?)[ \t]+)?gr(?:ü|ue|u)(?:ß|ss)(?:en?)?|mfg|hochachtungsvoll)[ \t]*[,!.]?[ \t]*(?=\r?$)",
            RegexOptions.IgnoreCase | RegexOptions.Multiline);

        public static string ReplaceOwnName(string? text, string? displayName) =>
            (text ?? "").Replace(OwnNamePlaceholder, displayName?.ReplaceLineEndings(" ").Trim() ?? "", StringComparison.OrdinalIgnoreCase);

        public static string EnsureOwnNameSignature(string? body, string? displayName = null)
        {
            if (string.IsNullOrWhiteSpace(body) || body.Contains(OwnNamePlaceholder, StringComparison.OrdinalIgnoreCase))
                return body ?? "";

            string newline = body.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" :
                body.Contains('\n') ? "\n" : Environment.NewLine;
            Match? closing = ClosingLine.Matches(body).LastOrDefault();
            if (closing == null)
                return body.Insert(body.TrimEnd('\r', '\n').Length, newline + OwnNamePlaceholder);

            int lineEnd = closing.Index + closing.Length;
            string afterClosing = body[lineEnd..].TrimStart();
            int signatureEnd = afterClosing.IndexOfAny(['\r', '\n']);
            if (signatureEnd < 0) signatureEnd = afterClosing.Length;
            if (!string.IsNullOrWhiteSpace(displayName) &&
                string.Equals(afterClosing[..signatureEnd].TrimEnd(), displayName.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return body[..lineEnd] + newline + OwnNamePlaceholder + afterClosing[signatureEnd..];
            }

            return body.Insert(lineEnd, newline + OwnNamePlaceholder);
        }

        internal static void EnsureOwnNameSignatures(AppSettings settings)
        {
            if (settings.Templates is not { } templates) return;
            string? name = settings.Mail?.DisplayName;
            templates.FirstContactBody = EnsureOwnNameSignature(templates.FirstContactBody, name);
            templates.WaitingListFollowUpBody = EnsureOwnNameSignature(templates.WaitingListFollowUpBody, name);
            templates.NoResponseFollowUpBody = EnsureOwnNameSignature(templates.NoResponseFollowUpBody, name);
            templates.AppointmentConfirmationBody = EnsureOwnNameSignature(templates.AppointmentConfirmationBody, name);
        }

        public string TemplateFolderPath => AppPaths.TemplateFolderPath;

        public void SaveTemplateFile(string filePath, string displayName, string subject, string body)
        {
            string? folderPath = Path.GetDirectoryName(filePath);

            if (!string.IsNullOrWhiteSpace(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            string fileContent =
                $"Mailart: {displayName}\r\n" +
                $"Betreff:\r\n{subject}\r\n\r\n" +
                $"Mailtext:\r\n{body}\r\n";

            File.WriteAllText(
                filePath,
                fileContent,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)
            );
        }

        public MailTemplateFile ParseTemplateFile(string fileContent)
        {
            string subject = "";
            string body = "";

            const string subjectMarker = "Betreff:";
            const string bodyMarker = "Mailtext:";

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
    }

    public class MailTemplateFile
    {
        public string Subject { get; set; } = "";
        public string Body { get; set; } = "";
    }
}
