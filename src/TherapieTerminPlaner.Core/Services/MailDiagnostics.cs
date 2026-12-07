using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;

namespace TherapieTerminPlaner
{
    internal enum MailDebugArea { Empfang, Versand, Auswertung, Aufgaben }

    internal sealed record MailDebugEntry(DateTime Time, MailDebugArea Area, string Text)
    {
        public override string ToString() => $"{Time:HH:mm:ss.fff}  [{Area}]  {Text}";
    }

    internal static class MailDiagnostics
    {
        private const int Capacity = 600;
        private static readonly object Sync = new();
        private static readonly Queue<MailDebugEntry> Entries = new(Capacity);
        private static volatile bool _enabled;
        private static long _revision;

        public static bool IsEnabled => _enabled;

        public static void SetEnabled(bool enabled)
        {
            lock (Sync)
            {
                if (_enabled == enabled) return;
                _enabled = enabled;
                Entries.Clear();
                _revision++;
            }
        }

        public static void Write(MailDebugArea area, string text)
        {
            if (!_enabled) return;

            lock (Sync)
            {
                if (!_enabled) return;
                if (Entries.Count == Capacity) Entries.Dequeue();
                Entries.Enqueue(new(DateTime.Now, area, OneLine(text, 900)));
                _revision++;
            }
        }

        public static void Failure(MailDebugArea area, string operation, Exception error)
        {
            if (!_enabled) return;

            string detail = error switch
            {
                SmtpCommandException smtp => $"SMTP {(int)smtp.StatusCode}, {smtp.ErrorCode}",
                ImapCommandException imap => $"IMAP {imap.Response}",
                OperationCanceledException => "abgebrochen",
                _ when error.GetBaseException() is SocketException socket => $"Netzwerkfehler {socket.SocketErrorCode}",
                _ => error.GetType().Name
            };
            Write(area, $"{operation} – {detail}.");
        }

        public static MailDebugEntry[]? ReadIfChanged(ref long revision)
        {
            lock (Sync)
            {
                if (revision == _revision) return null;
                revision = _revision;
                return Entries.ToArray();
            }
        }

        public static void Clear()
        {
            lock (Sync)
            {
                Entries.Clear();
                _revision++;
            }
        }

        public static string Reference(string? messageId, string? fallback = null)
        {
            if (!_enabled) return "";

            string? value = string.IsNullOrWhiteSpace(messageId) ? fallback : messageId;
            if (string.IsNullOrWhiteSpace(value)) return "";
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(value.Trim().Trim('<', '>').ToUpperInvariant()));
            return $" [Mail {Convert.ToHexString(hash.AsSpan(0, 5))}]";
        }

        public static string OneLine(string? text, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string value = new(text.Take(maxLength).Select(c => char.IsControl(c) ? ' ' : c).ToArray());
            return text.Length > maxLength ? value.Trim() + " …" : value.Trim();
        }
    }
}
