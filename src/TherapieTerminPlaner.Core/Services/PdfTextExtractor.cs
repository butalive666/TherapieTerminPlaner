using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    public static class PdfTextExtractor
    {
        public static string ExtractText(string filePath)
        {
            byte[] bytes = File.ReadAllBytes(filePath);
            return ExtractText(bytes);
        }

        public static string ExtractText(byte[] bytes)
        {
            if (bytes.Length == 0)
            {
                return "";
            }

            List<string> chunks = new();
            string pdfText = Encoding.Latin1.GetString(bytes);

            foreach (string streamText in EnumerateDecodedStreams(pdfText, bytes))
            {
                string extracted = ExtractTextOperators(streamText);

                if (!string.IsNullOrWhiteSpace(extracted))
                {
                    chunks.Add(extracted);
                }
            }

            string fallback = ExtractTextOperators(pdfText);
            if (!string.IsNullOrWhiteSpace(fallback))
            {
                chunks.Add(fallback);
            }

            return NormalizeExtractedText(string.Join(Environment.NewLine, chunks));
        }

        private static IEnumerable<string> EnumerateDecodedStreams(string pdfText, byte[] bytes)
        {
            foreach (Match match in Regex.Matches(pdfText, @"<<(?'dict'.*?)>>\s*stream\r?\n(?'body'.*?)\r?\nendstream", RegexOptions.Singleline))
            {
                string dictionary = match.Groups["dict"].Value;
                string bodyText = match.Groups["body"].Value;

                if (!dictionary.Contains("FlateDecode", StringComparison.OrdinalIgnoreCase))
                {
                    yield return bodyText;
                    continue;
                }

                int bodyStart = Encoding.Latin1.GetByteCount(pdfText[..match.Groups["body"].Index]);
                int bodyLength = Encoding.Latin1.GetByteCount(bodyText);

                if (bodyStart < 0 || bodyLength <= 0 || bodyStart + bodyLength > bytes.Length)
                {
                    continue;
                }

                byte[] streamBytes = bytes.Skip(bodyStart).Take(bodyLength).ToArray();
                string decoded = TryInflate(streamBytes);

                if (!string.IsNullOrWhiteSpace(decoded))
                {
                    yield return decoded;
                }
            }
        }

        private static string TryInflate(byte[] bytes)
        {
            string decoded = TryInflateWith(stream => new ZLibStream(stream, CompressionMode.Decompress), bytes);
            if (!string.IsNullOrWhiteSpace(decoded))
            {
                return decoded;
            }

            return TryInflateWith(stream => new DeflateStream(stream, CompressionMode.Decompress), bytes);
        }

        private static string TryInflateWith(Func<Stream, Stream> factory, byte[] bytes)
        {
            try
            {
                using MemoryStream input = new(bytes);
                using Stream inflater = factory(input);
                using MemoryStream output = new();
                inflater.CopyTo(output);
                return Encoding.Latin1.GetString(output.ToArray());
            }
            catch
            {
                return "";
            }
        }

        private static string ExtractTextOperators(string content)
        {
            List<string> values = new();

            foreach (Match match in Regex.Matches(content, @"\[(?'array'.*?)\]\s*TJ", RegexOptions.Singleline))
            {
                foreach (Match stringMatch in Regex.Matches(match.Groups["array"].Value, @"\((?'literal'(?:\\.|[^\\)])*)\)|<(?'hex'[0-9A-Fa-f\s]+)>", RegexOptions.Singleline))
                {
                    values.Add(DecodePdfStringMatch(stringMatch));
                }

                values.Add(Environment.NewLine);
            }

            foreach (Match match in Regex.Matches(content, @"\((?'literal'(?:\\.|[^\\)])*)\)\s*(?:Tj|'|"")", RegexOptions.Singleline))
            {
                values.Add(DecodeLiteralString(match.Groups["literal"].Value));
                values.Add(Environment.NewLine);
            }

            return string.Join(" ", values.Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        private static string DecodePdfStringMatch(Match match)
        {
            if (match.Groups["literal"].Success)
            {
                return DecodeLiteralString(match.Groups["literal"].Value);
            }

            if (match.Groups["hex"].Success)
            {
                return DecodeHexString(match.Groups["hex"].Value);
            }

            return "";
        }

        private static string DecodeLiteralString(string value)
        {
            StringBuilder builder = new();

            for (int i = 0; i < value.Length; i++)
            {
                char current = value[i];

                if (current != '\\' || i == value.Length - 1)
                {
                    builder.Append(current);
                    continue;
                }

                char next = value[++i];
                switch (next)
                {
                    case 'n':
                        builder.Append('\n');
                        break;
                    case 'r':
                        builder.Append('\r');
                        break;
                    case 't':
                        builder.Append('\t');
                        break;
                    case 'b':
                        builder.Append('\b');
                        break;
                    case 'f':
                        builder.Append('\f');
                        break;
                    case '(':
                    case ')':
                    case '\\':
                        builder.Append(next);
                        break;
                    default:
                        if (next >= '0' && next <= '7')
                        {
                            string octal = next.ToString();
                            while (i + 1 < value.Length && octal.Length < 3 && value[i + 1] >= '0' && value[i + 1] <= '7')
                            {
                                octal += value[++i];
                            }

                            builder.Append((char)Convert.ToInt32(octal, 8));
                        }
                        else
                        {
                            builder.Append(next);
                        }

                        break;
                }
            }

            return builder.ToString();
        }

        private static string DecodeHexString(string value)
        {
            string hex = Regex.Replace(value, @"\s+", "");

            if (hex.Length == 0)
            {
                return "";
            }

            if (hex.Length % 2 == 1)
            {
                hex += "0";
            }

            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            }

            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            }

            return Encoding.Latin1.GetString(bytes);
        }

        private static string NormalizeExtractedText(string value)
        {
            string withoutControlChars = Regex.Replace(value ?? "", @"[\u0000-\u0008\u000B\u000C\u000E-\u001F]", " ");
            return Regex.Replace(withoutControlChars, @"[ \t]+", " ").Trim();
        }
    }
}
