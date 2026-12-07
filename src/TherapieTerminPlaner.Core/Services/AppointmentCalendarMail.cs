using System.Globalization;
using System.Net.Mail;
using System.Text;
using MimeKit;

namespace TherapieTerminPlaner
{
    internal static class AppointmentCalendarMail
    {
        internal static MimeMessage Create(
            MailSettings settings, MailAddress recipient, string uid, DateTime appointment, int durationMinutes,
            string practiceName, string location)
        {
            DateTime start = appointment.ToUniversalTime();
            string title = $"Termin – {practiceName}";
            string[] lines =
            [
                "BEGIN:VCALENDAR",
                "VERSION:2.0",
                "PRODID:-//TherapieTerminPlaner//Kalenderexport//DE",
                "BEGIN:VEVENT",
                "UID:" + Escape(uid),
                "DTSTAMP:" + FormatUtc(DateTime.UtcNow),
                "DTSTART:" + FormatUtc(start),
                "DTEND:" + FormatUtc(start.AddMinutes(durationMinutes)),
                "SUMMARY:" + Escape(title),
                "LOCATION:" + Escape(location),
                "END:VEVENT",
                "END:VCALENDAR"
            ];
            return CreateWithCalendar(settings, recipient, title, "Im Anhang findest du den Kalendereintrag zum Import.",
                "Termin.ics", lines);
        }

        internal static MimeMessage CreateAllDay(MailSettings settings, MailAddress recipient, string uid, DateTime date,
            string title, string location, string description, string text, string checklistHtml)
        {
            string[] lines =
            [
                "BEGIN:VCALENDAR",
                "VERSION:2.0",
                "PRODID:-//TherapieTerminPlaner//Kalenderexport//DE",
                "BEGIN:VEVENT",
                "UID:" + Escape(uid),
                "DTSTAMP:" + FormatUtc(DateTime.UtcNow),
                "DTSTART;VALUE=DATE:" + date.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                "DTEND;VALUE=DATE:" + date.AddDays(1).ToString("yyyyMMdd", CultureInfo.InvariantCulture),
                "SUMMARY:" + Escape(title),
                "LOCATION:" + Escape(location),
                "DESCRIPTION:" + Escape(description),
                "BEGIN:VALARM",
                "ACTION:DISPLAY",
                "TRIGGER:PT0S",
                "DESCRIPTION:" + Escape(title),
                "END:VALARM",
                "END:VEVENT",
                "END:VCALENDAR"
            ];
            return CreateWithCalendar(settings, recipient, title, text, "Postversand.ics", lines, checklistHtml);
        }

        private static MimeMessage CreateWithCalendar(MailSettings settings, MailAddress recipient, string title,
            string text, string fileName, string[] lines, string? checklistHtml = null)
        {
            byte[] attachment = Encoding.UTF8.GetBytes(string.Concat(lines.Select(FoldLine)));
            MimeMessage message = new MailService().CreateMessage(settings, recipient.DisplayName, recipient.Address, title, text);
            BodyBuilder body = new() { TextBody = text };
            ContentType contentType = new("text", "calendar") { Charset = "utf-8" };
            body.Attachments.Add(fileName, attachment, contentType);
            if (checklistHtml != null)
            {
                body.Attachments.Add("Postversand-Checkliste.html", Encoding.UTF8.GetBytes(checklistHtml),
                    new ContentType("text", "html") { Charset = "utf-8" });
            }
            message.Body = body.ToMessageBody();
            return message;
        }

        private static string FormatUtc(DateTime value) =>
            value.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

        private static string Escape(string value) => value.Replace("\\", "\\\\")
            .ReplaceLineEndings("\n").Replace("\n", "\\n").Replace(";", "\\;").Replace(",", "\\,");

        private static string FoldLine(string line)
        {
            StringBuilder result = new();
            int bytes = 0;
            foreach (Rune character in line.EnumerateRunes())
            {
                if (bytes + character.Utf8SequenceLength > 75)
                {
                    result.Append("\r\n ");
                    bytes = 1;
                }

                result.Append(character.ToString());
                bytes += character.Utf8SequenceLength;
            }

            return result.Append("\r\n").ToString();
        }
    }
}
