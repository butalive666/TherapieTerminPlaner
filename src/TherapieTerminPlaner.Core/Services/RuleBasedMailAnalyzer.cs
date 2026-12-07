using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace TherapieTerminPlaner
{
    public enum MailAnalysisCategory
    {
        Unklar,
        Absage,
        Warteliste,
        Terminangebot,
        Unterlagen_erforderlich,
        Eingangsbestaetigung,
        Rueckfrage,
        Unzustellbar,
        Ungeeignet,
        Telefonische_Kontaktaufnahme
    }

    public class MailAnalysisResult
    {
        public MailInboxMessage Mail { get; set; } = new();

        public PracticeEntry? Practice { get; set; }

        // Hauptkategorie bleibt aus Kompatibilitätsgründen erhalten.
        public MailAnalysisCategory Category { get; set; } = MailAnalysisCategory.Unklar;

        // Confidence bezieht sich auf die Hauptkategorie.
        public int Confidence { get; set; }

        // True, wenn die erkannte Kategorie automatisch auf Praxisdaten angewendet wurde.
        public bool IsSafeForAutomaticApply { get; set; }

        public string Reason { get; set; } = "";

        // Kompakte Textdarstellung der wichtigsten Treffer für bestehende Anzeigen.
        public string MatchedText { get; set; } = "";

        // Alle erkannten Kategorien mit Punktzahl und Treffern.
        public List<MailAnalysisCategoryResult> CategoryResults { get; set; } = new();

        // Alle einzelnen Keyword-Treffer.
        public List<MailAnalysisKeywordHit> KeywordHits { get; set; } = new();

        // Gefundene Hinweise auf Sprechzeiten, Telefonzeiten oder Erreichbarkeit.
        public List<string> DetectedOfficeHours { get; set; } = new();

        // True, wenn mehrere Kategorien stark genug und nah beieinander liegen.
        public bool IsAmbiguous { get; set; }

        public List<MailActionFinding> Actions { get; set; } = new();

        public List<string> AssignedTasks { get; } = new();
    }

    public class MailAnalysisCategoryResult
    {
        public MailAnalysisCategory Category { get; set; } = MailAnalysisCategory.Unklar;

        public int Score { get; set; }

        public int Confidence { get; set; }

        public List<string> MatchedKeywords { get; set; } = new();

        public string Summary { get; set; } = "";
    }

    public class MailAnalysisKeywordHit
    {
        public string Keyword { get; set; } = "";

        public MailAnalysisCategory Category { get; set; } = MailAnalysisCategory.Unklar;

        public int Weight { get; set; }

        public string Comment { get; set; } = "";
    }

    public class RuleBasedMailAnalyzer
    {
        private readonly MailAnalysisRuleSet _rules;

        public RuleBasedMailAnalyzer()
            : this(null)
        {
        }

        public RuleBasedMailAnalyzer(string? rulesFilePath)
        {
            _rules = LoadRules(rulesFilePath);
        }

        public MailAnalysisResult Analyze(MailInboxMessage mail, PracticeEntry? practice)
        {
            string originalText = BuildSearchText(mail);
            string normalizedText = NormalizeSearchText(originalText);

            MailAnalysisResult result = new()
            {
                Mail = mail,
                Practice = practice,
                Category = MailAnalysisCategory.Unklar,
                Confidence = 0,
                IsSafeForAutomaticApply = false,
                Reason = "Keine eindeutige Regel erkannt.",
                MatchedText = ""
            };

            result.Actions = MailActionRecognition.FindActions(originalText, mail, _rules);
            result.DetectedOfficeHours = DetectOfficeHours(originalText);

            if (string.IsNullOrWhiteSpace(normalizedText))
            {
                result.Reason = "Die Mail enthält keinen auswertbaren Text.";
                return result;
            }

            Dictionary<MailAnalysisCategory, CategoryScore> scoreByCategory = new();

            foreach (MailAnalysisKeywordRule rule in _rules.Rules)
            {
                string normalizedKeyword = NormalizeSearchText(rule.Keyword);

                if (string.IsNullOrWhiteSpace(normalizedKeyword))
                {
                    continue;
                }

                if (!normalizedText.Contains(normalizedKeyword))
                {
                    continue;
                }

                foreach (MailAnalysisRuleMatch match in rule.Matches)
                {
                    if (match.Category == MailAnalysisCategory.Unklar)
                    {
                        continue;
                    }

                    if (!scoreByCategory.TryGetValue(match.Category, out CategoryScore? categoryScore))
                    {
                        categoryScore = new CategoryScore
                        {
                            Category = match.Category
                        };

                        scoreByCategory[match.Category] = categoryScore;
                    }

                    categoryScore.Score += match.Weight;
                    categoryScore.StrongestSingleMatch = Math.Max(categoryScore.StrongestSingleMatch, match.Weight);
                    categoryScore.MatchedKeywords.Add(rule.Keyword);

                    result.KeywordHits.Add(new MailAnalysisKeywordHit
                    {
                        Keyword = rule.Keyword,
                        Category = match.Category,
                        Weight = match.Weight,
                        Comment = rule.Comment
                    });
                }
            }

            List<CategoryScore> allScores = scoreByCategory.Values
                .OrderByDescending(score => score.Score)
                .ThenByDescending(score => score.StrongestSingleMatch)
                .ToList();


            result.CategoryResults = allScores
                .Where(score => score.Score >= _rules.MinimumScoreForReportedCategory)
                .Select(score => new MailAnalysisCategoryResult
                {
                    Category = score.Category,
                    Score = score.Score,
                    Confidence = CalculateCategoryConfidence(score, allScores),
                    MatchedKeywords = score.MatchedKeywords.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                    Summary = BuildCategorySummary(score)
                })
                .ToList();

            if (allScores.Count == 0)
            {
                result.Reason = "Es wurden keine passenden Schlüsselwörter gefunden.";
                result.MatchedText = "";
                return result;
            }

            CategoryScore bestScore = allScores[0];

            if (bestScore.Score < _rules.MinimumScoreForPrimaryCategory)
            {
                result.Reason =
                    $"Es wurden Hinweise gefunden, aber die Punktzahl ist zu niedrig. " +
                    $"Bester Treffer: {bestScore.Category} mit {bestScore.Score} Punkt(en).";

                result.MatchedText = BuildMatchedTextForScores(allScores);
                return result;
            }

            CategoryScore? secondBestScore = allScores
                .Skip(1)
                .FirstOrDefault(score => score.Score >= _rules.MinimumScoreForReportedCategory);

            result.Category = bestScore.Category;
            result.Confidence = CalculateMainConfidence(bestScore, secondBestScore);
            result.IsAmbiguous = secondBestScore != null &&
                                 bestScore.Score - secondBestScore.Score < _rules.MinimumDistanceForClearPrimary;

            if (result.IsAmbiguous && secondBestScore != null)
            {
                result.Reason =
                    $"Mehrere starke Hinweise erkannt. Haupttreffer: {bestScore.Category} mit {bestScore.Score} Punkt(en). " +
                    $"Weiterer Treffer: {secondBestScore.Category} mit {secondBestScore.Score} Punkt(en).";
            }
            else
            {
                result.Reason =
                    $"Hauptkategorie {bestScore.Category} erkannt. Punktzahl: {bestScore.Score}.";
            }

            if (result.DetectedOfficeHours.Count > 0)
            {
                result.Reason += $" Zusätzlich wurden {result.DetectedOfficeHours.Count} Hinweis(e) auf Sprechzeiten oder Erreichbarkeit gefunden.";
            }

            result.MatchedText = BuildMatchedTextForScores(allScores);

            return result;
        }

        private string BuildSearchText(MailInboxMessage mail)
        {
            return MailActionRecognition.GetCurrentMessage(mail);
        }

        private string NormalizeSearchText(string text)
        {
            string value = (text ?? "").ToLowerInvariant();

            value = value.Replace("ä", "ae");
            value = value.Replace("ö", "oe");
            value = value.Replace("ü", "ue");
            value = value.Replace("ß", "ss");

            value = value.Replace("e-mail", "email");
            value = value.Replace("e mail", "email");

            value = Regex.Replace(value, @"\s+", " ");

            return value.Trim();
        }

        private List<string> DetectOfficeHours(string originalText)
        {
            List<string> hints = new();

            if (string.IsNullOrWhiteSpace(originalText))
            {
                return hints;
            }

            string[] lines = Regex.Split(originalText, @"\r?\n");

            foreach (string line in lines)
            {
                string trimmedLine = line.Trim();

                if (string.IsNullOrWhiteSpace(trimmedLine))
                {
                    continue;
                }

                string normalizedLine = NormalizeSearchText(trimmedLine);

                bool hasOfficeHoursKeyword = _rules.OfficeHoursKeywords
                    .Select(NormalizeSearchText)
                    .Any(keyword => !string.IsNullOrWhiteSpace(keyword) &&
                                    normalizedLine.Contains(keyword));

                if (hasOfficeHoursKeyword || LooksLikeOfficeHoursLine(normalizedLine))
                {
                    hints.Add(trimmedLine);
                }
            }

            return hints
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(_rules.MaximumOfficeHoursHints)
                .ToList();
        }

        private bool LooksLikeOfficeHoursLine(string normalizedLine)
        {
            if (string.IsNullOrWhiteSpace(normalizedLine))
            {
                return false;
            }

            bool containsDay =
                normalizedLine.Contains("montag") ||
                normalizedLine.Contains("dienstag") ||
                normalizedLine.Contains("mittwoch") ||
                normalizedLine.Contains("donnerstag") ||
                normalizedLine.Contains("freitag") ||
                normalizedLine.Contains("samstag") ||
                normalizedLine.Contains("sonntag") ||
                normalizedLine.Contains("mo-fr") ||
                normalizedLine.Contains("mo bis fr") ||
                normalizedLine.Contains("mo. bis fr.") ||
                normalizedLine.Contains("werktag");

            bool containsTime =
                Regex.IsMatch(normalizedLine, @"\b\d{1,2}[:.]\d{2}\b") ||
                Regex.IsMatch(normalizedLine, @"\b\d{1,2}\s*(uhr|bis|-|–)\s*\d{1,2}\b");

            return containsDay && containsTime;
        }

        private int CalculateMainConfidence(CategoryScore bestScore, CategoryScore? secondBestScore)
        {
            int secondScore = secondBestScore?.Score ?? 0;
            int distance = Math.Max(0, bestScore.Score - secondScore);

            int confidence = 45 + bestScore.Score * 3 + distance * 2;

            if (secondBestScore != null &&
                bestScore.Score - secondBestScore.Score < _rules.MinimumDistanceForClearPrimary)
            {
                confidence -= 15;
            }

            return Clamp(confidence, 0, 95);
        }

        private int CalculateCategoryConfidence(CategoryScore score, List<CategoryScore> allScores)
        {
            int bestScore = allScores.Count == 0 ? 0 : allScores[0].Score;
            int distanceToBest = Math.Max(0, bestScore - score.Score);

            int confidence = 40 + score.Score * 3 - distanceToBest * 2;

            return Clamp(confidence, 0, 95);
        }

        private int Clamp(int value, int minimum, int maximum)
        {
            if (value < minimum)
            {
                return minimum;
            }

            if (value > maximum)
            {
                return maximum;
            }

            return value;
        }

        private string BuildCategorySummary(CategoryScore score)
        {
            List<string> distinctKeywords = score.MatchedKeywords
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (distinctKeywords.Count == 0)
            {
                return $"{score.Category}: {score.Score} Punkt(e)";
            }

            return $"{score.Category}: {score.Score} Punkt(e), Treffer: {string.Join(", ", distinctKeywords)}";
        }

        private string BuildMatchedTextForScores(List<CategoryScore> scores)
        {
            List<string> parts = new();

            foreach (CategoryScore score in scores.Where(score => score.Score > 0))
            {
                List<string> distinctKeywords = score.MatchedKeywords
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                string keywords = distinctKeywords.Count == 0
                    ? "keine Treffer"
                    : string.Join(", ", distinctKeywords);

                parts.Add($"{score.Category}: {score.Score} Punkte ({keywords})");
            }

            return string.Join(" | ", parts);
        }

        private MailAnalysisRuleSet LoadRules(string? rulesFilePath)
        {
            string filePath = string.IsNullOrWhiteSpace(rulesFilePath)
                ? GetDefaultRulesFilePath()
                : rulesFilePath;

            try
            {
                if (!File.Exists(filePath))
                {
                    MailAnalysisRuleSet defaultRules = CreateDefaultRuleSet();
                    MailActionRecognition.UseBundledActionsIfMissing(defaultRules, filePath, CreateJsonOptions());
                    SaveRules(filePath, defaultRules);
                    LogRuleSet("Standardregeln angelegt", defaultRules);
                    return defaultRules;
                }

                string json = File.ReadAllText(filePath);

                MailAnalysisRuleSet? loadedRules = JsonSerializer.Deserialize<MailAnalysisRuleSet>(
                    json,
                    CreateJsonOptions()
                );

                if (loadedRules == null || loadedRules.Rules.Count == 0)
                {
                    loadedRules = CreateDefaultRuleSet();
                    MailDiagnostics.Write(MailDebugArea.Auswertung, "Regeldatei ohne Schlüsselwortregeln, Standardregeln für Schlüsselwörter verwendet.");
                }

                bool actionsMissing = loadedRules.ActionRules == null;
                MailActionRecognition.UseBundledActionsIfMissing(loadedRules, filePath, CreateJsonOptions());
                string source = actionsMissing && loadedRules.ActionRules != null
                    ? "Regelsatz geladen, Kernaussagen aus der mitgelieferten Regeldatei ergänzt"
                    : "Regelsatz geladen";
                LogRuleSet(source, loadedRules);
                return loadedRules;
            }
            catch (Exception loadError)
            {
                MailDiagnostics.Failure(MailDebugArea.Auswertung, "Regeldatei konnte nicht geladen werden", loadError);
                MailAnalysisRuleSet fallback = CreateDefaultRuleSet();
                try { MailActionRecognition.UseBundledActionsIfMissing(fallback, filePath, CreateJsonOptions()); }
                catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException) { }
                LogRuleSet("Standardregeln verwendet", fallback);
                return fallback;
            }
        }

        private static void LogRuleSet(string source, MailAnalysisRuleSet rules)
        {
            MailDiagnostics.Write(MailDebugArea.Auswertung,
                $"{source} – {rules.Rules.Count} Schlüsselwortregeln, {rules.ActionRules?.Count ?? 0} Regeln für Kernaussagen.");
        }

        private void SaveRules(string filePath, MailAnalysisRuleSet rules)
        {
            string? folderPath = Path.GetDirectoryName(filePath);

            if (!string.IsNullOrWhiteSpace(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            string json = JsonSerializer.Serialize(rules, CreateJsonOptions());

            File.WriteAllText(filePath, json);
        }

        private JsonSerializerOptions CreateJsonOptions()
        {
            JsonSerializerOptions options = new()
            {
                WriteIndented = true,
                PropertyNameCaseInsensitive = true
            };

            options.Converters.Add(new JsonStringEnumConverter());

            return options;
        }

        private string GetDefaultRulesFilePath()
        {
            return AppPaths.MailAnalysisRulesFilePath;
        }

        private MailAnalysisRuleSet CreateDefaultRuleSet()
        {
            return new MailAnalysisRuleSet
            {
                MinimumScoreForPrimaryCategory = 6,
                MinimumScoreForReportedCategory = 4,
                MinimumDistanceForClearPrimary = 3,
                MaximumOfficeHoursHints = 5,
                OfficeHoursKeywords = new List<string>
                {
                    "sprechzeiten",
                    "telefonzeiten",
                    "erreichbar von",
                    "erreichbar zwischen",
                    "telefonisch erreichbar",
                    "öffnungszeiten",
                    "praxiszeiten",
                    "mo-fr",
                    "montag bis freitag",
                    "uhr"
                },
                Rules = new List<MailAnalysisKeywordRule>
                {
                    Rule("undelivered mail", "Mailserver-Bounce", (MailAnalysisCategory.Unzustellbar, 10)),
                    Rule("delivery status notification", "Mailserver-Bounce", (MailAnalysisCategory.Unzustellbar, 10)),
                    Rule("mail delivery failed", "Mailserver-Bounce", (MailAnalysisCategory.Unzustellbar, 10)),
                    Rule("unzustellbar", "Mail konnte nicht zugestellt werden", (MailAnalysisCategory.Unzustellbar, 10)),
                    Rule("zustellung fehlgeschlagen", "Mail konnte nicht zugestellt werden", (MailAnalysisCategory.Unzustellbar, 10)),
                    Rule("adresse wurde nicht gefunden", "Empfängeradresse existiert nicht", (MailAnalysisCategory.Unzustellbar, 9)),
                    Rule("recipient address rejected", "Empfängeradresse wurde abgelehnt", (MailAnalysisCategory.Unzustellbar, 9)),
                    Rule("unknown user", "Empfänger existiert nicht", (MailAnalysisCategory.Unzustellbar, 9)),
                    Rule("postfach nicht gefunden", "Postfach existiert nicht", (MailAnalysisCategory.Unzustellbar, 9)),

                    Rule("keine freien kapazitäten", "Klare Absage wegen fehlender Kapazität", (MailAnalysisCategory.Absage, 10)),
                    Rule("keine kapazitäten", "Absage wegen fehlender Kapazität", (MailAnalysisCategory.Absage, 9)),
                    Rule("keine behandlungskapazitäten", "Absage wegen fehlender Behandlungskapazität", (MailAnalysisCategory.Absage, 9)),
                    Rule("vollständig ausgeschöpft", "Kapazitäten sind ausgeschöpft", (MailAnalysisCategory.Absage, 8)),
                    Rule("vollständig vergeben", "Termine oder Plätze sind vergeben", (MailAnalysisCategory.Absage, 8)),
                    Rule("vollständig ausgelastet", "Praxis ist ausgelastet", (MailAnalysisCategory.Absage, 8)),
                    Rule("nehmen keine neuen patient", "Keine Neuaufnahme", (MailAnalysisCategory.Absage, 10)),
                    Rule("keine neuen patient", "Keine Neuaufnahme", (MailAnalysisCategory.Absage, 9)),
                    Rule("keine neuaufnahme", "Keine Neuaufnahme möglich", (MailAnalysisCategory.Absage, 9)),
                    Rule("keine neuen anfragen", "Keine neuen Anfragen werden angenommen", (MailAnalysisCategory.Absage, 8)),
                    Rule("keine termine frei", "Keine Termine verfügbar", (MailAnalysisCategory.Absage, 9)),
                    Rule("keinen termin anbieten", "Kein Terminangebot möglich", (MailAnalysisCategory.Absage, 9)),
                    Rule("keinen termin vergeben", "Keine Terminvergabe möglich", (MailAnalysisCategory.Absage, 9)),
                    Rule("leider absagen", "Direkte Absage", (MailAnalysisCategory.Absage, 8)),
                    Rule("müssen ihnen leider absagen", "Direkte Absage", (MailAnalysisCategory.Absage, 9)),
                    Rule("wir können sie nicht aufnehmen", "Aufnahme nicht möglich", (MailAnalysisCategory.Absage, 10)),
                    Rule("aufnahme ist nicht möglich", "Aufnahme nicht möglich", (MailAnalysisCategory.Absage, 9)),
                    Rule("aufnahmestopp", "Aufnahmestopp", (MailAnalysisCategory.Absage, 9)),
                    Rule("derzeit keine aufnahme", "Keine Aufnahme möglich", (MailAnalysisCategory.Absage, 9)),
                    Rule("behandlungsplätze bereits langfristig belegt", "Behandlungsplätze belegt", (MailAnalysisCategory.Absage, 10)),
                    Rule("nicht in aussicht stellen", "Keine spätere Terminperspektive", (MailAnalysisCategory.Absage, 7)),
                    Rule("bitte sehen sie von weiteren rückfragen", "Absage mit Bitte um keine weiteren Rückfragen", (MailAnalysisCategory.Absage, 6)),

                    Rule("warteliste", "Hinweis auf Warteliste", (MailAnalysisCategory.Warteliste, 5)),
                    Rule("wartezeit", "Hinweis auf Wartezeit", (MailAnalysisCategory.Warteliste, 4)),
                    Rule("längere wartezeit", "Längere Wartezeit", (MailAnalysisCategory.Warteliste, 6)),
                    Rule("wir setzen sie auf die warteliste", "Aufnahme auf Warteliste", (MailAnalysisCategory.Warteliste, 10)),
                    Rule("aufnahme auf die warteliste", "Aufnahme auf Warteliste", (MailAnalysisCategory.Warteliste, 9)),
                    Rule("sie auf unsere warteliste aufnehmen", "Aufnahme auf Warteliste", (MailAnalysisCategory.Warteliste, 10)),
                    Rule("die wartezeit beträgt", "Konkrete Wartezeit", (MailAnalysisCategory.Warteliste, 8)),
                    Rule("wartezeit von etwa", "Konkrete Wartezeit", (MailAnalysisCategory.Warteliste, 7)),
                    Rule("zu einem späteren zeitpunkt", "Spätere Kontaktaufnahme möglich", (MailAnalysisCategory.Warteliste, 5)),
                    Rule("in drei monaten erneut", "Spätere erneute Kontaktaufnahme", (MailAnalysisCategory.Warteliste, 6), (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 3)),
                    Rule("erneut melden", "Spätere erneute Kontaktaufnahme", (MailAnalysisCategory.Warteliste, 5), (MailAnalysisCategory.Rueckfrage, 2)),

                    Rule("terminangebot", "Terminangebot", (MailAnalysisCategory.Terminangebot, 9)),
                    Rule("terminvorschlag", "Terminangebot", (MailAnalysisCategory.Terminangebot, 9)),
                    Rule("freier termin", "Freier Termin vorhanden", (MailAnalysisCategory.Terminangebot, 9)),
                    Rule("freier ersttermin", "Freier Ersttermin vorhanden", (MailAnalysisCategory.Terminangebot, 9)),
                    Rule("wir können ihnen einen termin anbieten", "Konkretes Terminangebot", (MailAnalysisCategory.Terminangebot, 10)),
                    Rule("gerne bieten wir ihnen einen termin", "Konkretes Terminangebot", (MailAnalysisCategory.Terminangebot, 10)),
                    Rule("wir hätten einen termin frei", "Konkretes Terminangebot", (MailAnalysisCategory.Terminangebot, 10)),
                    Rule("termin vereinbaren", "Terminvereinbarung möglich", (MailAnalysisCategory.Terminangebot, 7)),
                    Rule("terminabsprache", "Terminabsprache", (MailAnalysisCategory.Terminangebot, 7)),
                    Rule("online termin", "Online-Terminbuchung", (MailAnalysisCategory.Terminangebot, 7)),
                    Rule("buchungslink", "Buchungslink vorhanden", (MailAnalysisCategory.Terminangebot, 8)),
                    Rule("über den folgenden link buchen", "Buchungslink vorhanden", (MailAnalysisCategory.Terminangebot, 9)),
                    Rule("erstgespräch anbieten", "Erstgespräch möglich", (MailAnalysisCategory.Terminangebot, 8)),
                    Rule("diagnostiktermin anbieten", "Diagnostiktermin möglich", (MailAnalysisCategory.Terminangebot, 9)),

                    Rule("unterlagen", "Unterlagen werden erwähnt", (MailAnalysisCategory.Unterlagen_erforderlich, 5)),
                    Rule("befunde", "Befunde werden erwähnt", (MailAnalysisCategory.Unterlagen_erforderlich, 5)),
                    Rule("vorbefunde", "Vorbefunde werden benötigt", (MailAnalysisCategory.Unterlagen_erforderlich, 6)),
                    Rule("fragebogen", "Fragebogen wird benötigt", (MailAnalysisCategory.Unterlagen_erforderlich, 7)),
                    Rule("arztbrief", "Arztbrief wird benötigt", (MailAnalysisCategory.Unterlagen_erforderlich, 6)),
                    Rule("arztberichte", "Arztberichte werden benötigt", (MailAnalysisCategory.Unterlagen_erforderlich, 6)),
                    Rule("überweisung", "Überweisung wird benötigt", (MailAnalysisCategory.Unterlagen_erforderlich, 6)),
                    Rule("diagnoseunterlagen", "Diagnoseunterlagen werden benötigt", (MailAnalysisCategory.Unterlagen_erforderlich, 8)),
                    Rule("vorab zusenden", "Unterlagen sollen vorab gesendet werden", (MailAnalysisCategory.Unterlagen_erforderlich, 7)),
                    Rule("bitte senden sie uns ihre unterlagen", "Klare Unterlagenanforderung", (MailAnalysisCategory.Unterlagen_erforderlich, 10)),
                    Rule("bitte senden sie uns befunde", "Klare Befundanforderung", (MailAnalysisCategory.Unterlagen_erforderlich, 9)),
                    Rule("bitte reichen sie unterlagen ein", "Klare Unterlagenanforderung", (MailAnalysisCategory.Unterlagen_erforderlich, 9)),
                    Rule("wir benötigen noch unterlagen", "Klare Unterlagenanforderung", (MailAnalysisCategory.Unterlagen_erforderlich, 9)),
                    Rule("wir benötigen vorbefunde", "Vorbefunde werden benötigt", (MailAnalysisCategory.Unterlagen_erforderlich, 9)),
                    Rule("ausgefüllten fragebogen", "Ausgefüllter Fragebogen wird benötigt", (MailAnalysisCategory.Unterlagen_erforderlich, 8)),
                    Rule("fragebogen ausfüllen", "Fragebogen soll ausgefüllt werden", (MailAnalysisCategory.Unterlagen_erforderlich, 8)),

                    Rule("bitte teilen sie uns mit", "Rückfrage der Praxis", (MailAnalysisCategory.Rueckfrage, 7)),
                    Rule("können sie uns", "Rückfrage der Praxis", (MailAnalysisCategory.Rueckfrage, 5)),
                    Rule("könnten sie uns", "Rückfrage der Praxis", (MailAnalysisCategory.Rueckfrage, 5)),
                    Rule("rückfrage", "Rückfrage der Praxis", (MailAnalysisCategory.Rueckfrage, 7)),
                    Rule("wir benötigen noch eine information", "Weitere Information benötigt", (MailAnalysisCategory.Rueckfrage, 8)),
                    Rule("bitte beantworten sie", "Antwort des Patienten erforderlich", (MailAnalysisCategory.Rueckfrage, 8)),
                    Rule("bitte nennen sie uns", "Angaben erforderlich", (MailAnalysisCategory.Rueckfrage, 8)),
                    Rule("bitte geben sie an", "Angaben erforderlich", (MailAnalysisCategory.Rueckfrage, 7)),
                    Rule("teilen sie uns bitte mit", "Rückfrage der Praxis", (MailAnalysisCategory.Rueckfrage, 7)),
                    Rule("benötigen wir noch folgende angaben", "Angaben erforderlich", (MailAnalysisCategory.Rueckfrage, 8)),

                    Rule("automatische antwort", "Automatische Antwort", (MailAnalysisCategory.Eingangsbestaetigung, 10)),
                    Rule("auto-reply", "Automatische Antwort", (MailAnalysisCategory.Eingangsbestaetigung, 10)),
                    Rule("autoreply", "Automatische Antwort", (MailAnalysisCategory.Eingangsbestaetigung, 10)),
                    Rule("automatische rückmeldung", "Automatische Rückmeldung", (MailAnalysisCategory.Eingangsbestaetigung, 9)),
                    Rule("automatisch generierte antwort", "Automatisch generierte Antwort", (MailAnalysisCategory.Eingangsbestaetigung, 10)),
                    Rule("eingangsbestätigung", "Eingangsbestätigung", (MailAnalysisCategory.Eingangsbestaetigung, 9)),
                    Rule("wir bestätigen den eingang", "Eingangsbestätigung", (MailAnalysisCategory.Eingangsbestaetigung, 9)),
                    Rule("eingang ihrer nachricht", "Eingangsbestätigung", (MailAnalysisCategory.Eingangsbestaetigung, 8)),
                    Rule("ihre email ist eingegangen", "Eingangsbestätigung", (MailAnalysisCategory.Eingangsbestaetigung, 8)),
                    Rule("ihre nachricht ist eingegangen", "Eingangsbestätigung", (MailAnalysisCategory.Eingangsbestaetigung, 8)),
                    Rule("ihre anfrage ist eingegangen", "Eingangsbestätigung", (MailAnalysisCategory.Eingangsbestaetigung, 8)),
                    Rule("wir haben ihre nachricht erhalten", "Eingangsbestätigung", (MailAnalysisCategory.Eingangsbestaetigung, 7)),

                    Rule("wir behandeln keine erwachsenen", "Praxis behandelt keine Erwachsenen", (MailAnalysisCategory.Ungeeignet, 10)),
                    Rule("keine erwachsenenbehandlung", "Keine Erwachsenenbehandlung", (MailAnalysisCategory.Ungeeignet, 10)),
                    Rule("keine erwachsenenpsychiatrie", "Keine Erwachsenenpsychiatrie", (MailAnalysisCategory.Ungeeignet, 10)),
                    Rule("nur kinder und jugendliche", "Nur Kinder und Jugendliche", (MailAnalysisCategory.Ungeeignet, 10)),
                    Rule("ausschließlich kinder und jugendliche", "Nur Kinder und Jugendliche", (MailAnalysisCategory.Ungeeignet, 10)),
                    Rule("keine adhs-diagnostik", "Keine ADHS-Diagnostik", (MailAnalysisCategory.Ungeeignet, 9)),
                    Rule("bieten keine adhs-diagnostik an", "Keine ADHS-Diagnostik", (MailAnalysisCategory.Ungeeignet, 10)),
                    Rule("keine diagnostik bei adhs", "Keine ADHS-Diagnostik", (MailAnalysisCategory.Ungeeignet, 9)),
                    Rule("nicht auf adhs spezialisiert", "Nicht passend für ADHS", (MailAnalysisCategory.Ungeeignet, 8)),
                    Rule("keine adhs-behandlung", "Keine ADHS-Behandlung", (MailAnalysisCategory.Ungeeignet, 8)),
                    Rule("adhs bieten wir nicht an", "Keine ADHS-Leistung", (MailAnalysisCategory.Ungeeignet, 9)),

                    Rule("bitte rufen sie uns an", "Telefonische Kontaktaufnahme gewünscht", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 10), (MailAnalysisCategory.Rueckfrage, 3)),
                    Rule("rufen sie uns bitte an", "Telefonische Kontaktaufnahme gewünscht", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 10), (MailAnalysisCategory.Rueckfrage, 3)),
                    Rule("melden sie sich bitte telefonisch", "Telefonische Kontaktaufnahme gewünscht", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 10)),
                    Rule("bitte melden sie sich telefonisch", "Telefonische Kontaktaufnahme gewünscht", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 10)),
                    Rule("telefonisch melden", "Telefonische Kontaktaufnahme gewünscht", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 8)),
                    Rule("telefonische kontaktaufnahme", "Telefonische Kontaktaufnahme", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 8)),
                    Rule("terminvergabe nur telefonisch", "Terminvergabe nur telefonisch", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 10), (MailAnalysisCategory.Terminangebot, 4)),
                    Rule("termine vergeben wir ausschließlich telefonisch", "Terminvergabe nur telefonisch", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 10), (MailAnalysisCategory.Terminangebot, 4)),
                    Rule("terminvereinbarung ist nur telefonisch möglich", "Terminvereinbarung nur telefonisch", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 10), (MailAnalysisCategory.Terminangebot, 5)),
                    Rule("rufen sie uns zur terminvereinbarung an", "Terminvereinbarung per Telefon", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 9), (MailAnalysisCategory.Terminangebot, 7)),
                    Rule("telefonisch einen termin vereinbaren", "Terminvereinbarung per Telefon", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 8), (MailAnalysisCategory.Terminangebot, 7)),
                    Rule("bitte kontaktieren sie uns während unserer sprechzeiten", "Telefonische Kontaktaufnahme während Sprechzeiten", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 9)),
                    Rule("während unserer sprechzeiten", "Kontaktaufnahme während Sprechzeiten", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 5)),
                    Rule("telefonisch erreichbar", "Telefonische Erreichbarkeit", (MailAnalysisCategory.Telefonische_Kontaktaufnahme, 5))
                }
            };
        }

        private MailAnalysisKeywordRule Rule(
            string keyword,
            string comment,
            params (MailAnalysisCategory Category, int Weight)[] matches)
        {
            return new MailAnalysisKeywordRule
            {
                Keyword = keyword,
                Comment = comment,
                Matches = matches
                    .Select(match => new MailAnalysisRuleMatch
                    {
                        Category = match.Category,
                        Weight = match.Weight
                    })
                    .ToList()
            };
        }

        private class CategoryScore
        {
            public MailAnalysisCategory Category { get; set; } = MailAnalysisCategory.Unklar;

            public int Score { get; set; }

            public int StrongestSingleMatch { get; set; }

            public List<string> MatchedKeywords { get; set; } = new();
        }
    }

    public class MailAnalysisRuleSet
    {
        public int MinimumScoreForPrimaryCategory { get; set; } = 6;

        public int MinimumScoreForReportedCategory { get; set; } = 4;

        public int MinimumDistanceForClearPrimary { get; set; } = 3;

        public int MaximumOfficeHoursHints { get; set; } = 5;

        public List<string> OfficeHoursKeywords { get; set; } = new();

        public List<MailAnalysisKeywordRule> Rules { get; set; } = new();

        public int MinimumScoreForAction { get; set; } = 7;

        public List<MailActionRule>? ActionRules { get; set; }
    }

    public class MailAnalysisKeywordRule
    {
        public string Keyword { get; set; } = "";

        public string Comment { get; set; } = "";

        public List<MailAnalysisRuleMatch> Matches { get; set; } = new();
    }

    public class MailAnalysisRuleMatch
    {
        public MailAnalysisCategory Category { get; set; } = MailAnalysisCategory.Unklar;

        public int Weight { get; set; }
    }
}
