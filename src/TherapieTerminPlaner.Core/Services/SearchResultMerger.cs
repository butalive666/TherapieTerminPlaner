using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    public class SearchResultMerger
    {
        private readonly DistanceService _distanceService = new();

        public List<SearchResultCandidate> Merge(IEnumerable<SearchResultCandidate> candidates)
        {
            List<SearchResultCandidate> merged = new();

            foreach (SearchResultCandidate candidate in candidates)
            {
                Normalize(candidate);

                SearchResultCandidate? duplicate = merged.FirstOrDefault(existing => IsDuplicate(existing, candidate));

                if (duplicate == null)
                {
                    merged.Add(candidate);
                    continue;
                }

                MergeInto(duplicate, candidate);
            }

            foreach (SearchResultCandidate candidate in merged)
            {
                candidate.QualityScore = CalculateQualityScore(candidate);
                candidate.Quelle = candidate.SourcesText;
            }

            return merged
                .OrderByDescending(candidate => candidate.QualityScore)
                .ThenBy(candidate => candidate.DistanceKm ?? double.MaxValue)
                .ThenBy(candidate => candidate.Name)
                .ToList();
        }

        private bool IsDuplicate(SearchResultCandidate left, SearchResultCandidate right)
        {
            string leftName = NormalizeText(left.Name);
            string rightName = NormalizeText(right.Name);

            if (!string.IsNullOrWhiteSpace(leftName) &&
                !string.IsNullOrWhiteSpace(rightName) &&
                !AreNamesSimilar(leftName, rightName))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(left.Email) &&
                NormalizeEmail(left.Email) == NormalizeEmail(right.Email))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(left.Website) &&
                NormalizeWebsite(left.Website) == NormalizeWebsite(right.Website))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(left.Telefon) &&
                NormalizePhone(left.Telefon) == NormalizePhone(right.Telefon))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(leftName) || string.IsNullOrWhiteSpace(rightName))
            {
                return false;
            }

            if (leftName == rightName &&
                !string.IsNullOrWhiteSpace(left.PLZ) &&
                NormalizeText(left.PLZ) == NormalizeText(right.PLZ))
            {
                return true;
            }

            if (leftName == rightName &&
                NormalizeText(left.Ort) == NormalizeText(right.Ort) &&
                !string.IsNullOrWhiteSpace(left.Strasse) &&
                NormalizeText(left.Strasse) == NormalizeText(right.Strasse))
            {
                return true;
            }

            if (left.Latitude.HasValue &&
                left.Longitude.HasValue &&
                right.Latitude.HasValue &&
                right.Longitude.HasValue &&
                AreNamesSimilar(leftName, rightName))
            {
                double distanceMeters = _distanceService.CalculateDistanceKm(
                    left.Latitude.Value,
                    left.Longitude.Value,
                    right.Latitude.Value,
                    right.Longitude.Value) * 1000;

                return distanceMeters <= 80;
            }

            return false;
        }

        private void MergeInto(SearchResultCandidate target, SearchResultCandidate source)
        {
            SetIfEmpty(() => target.Name, value => target.Name = value, source.Name);
            SetIfEmpty(() => target.Typ, value => target.Typ = value, source.Typ);
            SetIfEmpty(() => target.Email, value => target.Email = value, source.Email);
            SetIfEmpty(() => target.Telefon, value => target.Telefon = value, source.Telefon);
            SetIfEmpty(() => target.Website, value => target.Website = value, source.Website);
            SetIfEmpty(() => target.Strasse, value => target.Strasse = value, source.Strasse);
            SetIfEmpty(() => target.PLZ, value => target.PLZ = value, source.PLZ);
            SetIfEmpty(() => target.Ort, value => target.Ort = value, source.Ort);
            SetIfEmpty(() => target.SourceId, value => target.SourceId = value, source.SourceId);
            SetIfEmpty(() => target.RawSourceData, value => target.RawSourceData = value, source.RawSourceData);

            if (!target.Latitude.HasValue && source.Latitude.HasValue)
            {
                target.Latitude = source.Latitude;
            }

            if (!target.Longitude.HasValue && source.Longitude.HasValue)
            {
                target.Longitude = source.Longitude;
            }

            if (!target.DistanceKm.HasValue && source.DistanceKm.HasValue)
            {
                target.DistanceKm = source.DistanceKm;
            }

            MergeList(target.Sources, source.Sources);
            MergeList(target.MatchedKeywords, source.MatchedKeywords);
            target.Notes = MergeText(target.Notes, source.Notes);
        }

        private int CalculateQualityScore(SearchResultCandidate candidate)
        {
            int score = 0;

            if (!string.IsNullOrWhiteSpace(candidate.Email)) score += 25;
            if (!string.IsNullOrWhiteSpace(candidate.Website)) score += 15;
            if (!string.IsNullOrWhiteSpace(candidate.Telefon)) score += 12;
            if (candidate.Latitude.HasValue && candidate.Longitude.HasValue) score += 12;
            if (candidate.Sources.Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1) score += 18;
            if (candidate.MatchedKeywords.Any(IsAdhdKeyword)) score += 12;
            if (candidate.MatchedKeywords.Any(IsAdultKeyword)) score += 8;
            if (string.IsNullOrWhiteSpace(candidate.Strasse) && string.IsNullOrWhiteSpace(candidate.PLZ)) score -= 10;
            if (!candidate.DistanceKm.HasValue) score -= 8;

            return Math.Max(0, score);
        }

        private void Normalize(SearchResultCandidate candidate)
        {
            candidate.Name = candidate.Name.Trim();
            candidate.Typ = candidate.Typ.Trim();
            candidate.Email = candidate.Email.Trim();
            candidate.Telefon = candidate.Telefon.Trim();
            candidate.Website = candidate.Website.Trim();
            candidate.Strasse = candidate.Strasse.Trim();
            candidate.PLZ = candidate.PLZ.Trim();
            candidate.Ort = candidate.Ort.Trim();
            candidate.Quelle = candidate.Quelle.Trim();

            if (!string.IsNullOrWhiteSpace(candidate.Quelle) &&
                !candidate.Sources.Contains(candidate.Quelle, StringComparer.OrdinalIgnoreCase))
            {
                candidate.Sources.Add(candidate.Quelle);
            }
        }

        private static void SetIfEmpty(Func<string> getTarget, Action<string> setTarget, string sourceValue)
        {
            if (!string.IsNullOrWhiteSpace(getTarget()) || string.IsNullOrWhiteSpace(sourceValue))
            {
                return;
            }

            setTarget(sourceValue.Trim());
        }

        private static void MergeList(List<string> target, IEnumerable<string> source)
        {
            foreach (string item in source.Where(item => !string.IsNullOrWhiteSpace(item)))
            {
                if (!target.Contains(item, StringComparer.OrdinalIgnoreCase))
                {
                    target.Add(item.Trim());
                }
            }
        }

        private static string MergeText(string target, string source)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return target;
            }

            if (string.IsNullOrWhiteSpace(target))
            {
                return source.Trim();
            }

            if (!target.Contains(source, StringComparison.OrdinalIgnoreCase))
            {
                return target + " | " + source.Trim();
            }

            return target;
        }

        private static bool AreNamesSimilar(string leftName, string rightName)
        {
            return leftName == rightName ||
                   leftName.Contains(rightName, StringComparison.OrdinalIgnoreCase) ||
                   rightName.Contains(leftName, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAdhdKeyword(string keyword)
        {
            return keyword.Contains("adhs", StringComparison.OrdinalIgnoreCase) ||
                   keyword.Contains("diagnostik", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAdultKeyword(string keyword)
        {
            return keyword.Contains("erwachsen", StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeEmail(string email) => (email ?? "").Trim().ToLowerInvariant();

        private static string NormalizeWebsite(string website)
        {
            string value = (website ?? "").Trim().ToLowerInvariant();
            value = value.Replace("https://", "").Replace("http://", "").Replace("www.", "");
            return value.TrimEnd('/');
        }

        private static string NormalizePhone(string phone)
        {
            return Regex.Replace(phone ?? "", @"\D", "");
        }

        private static string NormalizeText(string text)
        {
            string value = (text ?? "").Trim().ToLowerInvariant();
            return Regex.Replace(value, @"[\s\-.,/]", "");
        }
    }
}
