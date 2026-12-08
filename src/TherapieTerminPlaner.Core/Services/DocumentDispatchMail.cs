using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using MimeKit;
using MimeKit.IO;
using MimeKit.Utils;

namespace TherapieTerminPlaner
{
    internal sealed record DocumentFile(string Path, long Bytes, DateTime LastWriteUtc)
    {
        internal string Name => System.IO.Path.GetFileName(Path);

        internal static DocumentFile Read(string path)
        {
            FileInfo file = new(path);
            return new(file.FullName, file.Length, file.LastWriteTimeUtc);
        }

        internal void VerifyUnchanged()
        {
            if (Read(Path) != this)
            {
                throw new IOException($"„{Name}“ wurde seit der Auswahl geändert. Verwende die ursprüngliche Datei oder stelle den Entwurf neu zusammen.");
            }
        }
    }

    internal enum DocumentMailState { Pending, Sending, Sent }

    internal sealed record DocumentDispatchPart(int Number, string MessageId, string Subject, string Body,
        List<DocumentFile> Files)
    {
        public DocumentMailState State { get; set; }
    }

    internal sealed record DocumentDispatchPlan(string SenderAddress, string RecipientAddress, string RecipientName,
        string SourceHistoryId, string SourceMessageId, PostalDocumentReminder? Reminder, List<DocumentDispatchPart> Parts)
    {
        public string ReplyMailType { get; init; } = "";
        public PracticeTask? FollowUpTask { get; init; }
        public PracticeTask[]? FollowUpTasks { get; init; }

        internal string MailType => Reminder != null ? "Kalenderexport Postversand" :
            ReplyMailType.Length > 0 ? ReplyMailType : "Unterlagen senden";
        internal bool CanReset => Parts.All(part => part.State == DocumentMailState.Pending);
        internal IReadOnlyList<PracticeTask> ReplyFollowUps => FollowUpTasks ??
            (FollowUpTask is { } task ? [task] : []);

        internal string ReplyMessageId(DocumentDispatchPart part) =>
            SourceMessageId.Length > 0 ? SourceMessageId : part.Number > 1 ? Parts[0].MessageId : "";
    }

    internal sealed record PostalDocumentReminder(DateTime Date, string PracticeName, string Address, string[] FileNames)
    {
        internal const string Title = "Postversand prüfen";
        internal const string CalendarFileName = "Postversand.ics";
        internal const string ChecklistFileName = "Postversand-Checkliste.html";

        private static readonly string[] Checklist =
        [
            "Angeforderte Unterlagen zusammentragen, ausdrucken oder kopieren",
            "Lesbarkeit, Vollständigkeit und erforderliche Unterschriften prüfen",
            "Bei Bedarf ein Anschreiben und eine Kopie für die eigenen Unterlagen vorbereiten",
            "Passenden Umschlag wählen, adressieren und Absender ergänzen",
            "Briefmarken bzw. Porto nach Größe und Gewicht prüfen",
            "Brief einwerfen oder abgeben und Versanddatum bzw. Einlieferungsbeleg festhalten"
        ];

        internal PracticeTask CreateTask(PracticeTask original, string? calendarUid = null) => new()
        {
            Id = $"{original.Id}-{PracticeTaskTypes.ReviewPostalDocuments}",
            PracticeId = original.PracticeId,
            Type = PracticeTaskTypes.ReviewPostalDocuments,
            Title = Title,
            Description = "Prüfen, ob die Unterlagen an die Praxis verschickt wurden.",
            Channel = "Post",
            DueAt = Date,
            PriorityBase = original.PriorityBase,
            DisplayLane = original.DisplayLane,
            ColorKey = "Documents",
            IsFollowUp = true,
            Source = "Unterlagen per Post",
            CalendarExportEnabled = calendarUid != null,
            CalendarExportedAt = calendarUid != null ? DateTime.Now : null,
            CalendarUid = calendarUid ?? "",
            Notes = ToText()
        };

        internal string ToText() =>
            $"Empfängeradresse:\r\n{Address}\r\n\r\n" +
            (FileNames.Length == 0 ? "" : "Ausgewählte Unterlagen:\r\n" + string.Join("\r\n", FileNames.Select(name => "- " + name)) + "\r\n\r\n") +
            "Checkliste:\r\n" + string.Join("\r\n", Checklist.Select(item => "☐ " + item));

        internal string ToHtml()
        {
            string address = WebUtility.HtmlEncode(Address.ReplaceLineEndings("\n")).Replace("\n", "<br>");
            string files = FileNames.Length == 0 ? "" : "<h2>Ausgewählte Unterlagen</h2><ul>" +
                string.Concat(FileNames.Select(name => "<li>" + WebUtility.HtmlEncode(name) + "</li>")) + "</ul>";
            string steps = string.Concat(Checklist.Select(item =>
                "<li><label><input type=\"checkbox\"> <span>" + WebUtility.HtmlEncode(item) + "</span></label></li>"));
            return $$"""
                <!doctype html>
                <html lang="de">
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>Checkliste Postversand</title>
                <style>
                body { font: 1.05rem/1.5 system-ui, sans-serif; max-width: 42rem; margin: auto; padding: 1rem; }
                h1 { font-size: 1.55rem; } h2 { font-size: 1.2rem; }
                address { font-style: normal; } .steps { padding: 0; list-style: none; }
                label { display: flex; align-items: flex-start; gap: .75rem; padding: .7rem 0; cursor: pointer; }
                input { width: 1.35rem; height: 1.35rem; flex: none; }
                input:checked + span { text-decoration: line-through; }
                </style>
                <h1>Checkliste Postversand</h1>
                <p>Erinnerung am {{Date:dd.MM.yyyy}}</p>
                <h2>Empfängeradresse</h2><address>{{address}}</address>
                {{files}}
                <h2>Versand vorbereiten und prüfen</h2><ul class="steps">{{steps}}</ul>
                </html>
                """;
        }
    }

    internal static class DocumentDispatchMail
    {
        private static readonly FormatOptions WireFormat = CreateWireFormat();

        internal static int SizeLimitMb(MailSettings settings) => settings.MessageSizeLimitMb > 0
            ? Math.Min(settings.MessageSizeLimitMb, MailSettings.MaximumMessageSizeMb) : MailSettings.DefaultMessageSizeMb;

        internal static long SizeLimitBytes(MailSettings settings) => SizeLimitMb(settings) * 1_000_000L;

        internal static DocumentDispatchPlan PrepareTaskReply(MailSettings settings, PracticeEntry practice,
            MailHistoryEntry source, string mailType, string body, PracticeTask[] followUps)
        {
            if (!MailAddress.TryCreate(source.From, out MailAddress? recipient))
            {
                throw new InvalidOperationException("Die ursprüngliche Mail enthält keine gültige Absenderadresse.");
            }

            string subject = string.IsNullOrWhiteSpace(source.Subject) ? mailType :
                source.Subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? source.Subject : "Re: " + source.Subject;
            return new(settings.EmailAddress.Trim(), recipient.Address,
                string.IsNullOrWhiteSpace(recipient.DisplayName) ? practice.Name : recipient.DisplayName,
                source.Id, source.SourceMessageId.Trim().Trim('<', '>'), null,
                [new(1, MimeUtils.GenerateMessageId(), subject, body, [])])
            {
                ReplyMailType = mailType,
                FollowUpTasks = followUps
            };
        }

        internal static DocumentDispatchPlan PrepareReply(MailSettings settings, PracticeTask task, PracticeEntry practice,
            MailHistoryEntry? source, IReadOnlyList<DocumentFile> files)
        {
            if (files.Count == 0)
            {
                throw new InvalidOperationException("Wähle zuerst unter „Unterlagen zusammenstellen“ mindestens eine Datei aus.");
            }
            if (!MailAddress.TryCreate(source?.From, out MailAddress? recipient) &&
                !MailAddress.TryCreate(practice.Email, out recipient))
            {
                throw new InvalidOperationException("Für die Praxis fehlt eine gültige E-Mail-Adresse.");
            }

            long limit = SizeLimitBytes(settings);
            foreach (DocumentFile file in files)
            {
                file.VerifyUnchanged();
                if (file.Bytes > limit) throw FileTooLarge(file, settings);
            }

            string subject = string.IsNullOrWhiteSpace(source?.Subject) ? "Angeforderte Unterlagen" :
                source.Subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? source.Subject : "Re: " + source.Subject;
            string reference = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(task.Id)))[..12];
            string signature = MailTemplateService.ReplaceOwnName(MailTemplateService.OwnNamePlaceholder, settings.DisplayName);
            string quote = source == null ? "" : "\r\n\r\n--- Ursprüngliche Nachricht ---\r\n" +
                $"Von: {source.From}\r\nDatum: {source.SentOrReceivedAt}\r\nBetreff: {source.Subject}\r\n\r\n" +
                source.BodyText.ReplaceLineEndings("\r\n").TrimEnd();
            DocumentDispatchPlan plan = new(settings.EmailAddress.Trim(), recipient.Address,
                string.IsNullOrWhiteSpace(recipient.DisplayName) ? practice.Name : recipient.DisplayName,
                source?.Id ?? "", source?.SourceMessageId?.Trim().Trim('<', '>') ?? "", null, []);

            DocumentDispatchPart MakePart(int number, int total, string id, List<DocumentFile> attachments)
            {
                string attachmentList = string.Join("\r\n", attachments.Select(file => "- " + file.Name));
                string opening = number == 1
                    ? "vielen Dank für Ihre Nachricht. Anbei sende ich Ihnen die angeforderten Unterlagen."
                    : "anbei erhalten Sie die weiteren Unterlagen zu meiner vorherigen Nachricht.";
                string partNote = total > 1 ? $"\r\nDiese Nachricht ist Teil {number}/{total} (Vorgang {reference}).\r\n" : "";
                string body = $"Sehr geehrte Damen und Herren,\r\n\r\n{opening}\r\n{partNote}\r\n" +
                    $"In dieser Mail beigefügt:\r\n{attachmentList}\r\n\r\n" +
                    $"Vielen Dank für Ihre Unterstützung.\r\n\r\nMit freundlichen Grüßen\r\n{signature}".TrimEnd() + quote;
                string partSubject = total > 1 ? $"[Unterlagen {number}/{total} · {reference}] {subject}" : subject;
                return new(number, id, partSubject, body, attachments);
            }

            List<DocumentFile> selected = files.ToList();
            string firstMessageId = MimeUtils.GenerateMessageId();
            DocumentDispatchPart single = MakePart(1, 1, firstMessageId, selected);
            if (selected.Sum(file => file.Bytes) <= limit &&
                Fits(settings, plan, single, limit))
            {
                plan.Parts.Add(single);
                return plan;
            }

            // Use the largest possible part count when measuring so the final numbering can only shorten the mails.
            int offset = 0;
            while (offset < selected.Count)
            {
                int number = plan.Parts.Count + 1;
                string id = number == 1 ? firstMessageId : MimeUtils.GenerateMessageId();
                int high = 0;
                long raw = 0;
                while (offset + high < selected.Count && raw + selected[offset + high].Bytes <= limit)
                {
                    raw += selected[offset + high].Bytes;
                    high++;
                }

                int low = 1;
                int accepted = 0;
                while (low <= high)
                {
                    int count = low + (high - low) / 2;
                    DocumentDispatchPart candidate = MakePart(number, selected.Count, id, selected.GetRange(offset, count));
                    if (Fits(settings, plan, candidate, limit))
                    {
                        accepted = count;
                        low = count + 1;
                    }
                    else
                    {
                        high = count - 1;
                    }
                }
                if (accepted == 0) throw FileTooLarge(selected[offset], settings);

                plan.Parts.Add(MakePart(number, selected.Count, id, selected.GetRange(offset, accepted)));
                offset += accepted;
            }

            for (int i = 0; i < plan.Parts.Count; i++)
            {
                DocumentDispatchPart part = plan.Parts[i];
                plan.Parts[i] = MakePart(part.Number, plan.Parts.Count, part.MessageId, part.Files);
            }
            return plan;
        }

        internal static DocumentDispatchPlan PreparePostal(MailSettings settings, PostalDocumentReminder reminder)
        {
            if (!MailAddress.TryCreate(settings.CalendarExportRecipient, out MailAddress? recipient))
            {
                throw new InvalidOperationException("Trage unter Einstellungen → Mail bei „Kalenderexport an“ eine gültige Adresse ein.");
            }

            string subject = $"{PostalDocumentReminder.Title} – {reminder.PracticeName}";
            string body = $"Prüfe am {reminder.Date:dd.MM.yyyy}, ob die Unterlagen per Post verschickt wurden.\r\n\r\n" +
                "Im Anhang findest du den Kalendereintrag zum Import. Öffne die HTML-Checkliste im Browser, um die Punkte abzuhaken.\r\n\r\n" +
                reminder.ToText();
            return new(settings.EmailAddress.Trim(), recipient.Address, recipient.DisplayName, "", "", reminder,
                [new(1, MimeUtils.GenerateMessageId(), subject, body, [])]);
        }

        internal static MimeMessage CreateForSend(MailSettings settings, DocumentDispatchPlan plan, DocumentDispatchPart part)
        {
            foreach (DocumentFile file in part.Files)
            {
                file.VerifyUnchanged();
            }
            MimeMessage message = CreateMessage(settings, plan, part);
            try
            {
                if (GetWireSize(message) > SizeLimitBytes(settings))
                {
                    throw new InvalidOperationException($"„{part.Subject}“ überschreitet die eingestellte Grenze von {SizeLimitMb(settings)} MB.");
                }
                return message;
            }
            catch
            {
                message.Dispose();
                throw;
            }
        }

        private static MimeMessage CreateMessage(MailSettings settings, DocumentDispatchPlan plan, DocumentDispatchPart part)
        {
            MimeMessage message;
            if (plan.Reminder is { } reminder)
            {
                MailAddress recipient = new(plan.RecipientAddress, plan.RecipientName);
                message = AppointmentCalendarMail.CreateAllDay(settings, recipient, part.MessageId, reminder.Date,
                    part.Subject, reminder.Address, reminder.ToText(), part.Body, reminder.ToHtml());
            }
            else
            {
                message = new MailService().CreateMessage(settings, plan.RecipientName, plan.RecipientAddress,
                    part.Subject, part.Body);
                try
                {
                    Multipart body = new("mixed") { message.Body! };
                    message.Body = body;
                    foreach (DocumentFile file in part.Files)
                    {
                        ContentType type = ContentType.Parse(MimeTypes.GetMimeType(file.Name));
                        if (type.MediaType is "message" or "multipart") type = new("application", "octet-stream");
                        MimePart attachment = new(type)
                        {
                            FileName = file.Name,
                            ContentDisposition = new ContentDisposition(ContentDisposition.Attachment) { FileName = file.Name },
                            ContentTransferEncoding = ContentEncoding.Base64
                        };
                        body.Add(attachment);
                        attachment.Content = new MimeContent(File.Open(file.Path, FileMode.Open, FileAccess.Read, FileShare.Read));
                        file.VerifyUnchanged();
                    }
                    string replyId = plan.ReplyMessageId(part);
                    if (replyId.Length > 0)
                    {
                        message.InReplyTo = replyId;
                        message.References.Add(replyId);
                    }
                }
                catch
                {
                    message.Dispose();
                    throw;
                }
            }

            message.MessageId = part.MessageId;
            foreach (MimePart attachment in message.Attachments.OfType<MimePart>())
            {
                attachment.ContentTransferEncoding = ContentEncoding.Base64;
            }
            return message;
        }

        private static bool Fits(MailSettings settings, DocumentDispatchPlan plan, DocumentDispatchPart part, long limit)
        {
            using MimeMessage candidate = CreateMessage(settings, plan, part);
            return GetWireSize(candidate) <= limit;
        }

        private static long GetWireSize(MimeMessage message)
        {
            message.Prepare(EncodingConstraint.SevenBit, 78);
            using MeasuringStream stream = new();
            message.WriteTo(WireFormat, stream);
            return stream.Length;
        }

        private static FormatOptions CreateWireFormat()
        {
            FormatOptions options = FormatOptions.Default.Clone();
            options.NewLineFormat = NewLineFormat.Dos;
            options.EnsureNewLine = true;
            return options;
        }

        private static InvalidOperationException FileTooLarge(DocumentFile file, MailSettings settings) =>
            new($"„{file.Name}“ passt mit Mailtext und Anhangskodierung in keine einzelne Mail unter {SizeLimitMb(settings)} MB. " +
                "Wähle eine kleinere Datei oder passe die Grenze unter Einstellungen → Mail an.");
    }
}
