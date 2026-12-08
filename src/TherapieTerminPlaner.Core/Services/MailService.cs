using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Search;
using MailKit.Security;
using MimeKit;
using MimeKit.Utils;
using System.Diagnostics;

namespace TherapieTerminPlaner
{
    public class MailService
    {
        private static readonly SemaphoreSlim SendLock = new(1, 1);
        private static long _lastMailAttempt;

        /// <summary>
        /// Wird von der Oberfläche gesetzt: fragt nach, öffnet die Mail im lokalen Mailprogramm und
        /// meldet, ob sie dort abgeschickt wurde.
        /// </summary>
        public static Func<MimeMessage, Task<LocalMailClientResult>>? LocalMailClientHandler { get; set; }

        public static string GetConfiguredSmtpPassword(MailSettings? settings)
        {
            if (settings is { UseLocalMailClient: true })
            {
                return "";
            }

            if (settings == null ||
                string.IsNullOrWhiteSpace(settings.EmailAddress) ||
                string.IsNullOrWhiteSpace(settings.UserName) ||
                string.IsNullOrWhiteSpace(settings.EncryptedPassword) ||
                string.IsNullOrWhiteSpace(settings.SmtpHost) ||
                settings.SmtpPort is < 1 or > 65535)
            {
                throw new InvalidOperationException("Bitte prüfe Mailadresse, Benutzername, Passwort, SMTP-Server und Port unter Einstellungen → Mail.");
            }

            string password = PasswordProtector.Unprotect(settings.EncryptedPassword);
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException("Das gespeicherte Mail-Passwort konnte nicht gelesen werden. Bitte trage es unter Einstellungen → Mail erneut ein.");
            }

            return password;
        }

        public async Task SendMessageAsync(
            MailSettings mailSettings,
            string password,
            string recipientName,
            string recipientAddress,
            string subject,
            string bodyText,
            IEnumerable<string>? attachmentPaths = null)
        {
            MimeMessage message = CreateMessage(
                mailSettings,
                recipientName,
                recipientAddress,
                subject,
                bodyText,
                attachmentPaths
            );

            await SendMessageAsync(mailSettings, password, message);
        }

        public async Task SendMessageAsync(MailSettings settings, string password, MimeMessage message)
        {
            if (settings.UseLocalMailClient)
            {
                LocalMailClientResult local = await SendViaLocalClientAsync(message);
                if (local != LocalMailClientResult.Sent)
                {
                    throw new LocalMailClientCancelledException(local);
                }
                return;
            }

            await SendLock.WaitAsync();
            try
            {
                await WaitForMailSpacingAsync(settings.DelayBetweenMailsSeconds);
                using SmtpClient client = await ConnectSmtpAsync(settings, password);
                await SendOverSmtpAsync(client, message);
                await DisconnectSmtpAsync(client);
            }
            finally
            {
                SendLock.Release();
            }
        }

        public async Task<MailSendBatchResult> SendBatchAsync(
            MailSettings settings,
            string password,
            IReadOnlyList<MailSendItem> items,
            Action<MailSendProgress>? reportProgress = null,
            bool stopOnFailure = false)
        {
            MailSendBatchResult result = new();
            if (items.Count == 0)
            {
                return result;
            }

            int delay = Math.Clamp(settings.DelayBetweenMailsSeconds, 1, 120);
            MailDiagnostics.Write(MailDebugArea.Versand, $"Versandlauf mit {items.Count} Nachricht(en), Abstand {delay} s.");
            await SendLock.WaitAsync();
            try
            {
                using SmtpClient? client = settings.UseLocalMailClient ? null : await ConnectSmtpAsync(settings, password);
                for (int i = 0; i < items.Count; i++)
                {
                    MailSendItem item = items[i];
                    MimeMessage message;
                    try
                    {
                        message = item.CreateMessage();
                    }
                    catch (Exception error)
                    {
                        MailDiagnostics.Failure(MailDebugArea.Versand, $"Mailentwurf für {item.RecipientAddress} fehlgeschlagen", error);
                        result.Failures.Add(CreateFailure(i, item, error.Message));
                        reportProgress?.Invoke(new(i, item.RecipientName, MailSendPhase.Failed));
                        if (stopOnFailure) break;
                        continue;
                    }

                    using MimeMessage outgoingMessage = message;
                    if (client != null)
                    {
                        await WaitForMailSpacingAsync(delay, remaining =>
                            reportProgress?.Invoke(new(i, item.RecipientName, MailSendPhase.Waiting, remaining)));
                    }
                    reportProgress?.Invoke(new(i, item.RecipientName, MailSendPhase.Sending));
                    try
                    {
                        item.BeforeSend?.Invoke();
                    }
                    catch (Exception error)
                    {
                        MailDiagnostics.Failure(MailDebugArea.Versand, "Versandstatus konnte nicht gespeichert werden", error);
                        result.Failures.Add(CreateFailure(i, item, error.Message));
                        reportProgress?.Invoke(new(i, item.RecipientName, MailSendPhase.Failed));
                        if (stopOnFailure) break;
                        continue;
                    }

                    bool accepted = false;
                    try
                    {
                        if (client == null)
                        {
                            LocalMailClientResult local = await SendViaLocalClientAsync(message);
                            if (local == LocalMailClientResult.Cancelled)
                            {
                                result.Failures.Add(CreateFailure(i, item, "Versand im Mailprogramm abgebrochen."));
                                reportProgress?.Invoke(new(i, item.RecipientName, MailSendPhase.Failed));
                                result.StoppedEarly = true;
                                result.StopReason = "Der Versand über das Mailprogramm wurde abgebrochen.";
                                break;
                            }
                            if (local == LocalMailClientResult.NotSent)
                            {
                                result.Failures.Add(CreateFailure(i, item, "Mail wurde im Mailprogramm nicht abgeschickt."));
                                reportProgress?.Invoke(new(i, item.RecipientName, MailSendPhase.Failed));
                                continue;
                            }
                        }
                        else
                        {
                            await SendOverSmtpAsync(client, message);
                        }
                        accepted = true;
                    }
                    catch (SmtpCommandException error)
                    {
                        result.Failures.Add(CreateFailure(i, item, error.Message,
                            (int)error.StatusCode is >= 400 and < 500));
                        reportProgress?.Invoke(new(i, item.RecipientName, MailSendPhase.Failed));
                        if (client is { IsConnected: false } || IsLikelyRateLimit(error))
                        {
                            result.StoppedEarly = true;
                            result.StopReason = "Der SMTP-Server hat den Versand unterbrochen oder vorübergehend begrenzt.";
                            break;
                        }
                        if (stopOnFailure) break;
                    }
                    catch (Exception error)
                    {
                        MailSendFailure failure = CreateFailure(i, item, $"Versandstatus unklar. Bitte vor einem erneuten Versuch prüfen. {error.Message}");
                        failure.DeliveryUncertain = true;
                        result.Failures.Add(failure);
                        reportProgress?.Invoke(new(i, item.RecipientName, MailSendPhase.Failed));
                        result.StoppedEarly = true;
                        result.StopReason = "Die verbleibenden Mails wurden zurückgestellt.";
                        break;
                    }
                    if (accepted)
                    {
                        result.SuccessCount++;
                        try
                        {
                            item.RecordSent(message);
                            MailDiagnostics.Write(MailDebugArea.Versand,
                                $"Versandstatus lokal gespeichert.{MailDiagnostics.Reference(message.MessageId)}");
                        }
                        catch (Exception error)
                        {
                            MailDiagnostics.Failure(MailDebugArea.Versand,
                                $"SMTP-Annahme bereits erfolgt, lokales Speichern fehlgeschlagen{MailDiagnostics.Reference(message.MessageId)}",
                                error);
                            result.RecordingFailures.Add(CreateFailure(i, item, error.Message));
                            result.StoppedEarly = true;
                            result.StopReason = "Die verbleibenden Mails wurden zurückgestellt.";
                            break;
                        }

                        reportProgress?.Invoke(new(i, item.RecipientName, MailSendPhase.Sent));
                    }

                }

                if (client != null) await DisconnectSmtpAsync(client);
                MailDiagnostics.Write(MailDebugArea.Versand,
                    $"Versandlauf beendet: {result.SuccessCount}/{items.Count} von SMTP angenommen, " +
                    $"{result.Failures.Count} Versandfehler, {result.RecordingFailures.Count} Speicherfehler. {result.StopReason}");
                return result;
            }
            finally
            {
                SendLock.Release();
            }
        }

        private static async Task<LocalMailClientResult> SendViaLocalClientAsync(MimeMessage message)
        {
            if (LocalMailClientHandler == null)
            {
                throw new InvalidOperationException("Der Versand über das lokale Mailprogramm ist hier nicht verfügbar.");
            }

            MailDiagnostics.Write(MailDebugArea.Versand,
                $"Mail an {string.Join(", ", message.To.Mailboxes.Select(m => m.Address))} wird im lokalen Mailprogramm geöffnet.");
            LocalMailClientResult result = await LocalMailClientHandler(message);
            MailDiagnostics.Write(MailDebugArea.Versand, $"Lokales Mailprogramm: {result}.");
            return result;
        }

        private static async Task WaitForMailSpacingAsync(int seconds, Action<int>? reportWaiting = null)
        {
            if (_lastMailAttempt == 0) return;
            TimeSpan spacing = TimeSpan.FromSeconds(Math.Clamp(seconds, 1, 120));
            TimeSpan remaining = spacing - Stopwatch.GetElapsedTime(_lastMailAttempt);
            while (remaining > TimeSpan.Zero)
            {
                reportWaiting?.Invoke((int)Math.Ceiling(remaining.TotalSeconds));
                await Task.Delay(remaining > TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : remaining);
                remaining = spacing - Stopwatch.GetElapsedTime(_lastMailAttempt);
            }
        }

        private static async Task SendOverSmtpAsync(SmtpClient client, MimeMessage message)
        {
            string reference = MailDiagnostics.Reference(message.MessageId);
            if (MailDiagnostics.IsEnabled)
            {
                string recipients = string.Join(", ", message.To.Mailboxes.Select(mailbox => mailbox.Address));
                string reply = string.IsNullOrWhiteSpace(message.InReplyTo) ? "" :
                    $" Antwort auf{MailDiagnostics.Reference(message.InReplyTo)}.";
                MailDiagnostics.Write(MailDebugArea.Versand,
                    $"An {recipients} – {MailDiagnostics.OneLine(message.Subject, 200)} " +
                    $"({message.Attachments.Count()} Anhang/Anhänge).{reference}{reply}");
            }

            try
            {
                await client.SendAsync(message);
                MailDiagnostics.Write(MailDebugArea.Versand, $"SMTP-Server hat die Nachricht angenommen.{reference}");
            }
            catch (Exception error)
            {
                string stage = error is SmtpCommandException ? "SMTP hat einen Fehler gemeldet" : "SMTP-Annahme unklar";
                MailDiagnostics.Failure(MailDebugArea.Versand, stage + reference, error);
                throw;
            }
            finally
            {
                _lastMailAttempt = Stopwatch.GetTimestamp();
            }
        }

        private async Task<SmtpClient> ConnectSmtpAsync(MailSettings settings, string password)
        {
            SmtpClient client = new() { Timeout = 20000 };
            SecureSocketOptions options = GetSmtpSocketOptions(settings);
            EnsureEncryptedOrLocal(settings.SmtpHost, options, "SMTP");
            string stage = "SMTP-Verbindungsaufbau";
            try
            {
                MailDiagnostics.Write(MailDebugArea.Versand, $"SMTP-Verbindung zu {settings.SmtpHost}:{settings.SmtpPort} ({options}).");
                await client.ConnectAsync(settings.SmtpHost, settings.SmtpPort, options);
                stage = "SMTP-Anmeldung";
                await client.AuthenticateAsync(settings.UserName, password);
                MailDiagnostics.Write(MailDebugArea.Versand, "SMTP-Anmeldung erfolgreich.");
                return client;
            }
            catch (Exception error)
            {
                client.Dispose();
                MailDiagnostics.Failure(MailDebugArea.Versand, stage, error);
                throw;
            }
        }

        private static async Task DisconnectSmtpAsync(SmtpClient client)
        {
            if (!client.IsConnected)
            {
                return;
            }

            try
            {
                await client.DisconnectAsync(true);
            }
            catch (Exception error) when (error is IOException || error is SmtpCommandException || error is TimeoutException)
            {
                // A failed QUIT does not undo a message already accepted by SMTP.
                MailDiagnostics.Failure(MailDebugArea.Versand, "SMTP-Verbindung beendet, QUIT-Aufruf fehlgeschlagen", error);
            }
        }

        private static MailSendFailure CreateFailure(int index, MailSendItem item, string error, bool canRetryAutomatically = false)
        {
            return new MailSendFailure
            {
                ItemIndex = index,
                CanRetryAutomatically = canRetryAutomatically,
                PracticeName = item.RecipientName,
                Email = item.RecipientAddress,
                ErrorMessage = error
            };
        }

        private static bool IsLikelyRateLimit(SmtpCommandException error)
        {
            string[] hints = { "rate", "quota", "limit", "too many", "temporary", "temporarily", "try again", "spam", "blocked", "throttl", "4.7", "4.3", "5.7" };
            return hints.Any(hint => error.Message.Contains(hint, StringComparison.OrdinalIgnoreCase));
        }

        public MimeMessage CreateMessage(
            MailSettings mailSettings,
            string recipientName,
            string recipientAddress,
            string subject,
            string bodyText,
            IEnumerable<string>? attachmentPaths = null)
        {
            string fromAddress = mailSettings.EmailAddress.Trim();
            string fromName = mailSettings.DisplayName.Trim();

            if (string.IsNullOrWhiteSpace(fromName))
            {
                fromName = fromAddress;
            }

            if (string.IsNullOrWhiteSpace(recipientName))
            {
                recipientName = recipientAddress;
            }

            MimeMessage message = new();
            message.MessageId = MimeUtils.GenerateMessageId();
            message.From.Add(new MailboxAddress(fromName, fromAddress));
            message.To.Add(new MailboxAddress(recipientName.Trim(), recipientAddress.Trim()));
            message.Subject = subject;

            BodyBuilder bodyBuilder = new()
            {
                TextBody = bodyText
            };

            foreach (string attachmentPath in attachmentPaths ?? Enumerable.Empty<string>())
            {
                if (!File.Exists(attachmentPath))
                {
                    throw new FileNotFoundException(
                        $"Der Anhang „{Path.GetFileName(attachmentPath)}“ ist nicht mehr vorhanden. Bitte wähle ihn erneut aus.",
                        attachmentPath);
                }

                bodyBuilder.Attachments.Add(attachmentPath);
            }

            message.Body = bodyBuilder.ToMessageBody();

            return message;
        }

        public async Task<List<MailInboxMessage>> FetchUnreadMailsAsync(MailSettings mailSettings, string password)
        {
            List<MailInboxMessage> messages = new();

            using ImapClient imapClient = await OpenInboxAsync(mailSettings, password, FolderAccess.ReadOnly);

            IList<UniqueId> unreadMessageIds = await imapClient.Inbox.SearchAsync(SearchQuery.NotSeen);

            foreach (UniqueId messageId in unreadMessageIds)
            {
                MimeMessage message = await imapClient.Inbox.GetMessageAsync(messageId);

                messages.Add(new MailInboxMessage
                {
                    FromName = message.From.Mailboxes.FirstOrDefault()?.Name ?? "",
                    FromAddress = message.From.Mailboxes.FirstOrDefault()?.Address ?? "",
                    Subject = message.Subject ?? "",
                    DateText = DateTextFormatter.FormatDate(message.Date.LocalDateTime),
                    SortTimestamp = DateTextFormatter.FormatSortTimestamp(message.Date.LocalDateTime),
                    BodyText = GetReadableMailBody(message)
                });
            }

            await imapClient.DisconnectAsync(true);
            MailDiagnostics.Write(MailDebugArea.Empfang, $"{messages.Count} ungelesene Nachricht(en) abgerufen.");
            return messages;
        }

        /// <summary>
        /// Zugangsdaten und Mailinhalte dürfen nur verschlüsselt übertragen werden (BSI TR-02102-2).
        /// Unverschlüsselt ist nur ein Server auf diesem Rechner erlaubt, etwa ein lokaler Testserver.
        /// </summary>
        internal static void EnsureEncryptedOrLocal(string host, SecureSocketOptions options, string protocol)
        {
            if (options != SecureSocketOptions.None) return;
            string normalized = (host ?? "").Trim().ToLowerInvariant();
            bool isLocal = normalized is "localhost" or "127.0.0.1" or "::1" or "[::1]";
            if (!isLocal)
            {
                throw new InvalidOperationException(
                    $"{protocol}: Unverschlüsselte Verbindungen zu {host} sind aus Sicherheitsgründen gesperrt. " +
                    "Bitte aktiviere SSL/TLS bzw. STARTTLS in den Mail-Einstellungen.");
            }
        }

        public SecureSocketOptions GetSmtpSocketOptions(MailSettings mailSettings)
        {
            if (!mailSettings.SmtpUseStartTls)
            {
                return SecureSocketOptions.None;
            }

            if (mailSettings.SmtpPort == 465)
            {
                return SecureSocketOptions.SslOnConnect;
            }

            return SecureSocketOptions.StartTls;
        }

        public SecureSocketOptions GetImapSocketOptions(MailSettings mailSettings)
        {
            if (!mailSettings.ImapUseSsl)
            {
                return SecureSocketOptions.None;
            }

            if (mailSettings.ImapPort == 993)
            {
                return SecureSocketOptions.SslOnConnect;
            }

            return SecureSocketOptions.StartTls;
        }

        public static string GetConfiguredImapPassword(MailSettings settings)
        {
            if (string.IsNullOrWhiteSpace(settings.UserName) ||
                string.IsNullOrWhiteSpace(settings.ImapHost) ||
                settings.ImapPort is < 1 or > 65535)
            {
                throw new InvalidOperationException("Bitte prüfe den Benutzernamen und die IMAP-Einstellungen unter Einstellungen → Mail.");
            }

            string password = PasswordProtector.Unprotect(settings.EncryptedPassword);
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException("Bitte speichere unter Einstellungen → Mail das Passwort für dieses Postfach.");
            }

            return password;
        }

        public async Task<IReadOnlyList<MailboxInboxItem>> ListInboxAsync(
            MailSettings settings, string password, CancellationToken cancellationToken = default)
        {
            using ImapClient client = await OpenInboxAsync(settings, password, FolderAccess.ReadOnly, cancellationToken);
            IMailFolder inbox = client.Inbox;
            if (inbox.Count == 0)
            {
                MailDiagnostics.Write(MailDebugArea.Empfang, "Der Posteingang ist leer.");
                return Array.Empty<MailboxInboxItem>();
            }

            IList<IMessageSummary> summaries = await inbox.FetchAsync(0, -1,
                MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.Flags |
                MessageSummaryItems.InternalDate, cancellationToken);

            List<MailboxInboxItem> items = summaries.Where(summary => summary.UniqueId.IsValid).Select(summary =>
                {
                    MailboxAddress? sender = summary.Envelope?.From.Mailboxes.FirstOrDefault();
                    return new MailboxInboxItem(summary.UniqueId, inbox.UidValidity,
                        sender?.Name ?? "", sender?.Address ?? "", summary.Envelope?.Subject ?? "",
                        summary.Envelope?.Date ?? summary.InternalDate ?? DateTimeOffset.MinValue,
                        (summary.Flags & MessageFlags.Seen) == MessageFlags.Seen);
                })
                .OrderByDescending(item => item.Date)
                .ThenByDescending(item => item.Uid.Id)
                .ToList();
            MailDiagnostics.Write(MailDebugArea.Empfang,
                $"Posteingang geladen: {items.Count} Nachricht(en), {items.Count(item => !item.IsRead)} ungelesen.");
            return items;
        }

        public async Task<MimeMessage> ReadInboxMessageAsync(
            MailSettings settings, string password, MailboxInboxItem item, CancellationToken cancellationToken = default)
        {
            using ImapClient client = await OpenInboxAsync(settings, password, FolderAccess.ReadOnly, cancellationToken);
            VerifyInboxItem(client.Inbox, item);
            MimeMessage message = await client.Inbox.GetMessageAsync(item.Uid, cancellationToken);
            MailDiagnostics.Write(MailDebugArea.Empfang,
                $"Vorschau geladen – UID {item.Uid.Id}, {item.FromAddress} – {MailDiagnostics.OneLine(item.Subject, 200)}." +
                MailDiagnostics.Reference(message.MessageId));
            return message;
        }

        public async Task SetInboxReadAsync(
            MailSettings settings, string password, MailboxInboxItem item, bool isRead, CancellationToken cancellationToken = default)
        {
            using ImapClient client = await OpenInboxAsync(settings, password, FolderAccess.ReadWrite, cancellationToken);
            VerifyInboxItem(client.Inbox, item);
            if (isRead)
            {
                await client.Inbox.AddFlagsAsync(item.Uid, MessageFlags.Seen, true, cancellationToken);
            }
            else
            {
                await client.Inbox.RemoveFlagsAsync(item.Uid, MessageFlags.Seen, true, cancellationToken);
            }
            MailDiagnostics.Write(MailDebugArea.Empfang,
                $"UID {item.Uid.Id} als {(isRead ? "gelesen" : "ungelesen")} markiert.");
        }

        public async Task MoveInboxMessageToTrashAsync(
            MailSettings settings, string password, MailboxInboxItem item, CancellationToken cancellationToken = default)
        {
            using ImapClient client = await OpenInboxAsync(settings, password, FolderAccess.ReadWrite, cancellationToken);
            VerifyInboxItem(client.Inbox, item);
            IMailFolder? trash = (client.Capabilities & (ImapCapabilities.SpecialUse | ImapCapabilities.XList)) != 0
                ? client.GetFolder(SpecialFolder.Trash)
                : null;
            if (trash == null)
            {
                FolderNamespace personal = client.PersonalNamespaces.FirstOrDefault()
                    ?? throw new InvalidOperationException("Der IMAP-Server meldet keinen persönlichen Ordnerbereich.");
                IMailFolder root = client.GetFolder(personal);
                try
                {
                    trash = await root.GetSubfolderAsync("Trash", cancellationToken);
                }
                catch (FolderNotFoundException)
                {
                    trash = await root.CreateAsync("Trash", true, cancellationToken);
                }
            }

            if (trash == null || !trash.Exists || trash.FullName == client.Inbox.FullName)
            {
                throw new InvalidOperationException("Der Papierkorb konnte auf dem IMAP-Server nicht geöffnet werden.");
            }

            await client.Inbox.MoveToAsync(item.Uid, trash, cancellationToken);
            MailDiagnostics.Write(MailDebugArea.Empfang, $"UID {item.Uid.Id} in den IMAP-Papierkorb verschoben.");
        }

        internal async Task<ImapClient> OpenInboxAsync(
            MailSettings settings, string password, FolderAccess access, CancellationToken cancellationToken = default)
        {
            ImapClient client = new() { Timeout = 15000 };
            SecureSocketOptions options = GetImapSocketOptions(settings);
            EnsureEncryptedOrLocal(settings.ImapHost, options, "IMAP");
            string stage = "IMAP-Verbindungsaufbau";
            try
            {
                MailDiagnostics.Write(MailDebugArea.Empfang, $"IMAP-Verbindung zu {settings.ImapHost}:{settings.ImapPort} ({options}).");
                await client.ConnectAsync(settings.ImapHost, settings.ImapPort, options, cancellationToken);
                stage = "IMAP-Anmeldung";
                await client.AuthenticateAsync(settings.UserName, password, cancellationToken);
                stage = "IMAP-Posteingang öffnen";
                await client.Inbox.OpenAsync(access, cancellationToken);
                MailDiagnostics.Write(MailDebugArea.Empfang, $"IMAP-Posteingang geöffnet, {client.Inbox.Count} Nachricht(en).");
                return client;
            }
            catch (Exception error)
            {
                client.Dispose();
                MailDiagnostics.Failure(MailDebugArea.Empfang, stage, error);
                throw;
            }
        }

        private static void VerifyInboxItem(IMailFolder inbox, MailboxInboxItem item)
        {
            if (inbox.UidValidity != item.UidValidity)
            {
                throw new InvalidOperationException("Der Posteingang wurde auf dem Server neu angelegt. Bitte rufe die Mail-Liste erneut ab.");
            }
        }

        public string GetReadableMailBody(MimeMessage message)
        {
            if (!string.IsNullOrWhiteSpace(message.TextBody))
            {
                return message.TextBody;
            }

            if (!string.IsNullOrWhiteSpace(message.HtmlBody))
            {
                return ConvertHtmlToPlainText(message.HtmlBody);
            }

            return "";
        }

        /// <summary>
        /// Wandelt HTML-Mails in lesbaren Text um. Kopfbereich, Stylesheets, Skripte und Kommentare
        /// werden vollständig entfernt, damit sie nicht in Vorschau und Mailauswertung landen.
        /// </summary>
        internal static string ConvertHtmlToPlainText(string? html, string lineBreak = "\n", string paragraphBreak = "\n")
        {
            const System.Text.RegularExpressions.RegexOptions IgnoreCaseSingleLine =
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline;

            string text = html ?? "";
            text = System.Text.RegularExpressions.Regex.Replace(text, @"<!--.*?-->", "", IgnoreCaseSingleLine);
            text = System.Text.RegularExpressions.Regex.Replace(text, @"<(head|style|script|title)\b[^>]*>.*?</\1\s*>", "", IgnoreCaseSingleLine);
            text = System.Text.RegularExpressions.Regex.Replace(text, @"<br\s*/?>", lineBreak, IgnoreCaseSingleLine);
            text = System.Text.RegularExpressions.Regex.Replace(text, @"</p\s*>", paragraphBreak, IgnoreCaseSingleLine);
            text = System.Text.RegularExpressions.Regex.Replace(text, @"</(div|tr|li|h[1-6]|blockquote)\s*>", lineBreak, IgnoreCaseSingleLine);
            text = System.Text.RegularExpressions.Regex.Replace(text, @"<[^>]*>", "", IgnoreCaseSingleLine);
            text = System.Net.WebUtility.HtmlDecode(text);
            text = System.Text.RegularExpressions.Regex.Replace(text, @"[ \t\u00A0]+(?=\r?\n)", "");
            text = System.Text.RegularExpressions.Regex.Replace(text, @"(?:\r?\n){3,}", lineBreak + lineBreak);

            return text.Trim();
        }
    }

    public enum LocalMailClientResult
    {
        Sent,
        NotSent,
        Cancelled
    }

    public sealed class LocalMailClientCancelledException : OperationCanceledException
    {
        public LocalMailClientCancelledException(LocalMailClientResult result)
            : base(result == LocalMailClientResult.NotSent
                ? "Die Mail wurde im Mailprogramm nicht abgeschickt."
                : "Der Versand über das Mailprogramm wurde abgebrochen.")
        {
            Result = result;
        }

        public LocalMailClientResult Result { get; }
    }
}
