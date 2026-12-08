using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Threading;
using MimeKit;

namespace TherapieTerminPlaner
{
    /// <summary>
    /// Versand über das lokale Mailprogramm (Outlook, Thunderbird, Apple Mail …).
    /// Vor jeder Mail wird nachgefragt. Mails ohne Anhang werden per mailto: geöffnet,
    /// Mails mit Anhang als Entwurf (.eml), den das Mailprogramm zum Bearbeiten öffnet.
    /// </summary>
    internal static class LocalMailClient
    {
        private const int MaxMailtoLength = 1900;

        public static void Register() => MailService.LocalMailClientHandler = message =>
            Dispatcher.UIThread.InvokeAsync(() => HandleAsync(message));

        private static async Task<LocalMailClientResult> HandleAsync(MimeMessage message)
        {
            Window? owner = Dialogs.ActiveWindow;
            string recipients = string.Join(", ", message.To.Mailboxes.Select(m => string.IsNullOrWhiteSpace(m.Name) ? m.Address : $"{m.Name} <{m.Address}>"));
            int attachments = message.Attachments.Count();
            string text = $"Diese Mail im Mailprogramm öffnen?\n\nAn: {recipients}\nBetreff: {message.Subject}" +
                          (attachments > 0 ? $"\nAnhänge: {attachments}" : "") +
                          "\n\nJa = öffnen, Nein = diese Mail überspringen, Abbrechen = Versand beenden.";
            DialogResult choice = await Dialogs.ShowAsync(owner, text, "Versand über Mailprogramm", DialogIcon.Question, DialogButtons.YesNoCancel);
            if (choice == DialogResult.Cancel || choice == DialogResult.None) return LocalMailClientResult.Cancelled;
            if (choice == DialogResult.No) return LocalMailClientResult.NotSent;

            bool openedDraft;
            try
            {
                openedDraft = Open(message);
            }
            catch (Exception error)
            {
                await Dialogs.ShowAsync(owner, "Das Mailprogramm konnte nicht geöffnet werden.\n\n" + error.Message,
                    "Versand über Mailprogramm", DialogIcon.Error);
                return LocalMailClientResult.Cancelled;
            }

            string sentQuestion = "Die Mail wurde in deinem Mailprogramm geöffnet. Bitte prüfe sie dort und klicke auf Senden." +
                                  (openedDraft && !OperatingSystem.IsWindows()
                                      ? "\n\nHinweis: Falls dein Mailprogramm die Mail nur anzeigt, wähle dort „Als neu bearbeiten“."
                                      : "") +
                                  "\n\nHast du die Mail abgeschickt?";
            bool sent = await Dialogs.ConfirmAsync(owner, sentQuestion, "Versand über Mailprogramm", defaultNo: false);
            return sent ? LocalMailClientResult.Sent : LocalMailClientResult.NotSent;
        }

        private static bool Open(MimeMessage message)
        {
            string? mailto = message.Attachments.Any() || !string.IsNullOrWhiteSpace(message.InReplyTo)
                ? null : BuildMailto(message);
            if (mailto != null && mailto.Length <= MaxMailtoLength)
            {
                Dialogs.OpenWithSystem(mailto);
                return false;
            }

            string folder = Path.Combine(Path.GetTempPath(), "TherapieTerminPlaner", "Mailentwuerfe");
            Directory.CreateDirectory(folder);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            DeleteOldDrafts(folder);
            string file = Path.Combine(folder, $"Entwurf-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}.eml");
            message.Headers.Remove("X-Unsent");
            message.Headers.Add("X-Unsent", "1");
            message.WriteTo(file);
            Dialogs.OpenWithSystem(file);
            return true;
        }

        /// <summary>Entwürfe enthalten persönliche Angaben; ältere als zwei Tage werden entfernt.</summary>
        private static void DeleteOldDrafts(string folder)
        {
            foreach (string draft in Directory.EnumerateFiles(folder, "Entwurf-*.eml"))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(draft) < DateTime.UtcNow.AddDays(-2)) File.Delete(draft);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    // Ein gerade geöffneter Entwurf bleibt bis zum nächsten Mal liegen.
                }
            }
        }

        private static string BuildMailto(MimeMessage message)
        {
            string to = string.Join(",", message.To.Mailboxes.Select(m => m.Address));
            string body = message.TextBody ?? HtmlToText(message.HtmlBody ?? "");
            List<string> parts = new() { "subject=" + Uri.EscapeDataString(message.Subject ?? "") };
            string cc = string.Join(",", message.Cc.Mailboxes.Select(m => m.Address));
            if (cc.Length > 0) parts.Add("cc=" + Uri.EscapeDataString(cc));
            parts.Add("body=" + Uri.EscapeDataString(body.Replace("\r\n", "\n").Replace("\n", "\r\n")));
            return "mailto:" + Uri.EscapeDataString(to).Replace("%40", "@").Replace("%2C", ",") + "?" + string.Join("&", parts);
        }

        private static string HtmlToText(string html)
        {
            string text = Regex.Replace(html, @"<(br|/p|/div)[^>]*>", "\n", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "<[^>]+>", "");
            return System.Net.WebUtility.HtmlDecode(text).Trim();
        }
    }
}
