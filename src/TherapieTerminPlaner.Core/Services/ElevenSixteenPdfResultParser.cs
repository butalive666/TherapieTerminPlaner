using System.Globalization;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    public class ElevenSixteenPdfResultParser
    {
        public async Task<List<SearchResultCandidate>> ParseFilesAsync(
            IEnumerable<string> pdfFilePaths,
            OnlineSearchRequest request,
            CancellationToken cancellationToken = default)
        {
            List<SearchResultCandidate> candidates = new();

            foreach (string filePath in pdfFilePaths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                {
                    continue;
                }

                string text = await Task.Run(() => PdfTextExtractor.ExtractText(filePath), cancellationToken);
                candidates.AddRange(ParseText(text, request, filePath));
            }

            return candidates;
        }

        public List<SearchResultCandidate> ParseText(string pdfText, OnlineSearchRequest request, string sourceFilePath = "")
        {
            List<SearchResultCandidate> candidates = new();
            string normalizedText = Regex.Replace(pdfText ?? "", @"[ \t]+", " ");
            MatchCollection addresses = Regex.Matches(
                normalizedText,
                @"(?<street>[A-ZÄÖÜa-zäöüß0-9 .'\-]+?\s+\d+[a-zA-Z]?)\s+(?<plz>\d{5})\s+(?<ort>[A-ZÄÖÜa-zäöüß .'\-]+)",
                RegexOptions.Multiline);

            if (addresses.Count == 0)
            {
                return ParseVisibleTextFallback(normalizedText, request, sourceFilePath);
            }

            for (int i = 0; i < addresses.Count; i++)
            {
                Match address = addresses[i];
                int start = i == 0 ? Math.Max(0, address.Index - 500) : addresses[i - 1].Index + addresses[i - 1].Length;
                int end = i + 1 < addresses.Count ? addresses[i + 1].Index : Math.Min(normalizedText.Length, address.Index + 900);

                if (end <= start)
                {
                    continue;
                }

                string block = NormalizeWhitespace(normalizedText[start..end]);
                Match email = Regex.Match(block, @"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase);
                Match phone = Regex.Match(block, @"(?:Tel\.?|Telefon|Telefonnummer)\s*[: ]\s*(?<phone>[+()0-9 /.\-]{6,})", RegexOptions.IgnoreCase);
                Match website = Regex.Match(block, @"https?://[^\s;]+|www\.[^\s;]+", RegexOptions.IgnoreCase);

                SearchResultCandidate candidate = new()
                {
                    Name = ExtractPdfCandidateName(block, address.Index - start),
                    Typ = FindSpecialtyInText(block, request),
                    Email = email.Success ? email.Value : "",
                    Telefon = phone.Success ? phone.Groups["phone"].Value.Trim() : "",
                    Website = website.Success ? website.Value : "",
                    Strasse = address.Groups["street"].Value.Trim(),
                    PLZ = address.Groups["plz"].Value.Trim(),
                    Ort = address.Groups["ort"].Value.Trim(),
                    Quelle = "116117",
                    SourceId = "116117-pdf-" + NormalizeWhitespace($"{address.Groups["street"].Value}|{address.Groups["plz"].Value}|{address.Groups["ort"].Value}|{email.Value}|{phone.Value}"),
                    RawSourceData = block,
                    Notes = BuildSourceNote(sourceFilePath)
                };

                candidate.Sources.Add("116117");
                candidate.MatchedKeywords.AddRange(FindMatchedTerms(block, request));

                if (!string.IsNullOrWhiteSpace(candidate.Name) ||
                    !string.IsNullOrWhiteSpace(candidate.Strasse))
                {
                    candidates.Add(candidate);
                }
            }

            return candidates;
        }

        private static List<SearchResultCandidate> ParseVisibleTextFallback(
            string pageText,
            OnlineSearchRequest request,
            string sourceFilePath)
        {
            List<SearchResultCandidate> candidates = new();

            foreach (string block in pageText.Split("---TREFFER---", StringSplitOptions.RemoveEmptyEntries))
            {
                string text = NormalizeWhitespace(block);

                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                Match address = Regex.Match(text, @"(?<street>[A-ZÄÖÜa-zäöüß0-9 .'\-]+?\s+\d+[a-zA-Z]?)\s+(?<plz>\d{5})\s+(?<ort>[A-ZÄÖÜa-zäöüß .'\-]+)");
                Match email = Regex.Match(text, @"[A-Z0-9._%+\-]+@[A-Z0-9.\-]+\.[A-Z]{2,}", RegexOptions.IgnoreCase);
                Match phone = Regex.Match(text, @"(?:Tel\.?|Telefon)\s*[: ]\s*(?<phone>[+()0-9 /.\-]{6,})", RegexOptions.IgnoreCase);

                int addressIndex = address.Success ? address.Index : Math.Min(90, text.Length);
                string name = text[..Math.Max(0, addressIndex)].Trim();

                if (name.Length > 120)
                {
                    name = name[..120].Trim();
                }

                SearchResultCandidate candidate = new()
                {
                    Name = name,
                    Typ = FindSpecialtyInText(text, request),
                    Email = email.Success ? email.Value : "",
                    Telefon = phone.Success ? phone.Groups["phone"].Value.Trim() : "",
                    Strasse = address.Success ? address.Groups["street"].Value.Trim() : "",
                    PLZ = address.Success ? address.Groups["plz"].Value.Trim() : "",
                    Ort = address.Success ? address.Groups["ort"].Value.Trim() : "",
                    Quelle = "116117",
                    SourceId = "116117-pdf-" + text.GetHashCode().ToString(CultureInfo.InvariantCulture),
                    RawSourceData = text,
                    Notes = BuildSourceNote(sourceFilePath)
                };

                candidate.Sources.Add("116117");
                candidate.MatchedKeywords.AddRange(FindMatchedTerms(text, request));

                if (!string.IsNullOrWhiteSpace(candidate.Name))
                {
                    candidates.Add(candidate);
                }
            }

            return candidates;
        }

        private static string ExtractPdfCandidateName(string block, int addressIndex)
        {
            string beforeAddress = addressIndex > 0 && addressIndex <= block.Length
                ? block[..addressIndex]
                : block;

            beforeAddress = Regex.Replace(beforeAddress, @"\b(Tel\.?|Telefon|E-Mail|Email|Fax|Web|Homepage)\b.*$", "", RegexOptions.IgnoreCase).Trim();
            string[] separators = { " Ärzt", " Psych", " Neurolog", " Fach", " Sprech", " Termin" };

            foreach (string separator in separators)
            {
                int index = beforeAddress.IndexOf(separator, StringComparison.OrdinalIgnoreCase);
                if (index > 15)
                {
                    beforeAddress = beforeAddress[..index].Trim();
                    break;
                }
            }

            if (beforeAddress.Length > 160)
            {
                beforeAddress = beforeAddress[^160..].Trim();
            }

            Match titleMatch = Regex.Match(
                beforeAddress,
                @"((?:Praxis|MVZ|Ambulanz|Institutsambulanz|Dr\.|Prof\.|Dipl\.)[A-ZÄÖÜa-zäöüß0-9 .,'\-]+)$",
                RegexOptions.IgnoreCase);

            string name = titleMatch.Success ? titleMatch.Groups[1].Value : beforeAddress;
            return NormalizeWhitespace(name);
        }

        private static IEnumerable<string> FindMatchedTerms(string raw, OnlineSearchRequest request)
        {
            foreach (string term in request.SpecialtySearchTerms)
            {
                if (!string.IsNullOrWhiteSpace(term) &&
                    raw.Contains(term, StringComparison.OrdinalIgnoreCase))
                {
                    yield return term;
                }
            }
        }

        private static string FindSpecialtyInText(string text, OnlineSearchRequest request)
        {
            return request.SpecialtySearchTerms.FirstOrDefault(term =>
                text.Contains(term, StringComparison.OrdinalIgnoreCase)) ?? "";
        }

        private static string BuildSourceNote(string sourceFilePath)
        {
            return string.IsNullOrWhiteSpace(sourceFilePath)
                ? "Aus 116117-PDF gelesen."
                : "Aus 116117-PDF gelesen: " + Path.GetFileName(sourceFilePath);
        }

        private static string NormalizeWhitespace(string value)
        {
            return Regex.Replace(value ?? "", @"\s+", " ").Trim();
        }
    }
}
