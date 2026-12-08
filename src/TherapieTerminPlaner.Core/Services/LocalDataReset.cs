using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace TherapieTerminPlaner
{
    internal static class LocalDataReset
    {
        private static string PendingFolder => Path.Combine(AppPaths.DataFolderPath, ".reset-pending");
        private static string SessionFile => Path.Combine(AppPaths.DataFolderPath, ".data-session.lock");
        private const string OperationFile = "operation-id";
        private static FileStream? _session;

        internal static void OpenSession()
        {
            WithSessionGate(() =>
            {
                Directory.CreateDirectory(AppPaths.DataFolderPath);
                if (GetAttributes(PendingFolder) != null)
                {
                    using FileStream exclusive = OpenExclusive();
                    RecoverPending();
                }
                _session = OpenShared();
            });
        }

        internal static void CloseSession()
        {
            _session?.Dispose();
            _session = null;
        }

        internal static void Reset()
        {
            WithSessionGate(() =>
            {
                bool reopenSession = _session != null;
                CloseSession();
                try
                {
                    using FileStream exclusive = OpenExclusive();
                    RecoverPending();
                    ResetData();
                }
                finally
                {
                    if (reopenSession) _session = OpenShared();
                }
            });
        }

        internal static DateTimeOffset? ReadMailCutoff() => ReadState()?.MailCutoff;

        private static void ResetData()
        {
            string operation = Guid.NewGuid().ToString("N");
            string cutoff = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            using (SqliteConnection connection = OpenDatabase(SqliteOpenMode.ReadWrite))
            {
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = "PRAGMA secure_delete = ON;";
                command.ExecuteNonQuery();
                using SqliteTransaction transaction = connection.BeginTransaction();
                command.Transaction = transaction;
                try
                {
                    Directory.CreateDirectory(PendingFolder);
                    File.WriteAllText(Path.Combine(PendingFolder, OperationFile), operation);
                    foreach (string target in GetResetTargets().ToArray())
                    {
                        MoveIfPresent(target, Path.Combine(PendingFolder, Path.GetFileName(target)));
                    }

                    command.CommandText = """
                        DELETE FROM Tasks;
                        DELETE FROM PracticeSources;
                        DELETE FROM Practices;
                        DELETE FROM sqlite_sequence WHERE name = 'PracticeSources';
                        CREATE TABLE IF NOT EXISTS LocalResetState (
                            Id INTEGER PRIMARY KEY CHECK (Id = 1),
                            Operation TEXT NOT NULL,
                            MailCutoff TEXT NOT NULL
                        );
                        INSERT INTO LocalResetState (Id, Operation, MailCutoff) VALUES (1, $operation, $cutoff)
                        ON CONFLICT(Id) DO UPDATE SET Operation = excluded.Operation, MailCutoff = excluded.MailCutoff;
                        """;
                    command.Parameters.AddWithValue("$operation", operation);
                    command.Parameters.AddWithValue("$cutoff", cutoff);
                    command.ExecuteNonQuery();
                    transaction.Commit();
                }
                catch
                {
                    // Recover after the transaction and its database lock have been released.
                    transaction.Dispose();
                    RecoverPending();
                    throw;
                }
            }

            RecoverPending();
        }

        private static void RecoverPending()
        {
            FileAttributes? attributes = GetAttributes(PendingFolder);
            if (attributes == null) return;
            if ((attributes.Value & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
            {
                throw new IOException("Der Arbeitsordner für das Zurücksetzen ist kein regulärer App-Ordner.");
            }

            string operationPath = Path.Combine(PendingFolder, OperationFile);
            string? operation = GetAttributes(operationPath) is { } operationAttributes &&
                (operationAttributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0
                ? File.ReadAllText(operationPath) : null;
            bool committed = operation != null && operation == ReadState()?.Operation;
            foreach (string staged in Directory.EnumerateFileSystemEntries(PendingFolder).ToArray())
            {
                string name = Path.GetFileName(staged);
                if (name == OperationFile) continue;
                if (!IsResetTarget(name)) throw new IOException($"Unerwartete Datei im Reset-Ordner: {name}");
                if (committed) DeleteWithoutFollowingLinks(staged);
                else MoveIfPresent(staged, Path.Combine(AppPaths.DataFolderPath, name));
            }
            File.Delete(operationPath);
            Directory.Delete(PendingFolder);
        }

        private static IEnumerable<string> GetResetTargets() =>
            new[] { AppPaths.PracticeDataRootPath, AppPaths.LogsFolderPath, AppPaths.MailHistoryFilePath, AppPaths.GeocodingCacheFilePath }
                .Concat(Directory.EnumerateFiles(AppPaths.DataFolderPath, "mailhistory.json.*.tmp"));

        private static bool IsResetTarget(string name) =>
            name == Path.GetFileName(AppPaths.PracticeDataRootPath) || name == Path.GetFileName(AppPaths.LogsFolderPath) ||
            name == Path.GetFileName(AppPaths.MailHistoryFilePath) || name == Path.GetFileName(AppPaths.GeocodingCacheFilePath) ||
            (name.StartsWith("mailhistory.json.", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));

        private static (string Operation, DateTimeOffset MailCutoff)? ReadState()
        {
            if (!File.Exists(AppPaths.DatabaseFilePath)) return null;
            using SqliteConnection connection = OpenDatabase(SqliteOpenMode.ReadOnly);
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'LocalResetState');";
            if ((long)command.ExecuteScalar()! == 0) return null;
            command.CommandText = "SELECT Operation, MailCutoff FROM LocalResetState WHERE Id = 1;";
            using SqliteDataReader reader = command.ExecuteReader();
            return reader.Read() ? (reader.GetString(0),
                DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)) : null;
        }

        private static SqliteConnection OpenDatabase(SqliteOpenMode mode)
        {
            SqliteConnection connection = new(new SqliteConnectionStringBuilder
            {
                DataSource = AppPaths.DatabaseFilePath, Mode = mode, Pooling = false
            }.ToString());
            try
            {
                connection.Open();
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        private static void MoveIfPresent(string source, string destination)
        {
            string root = Path.GetFullPath(AppPaths.DataFolderPath);
            string pending = Path.GetFullPath(PendingFolder);
            string? sourceParent = Path.GetDirectoryName(Path.GetFullPath(source));
            string? destinationParent = Path.GetDirectoryName(Path.GetFullPath(destination));
            if (!((string.Equals(sourceParent, root, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(destinationParent, pending, StringComparison.OrdinalIgnoreCase)) ||
                  (string.Equals(sourceParent, pending, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(destinationParent, root, StringComparison.OrdinalIgnoreCase))))
            {
                throw new IOException("Die Datei liegt außerhalb des Reset-Bereichs.");
            }
            if (GetAttributes(source) is not { } attributes) return;
            if ((attributes & FileAttributes.Directory) != 0) Directory.Move(source, destination);
            else File.Move(source, destination);
        }

        private static void DeleteWithoutFollowingLinks(string path)
        {
            if (GetAttributes(path) is not { } attributes) return;
            if ((attributes & FileAttributes.Directory) != 0)
            {
                if ((attributes & FileAttributes.ReparsePoint) == 0)
                {
                    foreach (string child in Directory.EnumerateFileSystemEntries(path)) DeleteWithoutFollowingLinks(child);
                }
                Directory.Delete(path);
            }
            else
            {
                if ((attributes & (FileAttributes.ReadOnly | FileAttributes.ReparsePoint)) == FileAttributes.ReadOnly)
                {
                    File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
                }
                File.Delete(path);
            }
        }

        private static FileAttributes? GetAttributes(string path)
        {
            try { return File.GetAttributes(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private static FileStream OpenShared() => new(SessionFile, FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read);

        private static FileStream OpenExclusive()
        {
            try { return new FileStream(SessionFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException error) when ((error.HResult & 0xFFFF) == 32)
            {
                throw new InvalidOperationException("Schließe alle weiteren geöffneten Fenster der App und versuche es erneut.", error);
            }
        }

        private static void WithSessionGate(Action action)
        {
            string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(AppPaths.DataFolderPath).ToUpperInvariant())));
            using Mutex gate = new(false, $"Local\\TherapieTerminPlaner-Reset-{key}");
            try { gate.WaitOne(); }
            catch (AbandonedMutexException) { }
            try { action(); }
            finally { gate.ReleaseMutex(); }
        }
    }
}
