using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace TherapieTerminPlaner
{
    public class PracticeDataStore
    {
        private readonly string _databasePath;

        public PracticeDataStore()
            : this(AppPaths.DatabaseFilePath)
        {
        }

        public PracticeDataStore(string databasePath)
        {
            _databasePath = databasePath;
            EnsureDatabase();
        }

        public List<PracticeEntry> LoadPractices()
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = """
                SELECT Id, Name, Typ, Email, Telefon, Website, OpeningHours, Strasse, PLZ, Ort,
                       Quelle, SourceId, RawSourceData, Latitude, Longitude, DistanceKm, QualityScore,
                       Status, ErsteAnfrageAm, LetzteAnfrageAm, HatAntwort, LetzteAntwortAm,
                       WartezeitOderTermin, NaechsteAktion, WiedervorlageAm, Notizen, Prioritaet
                FROM Practices
                ORDER BY Name COLLATE NOCASE, Ort COLLATE NOCASE;
                """;

            using SqliteDataReader reader = command.ExecuteReader();
            List<PracticeEntry> practices = new();

            while (reader.Read())
            {
                practices.Add(ReadPractice(reader));
            }

            return practices;
        }

        public void SavePractices(IEnumerable<PracticeEntry> practices)
        {
            foreach (PracticeEntry practice in practices)
            {
                NormalizePractice(practice);
                UpsertPractice(practice);
            }
        }

        public ImportMergeResult AddOrMergePractice(IList<PracticeEntry> existingPractices, PracticeEntry importedPractice)
        {
            NormalizePractice(importedPractice);

            PracticeEntry? duplicate = FindDuplicate(existingPractices, importedPractice);

            if (duplicate == null)
            {
                EnsureDefaults(importedPractice);
                existingPractices.Add(importedPractice);
                UpsertPractice(importedPractice);
                AddPracticeSource(importedPractice);
                return ImportMergeResult.Added;
            }

            MergePractice(duplicate, importedPractice);
            UpsertPractice(duplicate);
            AddPracticeSource(duplicate, importedPractice);

            return ImportMergeResult.Merged;
        }

        public ImportBatchResult AddOrMergePractices(IEnumerable<PracticeEntry> importedPractices)
        {
            List<PracticeEntry> existing = LoadPractices();
            ImportBatchResult result = new();

            foreach (PracticeEntry practice in importedPractices)
            {
                if (IsEmptyPractice(practice))
                {
                    result.Skipped++;
                    continue;
                }

                ImportMergeResult mergeResult = AddOrMergePractice(existing, practice);

                if (mergeResult == ImportMergeResult.Added)
                {
                    result.Added++;
                }
                else
                {
                    result.Merged++;
                }
            }

            return result;
        }

        public void DeletePractice(PracticeEntry practice)
        {
            if (string.IsNullOrWhiteSpace(practice.Id))
            {
                return;
            }

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = "DELETE FROM Practices WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", practice.Id);
            command.ExecuteNonQuery();
        }

        public void ClearAllPractices()
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Practices;";
            command.ExecuteNonQuery();
        }

        private void EnsureDatabase()
        {
            string? folderPath = Path.GetDirectoryName(_databasePath);

            if (!string.IsNullOrWhiteSpace(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = """
                PRAGMA foreign_keys = ON;

                CREATE TABLE IF NOT EXISTS Practices (
                    Id TEXT PRIMARY KEY,
                    Name TEXT NOT NULL DEFAULT '',
                    Typ TEXT NOT NULL DEFAULT '',
                    Email TEXT NOT NULL DEFAULT '',
                    Telefon TEXT NOT NULL DEFAULT '',
                    Website TEXT NOT NULL DEFAULT '',
                    OpeningHours TEXT NOT NULL DEFAULT '',
                    Strasse TEXT NOT NULL DEFAULT '',
                    PLZ TEXT NOT NULL DEFAULT '',
                    Ort TEXT NOT NULL DEFAULT '',
                    Quelle TEXT NOT NULL DEFAULT '',
                    SourceId TEXT NOT NULL DEFAULT '',
                    RawSourceData TEXT NOT NULL DEFAULT '',
                    Latitude REAL NULL,
                    Longitude REAL NULL,
                    DistanceKm REAL NULL,
                    QualityScore INTEGER NOT NULL DEFAULT 0,
                    Status TEXT NOT NULL DEFAULT 'Neu',
                    ErsteAnfrageAm TEXT NOT NULL DEFAULT '',
                    LetzteAnfrageAm TEXT NOT NULL DEFAULT '',
                    HatAntwort TEXT NOT NULL DEFAULT 'Nein',
                    LetzteAntwortAm TEXT NOT NULL DEFAULT '',
                    WartezeitOderTermin TEXT NOT NULL DEFAULT '',
                    NaechsteAktion TEXT NOT NULL DEFAULT '',
                    WiedervorlageAm TEXT NOT NULL DEFAULT '',
                    Notizen TEXT NOT NULL DEFAULT '',
                    Prioritaet INTEGER NOT NULL DEFAULT 0,
                    CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    UpdatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
                );

                CREATE TABLE IF NOT EXISTS PracticeSources (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    PracticeId TEXT NOT NULL,
                    SourceName TEXT NOT NULL DEFAULT '',
                    SourceId TEXT NOT NULL DEFAULT '',
                    RawData TEXT NOT NULL DEFAULT '',
                    ImportedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    FOREIGN KEY (PracticeId) REFERENCES Practices(Id) ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS IX_Practices_Name ON Practices(Name COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS IX_Practices_Email ON Practices(Email COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS IX_Practices_SourceId ON Practices(SourceId COLLATE NOCASE);
                CREATE INDEX IF NOT EXISTS IX_Practices_Location ON Practices(PLZ COLLATE NOCASE, Ort COLLATE NOCASE);
                """;

            command.ExecuteNonQuery();
        }

        private SqliteConnection OpenConnection()
        {
            SqliteConnection connection = new($"Data Source={_databasePath}");
            connection.Open();
            return connection;
        }

        private void UpsertPractice(PracticeEntry practice)
        {
            NormalizePractice(practice);
            EnsureDefaults(practice);

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = """
                INSERT INTO Practices (
                    Id, Name, Typ, Email, Telefon, Website, OpeningHours, Strasse, PLZ, Ort,
                    Quelle, SourceId, RawSourceData, Latitude, Longitude, DistanceKm, QualityScore,
                    Status, ErsteAnfrageAm, LetzteAnfrageAm, HatAntwort, LetzteAntwortAm,
                    WartezeitOderTermin, NaechsteAktion, WiedervorlageAm, Notizen, Prioritaet,
                    CreatedAt, UpdatedAt
                )
                VALUES (
                    $id, $name, $typ, $email, $telefon, $website, $openingHours, $strasse, $plz, $ort,
                    $quelle, $sourceId, $rawSourceData, $latitude, $longitude, $distanceKm, $qualityScore,
                    $status, $ersteAnfrageAm, $letzteAnfrageAm, $hatAntwort, $letzteAntwortAm,
                    $wartezeitOderTermin, $naechsteAktion, $wiedervorlageAm, $notizen, $prioritaet,
                    CURRENT_TIMESTAMP, CURRENT_TIMESTAMP
                )
                ON CONFLICT(Id) DO UPDATE SET
                    Name = excluded.Name,
                    Typ = excluded.Typ,
                    Email = excluded.Email,
                    Telefon = excluded.Telefon,
                    Website = excluded.Website,
                    OpeningHours = excluded.OpeningHours,
                    Strasse = excluded.Strasse,
                    PLZ = excluded.PLZ,
                    Ort = excluded.Ort,
                    Quelle = excluded.Quelle,
                    SourceId = excluded.SourceId,
                    RawSourceData = excluded.RawSourceData,
                    Latitude = excluded.Latitude,
                    Longitude = excluded.Longitude,
                    DistanceKm = excluded.DistanceKm,
                    QualityScore = excluded.QualityScore,
                    Status = excluded.Status,
                    ErsteAnfrageAm = excluded.ErsteAnfrageAm,
                    LetzteAnfrageAm = excluded.LetzteAnfrageAm,
                    HatAntwort = excluded.HatAntwort,
                    LetzteAntwortAm = excluded.LetzteAntwortAm,
                    WartezeitOderTermin = excluded.WartezeitOderTermin,
                    NaechsteAktion = excluded.NaechsteAktion,
                    WiedervorlageAm = excluded.WiedervorlageAm,
                    Notizen = excluded.Notizen,
                    Prioritaet = excluded.Prioritaet,
                    UpdatedAt = CURRENT_TIMESTAMP;
                """;

            AddPracticeParameters(command, practice);
            command.ExecuteNonQuery();
        }

        private void AddPracticeSource(PracticeEntry practice)
        {
            AddPracticeSource(practice, practice);
        }

        private void AddPracticeSource(PracticeEntry targetPractice, PracticeEntry sourcePractice)
        {
            if (string.IsNullOrWhiteSpace(targetPractice.Id) ||
                string.IsNullOrWhiteSpace(sourcePractice.Quelle + sourcePractice.SourceId + sourcePractice.RawSourceData))
            {
                return;
            }

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = """
                INSERT INTO PracticeSources (PracticeId, SourceName, SourceId, RawData)
                VALUES ($practiceId, $sourceName, $sourceId, $rawData);
                """;

            command.Parameters.AddWithValue("$practiceId", targetPractice.Id);
            command.Parameters.AddWithValue("$sourceName", sourcePractice.Quelle);
            command.Parameters.AddWithValue("$sourceId", sourcePractice.SourceId);
            command.Parameters.AddWithValue("$rawData", sourcePractice.RawSourceData);
            command.ExecuteNonQuery();
        }

        private void AddPracticeParameters(SqliteCommand command, PracticeEntry practice)
        {
            command.Parameters.AddWithValue("$id", practice.Id);
            command.Parameters.AddWithValue("$name", practice.Name);
            command.Parameters.AddWithValue("$typ", practice.Typ);
            command.Parameters.AddWithValue("$email", practice.Email);
            command.Parameters.AddWithValue("$telefon", practice.Telefon);
            command.Parameters.AddWithValue("$website", practice.Website);
            command.Parameters.AddWithValue("$openingHours", practice.OpeningHours);
            command.Parameters.AddWithValue("$strasse", practice.Strasse);
            command.Parameters.AddWithValue("$plz", practice.PLZ);
            command.Parameters.AddWithValue("$ort", practice.Ort);
            command.Parameters.AddWithValue("$quelle", practice.Quelle);
            command.Parameters.AddWithValue("$sourceId", practice.SourceId);
            command.Parameters.AddWithValue("$rawSourceData", practice.RawSourceData);
            command.Parameters.AddWithValue("$latitude", practice.Latitude.HasValue ? practice.Latitude.Value : DBNull.Value);
            command.Parameters.AddWithValue("$longitude", practice.Longitude.HasValue ? practice.Longitude.Value : DBNull.Value);
            command.Parameters.AddWithValue("$distanceKm", practice.DistanceKm.HasValue ? practice.DistanceKm.Value : DBNull.Value);
            command.Parameters.AddWithValue("$qualityScore", practice.QualityScore);
            command.Parameters.AddWithValue("$status", practice.Status);
            command.Parameters.AddWithValue("$ersteAnfrageAm", practice.ErsteAnfrageAm);
            command.Parameters.AddWithValue("$letzteAnfrageAm", practice.LetzteAnfrageAm);
            command.Parameters.AddWithValue("$hatAntwort", practice.HatAntwort);
            command.Parameters.AddWithValue("$letzteAntwortAm", practice.LetzteAntwortAm);
            command.Parameters.AddWithValue("$wartezeitOderTermin", practice.WartezeitOderTermin);
            command.Parameters.AddWithValue("$naechsteAktion", practice.NaechsteAktion);
            command.Parameters.AddWithValue("$wiedervorlageAm", practice.WiedervorlageAm);
            command.Parameters.AddWithValue("$notizen", practice.Notizen);
            command.Parameters.AddWithValue("$prioritaet", practice.Prioritaet);
        }

        private PracticeEntry ReadPractice(SqliteDataReader reader)
        {
            PracticeEntry practice = new()
            {
                Id = ReadString(reader, "Id"),
                Name = ReadString(reader, "Name"),
                Typ = ReadString(reader, "Typ"),
                Email = ReadString(reader, "Email"),
                Telefon = ReadString(reader, "Telefon"),
                Website = ReadString(reader, "Website"),
                OpeningHours = ReadString(reader, "OpeningHours"),
                Strasse = ReadString(reader, "Strasse"),
                PLZ = ReadString(reader, "PLZ"),
                Ort = ReadString(reader, "Ort"),
                Quelle = ReadString(reader, "Quelle"),
                SourceId = ReadString(reader, "SourceId"),
                RawSourceData = ReadString(reader, "RawSourceData"),
                Latitude = ReadNullableDouble(reader, "Latitude"),
                Longitude = ReadNullableDouble(reader, "Longitude"),
                DistanceKm = ReadNullableDouble(reader, "DistanceKm"),
                QualityScore = ReadInt(reader, "QualityScore"),
                Status = ReadString(reader, "Status"),
                ErsteAnfrageAm = ReadString(reader, "ErsteAnfrageAm"),
                LetzteAnfrageAm = ReadString(reader, "LetzteAnfrageAm"),
                HatAntwort = ReadString(reader, "HatAntwort"),
                LetzteAntwortAm = ReadString(reader, "LetzteAntwortAm"),
                WartezeitOderTermin = ReadString(reader, "WartezeitOderTermin"),
                NaechsteAktion = ReadString(reader, "NaechsteAktion"),
                WiedervorlageAm = ReadString(reader, "WiedervorlageAm"),
                Notizen = ReadString(reader, "Notizen"),
                Prioritaet = ReadInt(reader, "Prioritaet")
            };

            EnsureDefaults(practice);
            return practice;
        }

        private PracticeEntry? FindDuplicate(IEnumerable<PracticeEntry> existingPractices, PracticeEntry importedPractice)
        {
            string importedName = NormalizeText(importedPractice.Name);
            string importedSourceId = NormalizeText(importedPractice.SourceId);

            foreach (PracticeEntry existing in existingPractices)
            {
                string existingName = NormalizeText(existing.Name);

                if (!string.IsNullOrWhiteSpace(importedName) &&
                    !string.IsNullOrWhiteSpace(existingName) &&
                    !AreNamesSimilar(importedName, existingName))
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(importedSourceId) &&
                    importedSourceId == NormalizeText(existing.SourceId))
                {
                    return existing;
                }

                if (!string.IsNullOrWhiteSpace(importedName) &&
                    !string.IsNullOrWhiteSpace(existingName) &&
                    importedName == existingName &&
                    !string.IsNullOrWhiteSpace(importedPractice.PLZ) &&
                    NormalizeText(importedPractice.PLZ) == NormalizeText(existing.PLZ))
                {
                    return existing;
                }

                if (!string.IsNullOrWhiteSpace(importedName) &&
                    !string.IsNullOrWhiteSpace(existingName) &&
                    importedName == existingName &&
                    !string.IsNullOrWhiteSpace(importedPractice.Strasse) &&
                    NormalizeText(importedPractice.Strasse) == NormalizeText(existing.Strasse) &&
                    NormalizeText(importedPractice.Ort) == NormalizeText(existing.Ort))
                {
                    return existing;
                }

                if (!string.IsNullOrWhiteSpace(importedName) &&
                    !string.IsNullOrWhiteSpace(importedPractice.Email) &&
                    importedName == existingName &&
                    NormalizeEmail(importedPractice.Email) == NormalizeEmail(existing.Email))
                {
                    return existing;
                }

                if (!string.IsNullOrWhiteSpace(importedName) &&
                    !string.IsNullOrWhiteSpace(importedPractice.Website) &&
                    importedName == existingName &&
                    NormalizeWebsite(importedPractice.Website) == NormalizeWebsite(existing.Website))
                {
                    return existing;
                }

                if (!string.IsNullOrWhiteSpace(importedName) &&
                    !string.IsNullOrWhiteSpace(importedPractice.Telefon) &&
                    importedName == existingName &&
                    NormalizePhone(importedPractice.Telefon) == NormalizePhone(existing.Telefon))
                {
                    return existing;
                }
            }

            return null;
        }

        private void MergePractice(PracticeEntry target, PracticeEntry source)
        {
            SetIfEmpty(() => target.Name, value => target.Name = value, source.Name);
            SetIfEmpty(() => target.Typ, value => target.Typ = value, source.Typ);
            SetIfEmpty(() => target.Email, value => target.Email = value, source.Email);
            SetIfEmpty(() => target.Telefon, value => target.Telefon = value, source.Telefon);
            SetIfEmpty(() => target.Website, value => target.Website = value, source.Website);
            SetIfEmpty(() => target.OpeningHours, value => target.OpeningHours = value, source.OpeningHours);
            SetIfEmpty(() => target.Strasse, value => target.Strasse = value, source.Strasse);
            SetIfEmpty(() => target.PLZ, value => target.PLZ = value, source.PLZ);
            SetIfEmpty(() => target.Ort, value => target.Ort = value, source.Ort);
            SetIfEmpty(() => target.SourceId, value => target.SourceId = value, source.SourceId);
            SetIfEmpty(() => target.RawSourceData, value => target.RawSourceData = value, source.RawSourceData);

            if (!target.Latitude.HasValue && source.Latitude.HasValue) target.Latitude = source.Latitude;
            if (!target.Longitude.HasValue && source.Longitude.HasValue) target.Longitude = source.Longitude;
            if (!target.DistanceKm.HasValue && source.DistanceKm.HasValue) target.DistanceKm = source.DistanceKm;
            if (target.QualityScore <= 0 && source.QualityScore > 0) target.QualityScore = source.QualityScore;

            SetIfEmpty(() => target.Status, value => target.Status = value, source.Status);
            SetIfEmpty(() => target.ErsteAnfrageAm, value => target.ErsteAnfrageAm = value, source.ErsteAnfrageAm);
            SetIfEmpty(() => target.LetzteAnfrageAm, value => target.LetzteAnfrageAm = value, source.LetzteAnfrageAm);
            SetIfEmpty(() => target.HatAntwort, value => target.HatAntwort = value, source.HatAntwort);
            SetIfEmpty(() => target.LetzteAntwortAm, value => target.LetzteAntwortAm = value, source.LetzteAntwortAm);
            SetIfEmpty(() => target.WartezeitOderTermin, value => target.WartezeitOderTermin = value, source.WartezeitOderTermin);
            SetIfEmpty(() => target.NaechsteAktion, value => target.NaechsteAktion = value, source.NaechsteAktion);
            SetIfEmpty(() => target.WiedervorlageAm, value => target.WiedervorlageAm = value, source.WiedervorlageAm);

            MergeSource(target, source);
            MergeNotes(target, source);
        }

        private void NormalizePractice(PracticeEntry practice)
        {
            practice.Id = string.IsNullOrWhiteSpace(practice.Id) ? Guid.NewGuid().ToString("N") : practice.Id.Trim();
            practice.Name = NormalizeWhitespace(practice.Name);
            practice.Typ = NormalizeWhitespace(practice.Typ);
            practice.Email = NormalizeWhitespace(practice.Email);
            practice.Telefon = NormalizeWhitespace(practice.Telefon);
            practice.Website = NormalizeWhitespace(practice.Website);
            practice.OpeningHours = NormalizeWhitespace(practice.OpeningHours);
            practice.Strasse = NormalizeWhitespace(practice.Strasse);
            practice.PLZ = NormalizeWhitespace(practice.PLZ);
            practice.Ort = NormalizeWhitespace(practice.Ort);
            practice.Quelle = NormalizeWhitespace(practice.Quelle);
            practice.SourceId = NormalizeWhitespace(practice.SourceId);
            practice.RawSourceData = practice.RawSourceData?.Trim() ?? "";
            practice.Status = NormalizeWhitespace(practice.Status);
            practice.ErsteAnfrageAm = NormalizeWhitespace(practice.ErsteAnfrageAm);
            practice.LetzteAnfrageAm = NormalizeWhitespace(practice.LetzteAnfrageAm);
            practice.HatAntwort = NormalizeWhitespace(practice.HatAntwort);
            practice.LetzteAntwortAm = NormalizeWhitespace(practice.LetzteAntwortAm);
            practice.WartezeitOderTermin = NormalizeWhitespace(practice.WartezeitOderTermin);
            practice.NaechsteAktion = NormalizeWhitespace(practice.NaechsteAktion);
            practice.WiedervorlageAm = NormalizeWhitespace(practice.WiedervorlageAm);
            practice.Notizen = practice.Notizen?.Trim() ?? "";
        }

        private void EnsureDefaults(PracticeEntry practice)
        {
            if (string.IsNullOrWhiteSpace(practice.Id)) practice.Id = Guid.NewGuid().ToString("N");
            if (string.IsNullOrWhiteSpace(practice.Status)) practice.Status = "Neu";
            if (string.IsNullOrWhiteSpace(practice.HatAntwort)) practice.HatAntwort = "Nein";
        }

        private static bool IsEmptyPractice(PracticeEntry practice)
        {
            return string.IsNullOrWhiteSpace(practice.Name) &&
                string.IsNullOrWhiteSpace(practice.Email) &&
                string.IsNullOrWhiteSpace(practice.Telefon) &&
                string.IsNullOrWhiteSpace(practice.Website) &&
                string.IsNullOrWhiteSpace(practice.Strasse) &&
                string.IsNullOrWhiteSpace(practice.PLZ) &&
                string.IsNullOrWhiteSpace(practice.Ort);
        }

        private static void SetIfEmpty(Func<string> getTargetValue, Action<string> setTargetValue, string sourceValue)
        {
            if (!string.IsNullOrWhiteSpace(getTargetValue()) || string.IsNullOrWhiteSpace(sourceValue))
            {
                return;
            }

            setTargetValue(sourceValue.Trim());
        }

        private static void MergeSource(PracticeEntry target, PracticeEntry source)
        {
            if (string.IsNullOrWhiteSpace(source.Quelle))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(target.Quelle))
            {
                target.Quelle = source.Quelle.Trim();
                return;
            }

            foreach (string sourcePart in source.Quelle.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!target.Quelle.Contains(sourcePart, StringComparison.OrdinalIgnoreCase))
                {
                    target.Quelle += " | " + sourcePart;
                }
            }
        }

        private static void MergeNotes(PracticeEntry target, PracticeEntry source)
        {
            if (string.IsNullOrWhiteSpace(source.Notizen))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(target.Notizen))
            {
                target.Notizen = source.Notizen.Trim();
                return;
            }

            if (!target.Notizen.Contains(source.Notizen, StringComparison.OrdinalIgnoreCase))
            {
                target.Notizen += "\r\n\r\nImport-Hinweis:\r\n" + source.Notizen.Trim();
            }
        }

        private static string ReadString(SqliteDataReader reader, string name)
        {
            int ordinal = reader.GetOrdinal(name);
            return reader.IsDBNull(ordinal) ? "" : reader.GetString(ordinal);
        }

        private static int ReadInt(SqliteDataReader reader, string name)
        {
            int ordinal = reader.GetOrdinal(name);
            return reader.IsDBNull(ordinal) ? 0 : reader.GetInt32(ordinal);
        }

        private static double? ReadNullableDouble(SqliteDataReader reader, string name)
        {
            int ordinal = reader.GetOrdinal(name);
            return reader.IsDBNull(ordinal) ? null : reader.GetDouble(ordinal);
        }

        private static string NormalizeWhitespace(string value)
        {
            return Regex.Replace(value ?? "", @"\s+", " ").Trim();
        }

        private static string NormalizeEmail(string email)
        {
            return (email ?? "").Trim().ToLowerInvariant();
        }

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

        private static bool AreNamesSimilar(string leftName, string rightName)
        {
            return leftName == rightName ||
                leftName.Contains(rightName, StringComparison.OrdinalIgnoreCase) ||
                rightName.Contains(leftName, StringComparison.OrdinalIgnoreCase);
        }
    }

    public enum ImportMergeResult
    {
        Added,
        Merged
    }

    public class ImportBatchResult
    {
        public int Added { get; set; }
        public int Merged { get; set; }
        public int Skipped { get; set; }
        public int Total => Added + Merged + Skipped;
    }
}
