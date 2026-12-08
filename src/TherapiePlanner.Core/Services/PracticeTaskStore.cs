using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TherapiePlanner
{
    public class PracticeTaskStore
    {
        private readonly string _databasePath;

        public PracticeTaskStore()
            : this(AppPaths.DatabaseFilePath)
        {
        }

        public PracticeTaskStore(string databasePath)
        {
            _databasePath = databasePath;
            EnsureDatabase();
        }

        public List<PracticeTask> LoadOpenTasks()
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = """
                SELECT t.Id, t.PracticeId, COALESCE(p.Name, '') AS PracticeName, t.Type, t.Title, t.Description,
                       t.Status, t.Channel, t.DueAt, t.CreatedAt, t.CompletedAt, t.PriorityBase,
                       t.PriorityComputed, t.DisplayLane, t.ColorKey, t.IsAutomated, t.IsFollowUp,
                       t.Source, t.CalendarExportEnabled, t.CalendarExportedAt, t.CalendarUid,
                       t.CalendarSequence, t.DurationMinutes, t.CalendarTitle, t.CalendarDescription, t.Notes
                FROM Tasks t
                LEFT JOIN Practices p ON p.Id = t.PracticeId
                WHERE t.Status NOT IN ('Erledigt', 'Abgebrochen')
                ORDER BY t.PriorityComputed DESC, t.DueAt IS NULL, t.DueAt, p.Name COLLATE NOCASE;
                """;

            using SqliteDataReader reader = command.ExecuteReader();
            List<PracticeTask> tasks = new();

            while (reader.Read())
            {
                tasks.Add(ReadTask(reader));
            }

            return tasks;
        }

        public List<PracticeTask> LoadTasksForDateRange(DateTime fromDate, DateTime toDate)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = """
                SELECT t.Id, t.PracticeId, COALESCE(p.Name, '') AS PracticeName, t.Type, t.Title, t.Description,
                       t.Status, t.Channel, t.DueAt, t.CreatedAt, t.CompletedAt, t.PriorityBase,
                       t.PriorityComputed, t.DisplayLane, t.ColorKey, t.IsAutomated, t.IsFollowUp,
                       t.Source, t.CalendarExportEnabled, t.CalendarExportedAt, t.CalendarUid,
                       t.CalendarSequence, t.DurationMinutes, t.CalendarTitle, t.CalendarDescription, t.Notes
                FROM Tasks t
                LEFT JOIN Practices p ON p.Id = t.PracticeId
                WHERE t.Status NOT IN ('Erledigt', 'Abgebrochen')
                  AND t.DueAt IS NOT NULL
                  AND date(t.DueAt) >= date($fromDate)
                  AND date(t.DueAt) <= date($toDate)
                ORDER BY t.DisplayLane, t.PriorityComputed DESC, p.Name COLLATE NOCASE;
                """;

            command.Parameters.AddWithValue("$fromDate", FormatDate(fromDate));
            command.Parameters.AddWithValue("$toDate", FormatDate(toDate));

            using SqliteDataReader reader = command.ExecuteReader();
            List<PracticeTask> tasks = new();

            while (reader.Read())
            {
                tasks.Add(ReadTask(reader));
            }

            return tasks;
        }

        public bool HasOpenTask(string practiceId, string type)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = """
                SELECT COUNT(*)
                FROM Tasks
                WHERE PracticeId = $practiceId
                  AND Type = $type
                  AND Status NOT IN ('Erledigt', 'Abgebrochen');
                """;

            command.Parameters.AddWithValue("$practiceId", practiceId);
            command.Parameters.AddWithValue("$type", type);

            return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
        }

        public bool AddIfNoOpenTask(PracticeTask task)
        {
            NormalizeTask(task);

            if (string.IsNullOrWhiteSpace(task.PracticeId) || string.IsNullOrWhiteSpace(task.Type))
            {
                return false;
            }

            return WriteTask(task, onlyIfNew: true);
        }

        public int CancelAutomaticNoResponseTask(string practiceId, DateTime now)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                UPDATE Tasks SET Status = $cancelled, CompletedAt = $now
                WHERE PracticeId = $practice AND Type = $type AND IsAutomated = 1
                  AND Status IN ($open, $waiting);
                """;
            command.Parameters.AddWithValue("$practice", practiceId);
            command.Parameters.AddWithValue("$type", PracticeTaskTypes.FollowUpNoResponse);
            command.Parameters.AddWithValue("$now", FormatDateTime(now));
            command.Parameters.AddWithValue("$cancelled", PracticeTaskStatus.Cancelled);
            command.Parameters.AddWithValue("$open", PracticeTaskStatus.Open);
            command.Parameters.AddWithValue("$waiting", PracticeTaskStatus.Waiting);
            return command.ExecuteNonQuery();
        }

        internal (bool Updated, bool CancelledCallback) CorrectPhoneConfirmation(
            string practiceId, string historyId, bool cancelCallback, DateTime now)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteTransaction transaction = connection.BeginTransaction();
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE Tasks SET Title = $title, Channel = 'Telefon'
                WHERE Id = $id AND PracticeId = $practice AND Source = $source
                  AND Type = $type AND Channel = 'Mail' AND Status IN ($open, $waiting);
                """;
            command.Parameters.AddWithValue("$id", $"{historyId}-{PracticeTaskTypes.ConfirmAppointment}");
            command.Parameters.AddWithValue("$title", PracticeMailTaskService.PhoneConfirmationTitle);
            command.Parameters.AddWithValue("$practice", practiceId);
            command.Parameters.AddWithValue("$source", PracticeMailTaskService.Source);
            command.Parameters.AddWithValue("$type", PracticeTaskTypes.ConfirmAppointment);
            command.Parameters.AddWithValue("$open", PracticeTaskStatus.Open);
            command.Parameters.AddWithValue("$waiting", PracticeTaskStatus.Waiting);
            bool updated = command.ExecuteNonQuery() > 0;
            bool cancelledCallback = false;
            if (updated && cancelCallback)
            {
                command.CommandText = """
                    UPDATE Tasks SET Status = $cancelled, CompletedAt = $now
                    WHERE Id = $id AND PracticeId = $practice AND Source = $source
                      AND Type = $type AND Status IN ($open, $waiting);
                    """;
                command.Parameters["$id"].Value = $"{historyId}-{PracticeTaskTypes.PhoneCallback}";
                command.Parameters["$type"].Value = PracticeTaskTypes.PhoneCallback;
                command.Parameters.AddWithValue("$cancelled", PracticeTaskStatus.Cancelled);
                command.Parameters.AddWithValue("$now", FormatDateTime(now));
                cancelledCallback = command.ExecuteNonQuery() > 0;
            }
            transaction.Commit();
            return (updated, cancelledCallback);
        }

        public bool OpenCallbackAfterDocumentReceipt(string practiceId, DateTime now)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                UPDATE Tasks SET Status = $open, DueAt = $date,
                    Description = 'Die Praxis hat den Eingang der Unterlagen bestätigt. Bitte zur Terminabsprache anrufen.'
                WHERE PracticeId = $practice AND Type = $type AND Source = $source
                  AND Status = $waiting AND DueAt IS NULL;
                """;
            command.Parameters.AddWithValue("$practice", practiceId);
            command.Parameters.AddWithValue("$type", PracticeTaskTypes.PhoneCallback);
            command.Parameters.AddWithValue("$source", PracticeMailTaskService.Source);
            command.Parameters.AddWithValue("$open", PracticeTaskStatus.Open);
            command.Parameters.AddWithValue("$waiting", PracticeTaskStatus.Waiting);
            command.Parameters.AddWithValue("$date", FormatDate(now.Date));
            return command.ExecuteNonQuery() > 0;
        }

        public int CancelOpenFirstContactMailTasksForContactedPractices()
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = """
                UPDATE Tasks
                SET Status = $cancelled,
                    CompletedAt = $completedAt,
                    Notes = trim(
                        COALESCE(NULLIF(Notes, ''), '') ||
                        CASE WHEN COALESCE(NULLIF(Notes, ''), '') = '' THEN '' ELSE char(13) || char(10) END ||
                        $note
                    )
                WHERE Type = $type
                  AND Status NOT IN ($done, $cancelled)
                  AND PracticeId IN (
                      SELECT Id
                      FROM Practices
                      WHERE COALESCE(NULLIF(ErsteAnfrageAm, ''), '') <> ''
                         OR COALESCE(NULLIF(LetzteAnfrageAm, ''), '') <> ''
                         OR COALESCE(NULLIF(LetzteAntwortAm, ''), '') <> ''
                         OR Status IN (
                            'Angefragt',
                            'Warteliste',
                            'Antwort erhalten',
                            'Termin möglich',
                            'Unterlagen nötig',
                            'Rückruf nötig',
                            'Wiedervorlage'
                         )
                  );
                """;

            command.Parameters.AddWithValue("$cancelled", PracticeTaskStatus.Cancelled);
            command.Parameters.AddWithValue("$completedAt", FormatDateTime(DateTime.Now));
            command.Parameters.AddWithValue("$note", DateTime.Now.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture) + ": Fälschlich neu erzeugte Erstkontakt-Mail-Aufgabe bereinigt.");
            command.Parameters.AddWithValue("$type", PracticeTaskTypes.FirstContactMail);
            command.Parameters.AddWithValue("$done", PracticeTaskStatus.Done);

            return command.ExecuteNonQuery();
        }

        public int ClearAllTasks()
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = "DELETE FROM Tasks;";
            return command.ExecuteNonQuery();
        }

        public void DeleteTask(string taskId)
        {
            if (string.IsNullOrWhiteSpace(taskId))
            {
                return;
            }

            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();

            command.CommandText = "DELETE FROM Tasks WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", taskId);
            command.ExecuteNonQuery();
        }

        internal int PromoteExpiredCallbackWaits(DateTime now, int waitDays)
        {
            DateTime cutoff = now.AddDays(-Math.Clamp(waitDays, 1, 365));
            using SqliteConnection connection = OpenConnection();
            using SqliteTransaction transaction = connection.BeginTransaction();
            using SqliteCommand find = connection.CreateCommand();
            find.Transaction = transaction;
            find.CommandText = """
                SELECT Id, PracticeId, CreatedAt, Description, PhoneGuideNote
                FROM Tasks
                WHERE Type = $waitingType AND Status = $waiting AND CreatedAt <= $cutoff;
                """;
            find.Parameters.AddWithValue("$waitingType", PracticeTaskTypes.AwaitPracticeCall);
            find.Parameters.AddWithValue("$waiting", PracticeTaskStatus.Waiting);
            find.Parameters.AddWithValue("$cutoff", FormatDateTime(cutoff));
            List<(string Id, string PracticeId, DateTime Since, string Description, string SavedNote)> expired = [];
            using (SqliteDataReader reader = find.ExecuteReader())
            {
                while (reader.Read())
                {
                    if (ReadNullableDateTime(reader, "CreatedAt") is { } since)
                        expired.Add((reader.GetString(0), reader.GetString(1), since, reader.GetString(3), reader.GetString(4)));
                }
            }
            foreach (var task in expired)
            {
                string description = CallbackWaitWorkflow.Describe(task.Since, CallbackWaitWorkflow.Deadline(task.Since, waitDays));
                string note = string.Join("\r\n\r\n", new[] { description, task.Description.Trim(), task.SavedNote.Trim() }
                    .Where(text => text.Length > 0).Distinct(StringComparer.Ordinal));
                using SqliteCommand update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText = """
                    UPDATE Tasks
                    SET Type = $type, Title = 'Telefonischer Rückruf', Description = $description, Status = $open,
                        DueAt = $due, Channel = 'Telefon', PriorityBase = 75, PriorityComputed = 85, DisplayLane = 4,
                        ColorKey = 'PhoneCallback', IsAutomated = 0, IsFollowUp = 1, Source = $source, PhoneGuideNote = $note
                    WHERE Id = $id;

                    UPDATE Practices
                    SET NaechsteAktion = 'Telefonischer Rückruf', WiedervorlageAm = $dateText, UpdatedAt = CURRENT_TIMESTAMP
                    WHERE Id = $practiceId AND NaechsteAktion = 'Auf Rückruf warten';
                    """;
                update.Parameters.AddWithValue("$type", PracticeTaskTypes.PhoneCallback);
                update.Parameters.AddWithValue("$description", description);
                update.Parameters.AddWithValue("$open", PracticeTaskStatus.Open);
                update.Parameters.AddWithValue("$due", FormatDate(now));
                update.Parameters.AddWithValue("$source", CallbackWaitWorkflow.ExpiredSource);
                update.Parameters.AddWithValue("$note", note);
                update.Parameters.AddWithValue("$id", task.Id);
                update.Parameters.AddWithValue("$practiceId", task.PracticeId);
                update.Parameters.AddWithValue("$dateText", DateTextFormatter.FormatDate(now));
                update.ExecuteNonQuery();
            }
            transaction.Commit();
            return expired.Count;
        }

        internal string LoadPhoneGuideNote(string taskId)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT PhoneGuideNote FROM Tasks WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", taskId);
            return command.ExecuteScalar() as string ?? "";
        }

        internal void SavePhoneGuideNote(string taskId, string note)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                UPDATE Tasks SET PhoneGuideNote = $note
                WHERE Id = $id AND Status NOT IN ('Erledigt', 'Abgebrochen');
                """;
            command.Parameters.AddWithValue("$id", taskId);
            command.Parameters.AddWithValue("$note", note);
            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException("Die Aufgabe ist nicht mehr offen.");
            }
        }

        internal AppointmentPreparation LoadAppointmentPreparation(string taskId)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT AttendancePreparation FROM Tasks WHERE Id = $id AND Type = $type;";
            command.Parameters.AddWithValue("$id", taskId);
            command.Parameters.AddWithValue("$type", PracticeTaskTypes.AttendAppointment);
            return command.ExecuteScalar() is string { Length: > 0 } json
                ? JsonSerializer.Deserialize<AppointmentPreparation>(json) ?? new()
                : new();
        }

        internal void SaveAppointmentPreparation(string taskId, AppointmentPreparation preparation)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                UPDATE Tasks SET AttendancePreparation = $preparation
                WHERE Id = $id AND Type = $type AND Status NOT IN ('Erledigt', 'Abgebrochen');
                """;
            command.Parameters.AddWithValue("$id", taskId);
            command.Parameters.AddWithValue("$type", PracticeTaskTypes.AttendAppointment);
            command.Parameters.AddWithValue("$preparation", JsonSerializer.Serialize(preparation));
            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException("Der Termin ist nicht mehr offen.");
            }
        }

        internal int CompleteWaitingForPracticeMail(string practiceId, DateTime receivedAt, DateTime now)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                UPDATE Tasks SET Status = $done, CompletedAt = $completedAt
                WHERE PracticeId = $practiceId AND Type = $type AND Status = $waiting
                  AND CreatedAt <= $receivedAt;
                """;
            command.Parameters.AddWithValue("$done", PracticeTaskStatus.Done);
            command.Parameters.AddWithValue("$completedAt", FormatDateTime(now));
            command.Parameters.AddWithValue("$practiceId", practiceId);
            command.Parameters.AddWithValue("$type", PracticeTaskTypes.AwaitPracticeMail);
            command.Parameters.AddWithValue("$waiting", PracticeTaskStatus.Waiting);
            command.Parameters.AddWithValue("$receivedAt", FormatDateTime(receivedAt));
            return command.ExecuteNonQuery();
        }

        internal FileStream LockDocumentDispatch()
        {
            try
            {
                return new FileStream(_databasePath + ".documents.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException error)
            {
                throw new InvalidOperationException("Der Unterlagenversand wird bereits bearbeitet oder konnte nicht gesperrt werden.", error);
            }
        }

        internal string LoadDocumentDispatch(string taskId)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT DocumentDispatch FROM Tasks WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", taskId);
            return command.ExecuteScalar() as string ?? "";
        }

        internal void SaveDocumentDispatch(string taskId, string previous, string current)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = """
                UPDATE Tasks SET DocumentDispatch = $current
                WHERE Id = $id AND DocumentDispatch = $previous
                  AND Status NOT IN ('Erledigt', 'Abgebrochen');
                """;
            command.Parameters.AddWithValue("$id", taskId);
            command.Parameters.AddWithValue("$previous", previous);
            command.Parameters.AddWithValue("$current", current);
            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException("Die Aufgabe wurde inzwischen geändert. Öffne sie erneut.");
            }
        }

        internal void CompleteDocumentDispatch(PracticeTask task, string dispatch, PracticeTask? followUp) =>
            CompleteDispatch(task, dispatch, followUp == null ? [] : [followUp]);

        internal void CompleteDispatch(PracticeTask task, string dispatch, IReadOnlyList<PracticeTask> followUps) =>
            CompleteTask(task, dispatch, followUps, null);

        internal void CompletePhoneCallback(PracticeTask task, PhoneCallbackCompletion result) =>
            CompleteTask(task, "", result.FollowUps, result);

        private void CompleteTask(PracticeTask task, string dispatch, IReadOnlyList<PracticeTask> followUps,
            PhoneCallbackCompletion? phoneResult)
        {
            using SqliteConnection connection = OpenConnection();
            using SqliteTransaction transaction = connection.BeginTransaction();
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE Tasks
                SET Status = 'Erledigt', CompletedAt = $now, DocumentDispatch = ''
                WHERE Id = $id AND DocumentDispatch = $dispatch
                  AND Status NOT IN ('Erledigt', 'Abgebrochen');
                """;
            command.Parameters.AddWithValue("$id", task.Id);
            command.Parameters.AddWithValue("$dispatch", dispatch);
            command.Parameters.AddWithValue("$now", FormatDateTime(DateTime.Now));
            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException("Die Aufgabe wurde inzwischen geändert. Öffne sie erneut.");
            }
            foreach (PracticeTask followUp in followUps)
            {
                if (phoneResult?.WaitingTime != null &&
                    followUp.Type is PracticeTaskTypes.FollowUpWaitingList or PracticeTaskTypes.PhoneCallback)
                {
                    if (!RescheduleWaitingListFollowUp(connection, transaction, followUp))
                    {
                        WriteTask(connection, followUp, false, transaction);
                    }
                    continue;
                }
                bool onlyIfNew = phoneResult != null || followUp.Type is PracticeTaskTypes.SendDocuments or PracticeTaskTypes.PhoneCallback;
                WriteTask(connection, followUp, onlyIfNew, transaction);
            }
            if (phoneResult != null)
            {
                RecordPhoneCallbackResult(connection, transaction, task.PracticeId, phoneResult);
            }
            transaction.Commit();
        }

        private static bool RescheduleWaitingListFollowUp(SqliteConnection connection, SqliteTransaction transaction, PracticeTask followUp)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE Tasks
                SET DueAt = $due, Description = $description, PriorityComputed = PriorityBase + $dueBonus
                WHERE Id = (
                    SELECT Id FROM Tasks
                    WHERE PracticeId = $practiceId AND Type = $type AND Title = $title
                      AND Status NOT IN ('Erledigt', 'Abgebrochen')
                    ORDER BY CreatedAt, Id
                    LIMIT 1
                );
                """;
            command.Parameters.AddWithValue("$due", FormatDate(followUp.DueAt!.Value));
            command.Parameters.AddWithValue("$description", followUp.Description);
            command.Parameters.AddWithValue("$dueBonus", CalculatePriority(followUp) - followUp.PriorityBase);
            command.Parameters.AddWithValue("$practiceId", followUp.PracticeId);
            command.Parameters.AddWithValue("$type", followUp.Type);
            command.Parameters.AddWithValue("$title", followUp.Title);
            return command.ExecuteNonQuery() != 0;
        }

        private static void RecordPhoneCallbackResult(SqliteConnection connection, SqliteTransaction transaction,
            string practiceId, PhoneCallbackCompletion result)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE Practices
                SET Status = COALESCE($status, Status),
                    NaechsteAktion = $next,
                    WiedervorlageAm = $due,
                    WartezeitOderTermin = COALESCE($waitingOrAppointment, WartezeitOderTermin),
                    Notizen = CASE WHEN trim(Notizen) = '' THEN $note ELSE Notizen || char(13, 10, 13, 10) || $note END,
                    UpdatedAt = CURRENT_TIMESTAMP
                WHERE Id = $practiceId;
                """;
            PracticeTask? next = result.FollowUps.FirstOrDefault();
            command.Parameters.AddWithValue("$status", (object?)result.Status ?? DBNull.Value);
            command.Parameters.AddWithValue("$next", next?.Title ?? result.NextAction);
            command.Parameters.AddWithValue("$due", next?.DueAt is { } due ? DateTextFormatter.FormatDate(due) : "");
            string? waitingOrAppointment = next is { Type: PracticeTaskTypes.AttendAppointment, DueAt: { } appointment }
                ? $"{appointment:dd.MM.yyyy HH:mm}" : result.WaitingTime;
            command.Parameters.AddWithValue("$waitingOrAppointment", (object?)waitingOrAppointment ?? DBNull.Value);
            command.Parameters.AddWithValue("$note", result.Note);
            command.Parameters.AddWithValue("$practiceId", practiceId);
            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException("Die Praxis für diesen Rückruf ist nicht mehr vorhanden.");
            }
        }

        public void Save(PracticeTask task) => WriteTask(task, onlyIfNew: false);

        private bool WriteTask(PracticeTask task, bool onlyIfNew)
        {
            using SqliteConnection connection = OpenConnection();
            return WriteTask(connection, task, onlyIfNew);
        }

        private bool WriteTask(SqliteConnection connection, PracticeTask task, bool onlyIfNew, SqliteTransaction? transaction = null)
        {
            NormalizeTask(task);
            using SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;

            command.CommandText = """
                INSERT INTO Tasks (
                    Id, PracticeId, Type, Title, Description, Status, Channel, DueAt, CreatedAt,
                    CompletedAt, PriorityBase, PriorityComputed, DisplayLane, ColorKey,
                    IsAutomated, IsFollowUp, Source, CalendarExportEnabled, CalendarExportedAt,
                    CalendarUid, CalendarSequence, DurationMinutes, CalendarTitle,
                    CalendarDescription, Notes
                )
                SELECT
                    $id, $practiceId, $type, $title, $description, $status, $channel, $dueAt, $createdAt,
                    $completedAt, $priorityBase, $priorityComputed, $displayLane, $colorKey,
                    $isAutomated, $isFollowUp, $source, $calendarExportEnabled, $calendarExportedAt,
                    $calendarUid, $calendarSequence, $durationMinutes, $calendarTitle,
                    $calendarDescription, $notes
                WHERE $onlyIfNew = 0 OR NOT EXISTS (
                    SELECT 1 FROM Tasks
                    WHERE Id = $id OR (PracticeId = $practiceId AND Type = $type AND Status NOT IN ('Erledigt', 'Abgebrochen'))
                )
                ON CONFLICT(Id) DO UPDATE SET
                    PracticeId = excluded.PracticeId,
                    Type = excluded.Type,
                    Title = excluded.Title,
                    Description = excluded.Description,
                    Status = excluded.Status,
                    Channel = excluded.Channel,
                    DueAt = excluded.DueAt,
                    CompletedAt = excluded.CompletedAt,
                    PriorityBase = excluded.PriorityBase,
                    PriorityComputed = excluded.PriorityComputed,
                    DisplayLane = excluded.DisplayLane,
                    ColorKey = excluded.ColorKey,
                    IsAutomated = excluded.IsAutomated,
                    IsFollowUp = excluded.IsFollowUp,
                    Source = excluded.Source,
                    CalendarExportEnabled = excluded.CalendarExportEnabled,
                    CalendarExportedAt = excluded.CalendarExportedAt,
                    CalendarUid = excluded.CalendarUid,
                    CalendarSequence = excluded.CalendarSequence,
                    DurationMinutes = excluded.DurationMinutes,
                    CalendarTitle = excluded.CalendarTitle,
                    CalendarDescription = excluded.CalendarDescription,
                    Notes = excluded.Notes;
                """;

            AddParameters(command, task);
            command.Parameters.AddWithValue("$onlyIfNew", onlyIfNew ? 1 : 0);
            return command.ExecuteNonQuery() > 0;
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

                CREATE TABLE IF NOT EXISTS Tasks (
                    Id TEXT PRIMARY KEY,
                    PracticeId TEXT NOT NULL,
                    Type TEXT NOT NULL DEFAULT '',
                    Title TEXT NOT NULL DEFAULT '',
                    Description TEXT NOT NULL DEFAULT '',
                    Status TEXT NOT NULL DEFAULT 'Offen',
                    Channel TEXT NOT NULL DEFAULT '',
                    DueAt TEXT NULL,
                    CreatedAt TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    CompletedAt TEXT NULL,
                    PriorityBase INTEGER NOT NULL DEFAULT 0,
                    PriorityComputed INTEGER NOT NULL DEFAULT 0,
                    DisplayLane INTEGER NOT NULL DEFAULT 99,
                    ColorKey TEXT NOT NULL DEFAULT '',
                    IsAutomated INTEGER NOT NULL DEFAULT 0,
                    IsFollowUp INTEGER NOT NULL DEFAULT 0,
                    Source TEXT NOT NULL DEFAULT '',
                    CalendarExportEnabled INTEGER NOT NULL DEFAULT 0,
                    CalendarExportedAt TEXT NULL,
                    CalendarUid TEXT NOT NULL DEFAULT '',
                    CalendarSequence INTEGER NOT NULL DEFAULT 0,
                    DurationMinutes INTEGER NOT NULL DEFAULT 30,
                    CalendarTitle TEXT NOT NULL DEFAULT '',
                    CalendarDescription TEXT NOT NULL DEFAULT '',
                    Notes TEXT NOT NULL DEFAULT '',
                    PhoneGuideNote TEXT NOT NULL DEFAULT '',
                    AttendancePreparation TEXT NOT NULL DEFAULT '',
                    DocumentDispatch TEXT NOT NULL DEFAULT '',
                    FOREIGN KEY (PracticeId) REFERENCES Practices(Id) ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS IX_Tasks_PracticeTypeStatus ON Tasks(PracticeId, Type, Status);
                CREATE INDEX IF NOT EXISTS IX_Tasks_DueAt ON Tasks(DueAt);
                CREATE INDEX IF NOT EXISTS IX_Tasks_DisplayLane ON Tasks(DisplayLane);
                """;

            command.ExecuteNonQuery();

            EnsureTaskTextColumn(connection, "PhoneGuideNote");
            EnsureTaskTextColumn(connection, "AttendancePreparation");
            EnsureTaskTextColumn(connection, "DocumentDispatch");
        }

        private static void EnsureTaskTextColumn(SqliteConnection connection, string columnName)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Tasks') WHERE name = $name;";
            command.Parameters.AddWithValue("$name", columnName);
            if (Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
            {
                using SqliteTransaction migration = connection.BeginTransaction(deferred: false);
                command.Transaction = migration;
                if (Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) == 0)
                {
                    command.CommandText = $"ALTER TABLE Tasks ADD COLUMN {columnName} TEXT NOT NULL DEFAULT '';";
                    command.Parameters.Clear();
                    command.ExecuteNonQuery();
                }
                migration.Commit();
            }
        }

        private SqliteConnection OpenConnection()
        {
            SqliteConnection connection = new($"Data Source={_databasePath}");
            connection.Open();
            return connection;
        }

        private void AddParameters(SqliteCommand command, PracticeTask task)
        {
            command.Parameters.AddWithValue("$id", task.Id);
            command.Parameters.AddWithValue("$practiceId", task.PracticeId);
            command.Parameters.AddWithValue("$type", task.Type);
            command.Parameters.AddWithValue("$title", task.Title);
            command.Parameters.AddWithValue("$description", task.Description);
            command.Parameters.AddWithValue("$status", task.Status);
            command.Parameters.AddWithValue("$channel", task.Channel);
            object dueAt = task.DueAt is not DateTime date ? DBNull.Value :
                task.Type == PracticeTaskTypes.AttendAppointment ? FormatDateTime(date) : FormatDate(date);
            command.Parameters.AddWithValue("$dueAt", dueAt);
            command.Parameters.AddWithValue("$createdAt", FormatDateTime(task.CreatedAt));
            command.Parameters.AddWithValue("$completedAt", task.CompletedAt.HasValue ? FormatDateTime(task.CompletedAt.Value) : DBNull.Value);
            command.Parameters.AddWithValue("$priorityBase", task.PriorityBase);
            command.Parameters.AddWithValue("$priorityComputed", task.PriorityComputed);
            command.Parameters.AddWithValue("$displayLane", task.DisplayLane);
            command.Parameters.AddWithValue("$colorKey", task.ColorKey);
            command.Parameters.AddWithValue("$isAutomated", task.IsAutomated ? 1 : 0);
            command.Parameters.AddWithValue("$isFollowUp", task.IsFollowUp ? 1 : 0);
            command.Parameters.AddWithValue("$source", task.Source);
            command.Parameters.AddWithValue("$calendarExportEnabled", task.CalendarExportEnabled ? 1 : 0);
            command.Parameters.AddWithValue("$calendarExportedAt", task.CalendarExportedAt.HasValue ? FormatDateTime(task.CalendarExportedAt.Value) : DBNull.Value);
            command.Parameters.AddWithValue("$calendarUid", task.CalendarUid);
            command.Parameters.AddWithValue("$calendarSequence", task.CalendarSequence);
            command.Parameters.AddWithValue("$durationMinutes", task.DurationMinutes);
            command.Parameters.AddWithValue("$calendarTitle", task.CalendarTitle);
            command.Parameters.AddWithValue("$calendarDescription", task.CalendarDescription);
            command.Parameters.AddWithValue("$notes", task.Notes);
        }

        private PracticeTask ReadTask(SqliteDataReader reader)
        {
            PracticeTask task = new()
            {
                Id = ReadString(reader, "Id"),
                PracticeId = ReadString(reader, "PracticeId"),
                PracticeName = ReadString(reader, "PracticeName"),
                Type = ReadString(reader, "Type"),
                Title = ReadString(reader, "Title"),
                Description = ReadString(reader, "Description"),
                Status = ReadString(reader, "Status"),
                Channel = ReadString(reader, "Channel"),
                DueAt = ReadNullableDateTime(reader, "DueAt"),
                DueAtIncludesTime = ReadString(reader, "DueAt").Contains(':'),
                CreatedAt = ReadNullableDateTime(reader, "CreatedAt") ?? DateTime.Now,
                CompletedAt = ReadNullableDateTime(reader, "CompletedAt"),
                PriorityBase = ReadInt(reader, "PriorityBase"),
                PriorityComputed = ReadInt(reader, "PriorityComputed"),
                DisplayLane = ReadInt(reader, "DisplayLane"),
                ColorKey = ReadString(reader, "ColorKey"),
                IsAutomated = ReadBool(reader, "IsAutomated"),
                IsFollowUp = ReadBool(reader, "IsFollowUp"),
                Source = ReadString(reader, "Source"),
                CalendarExportEnabled = ReadBool(reader, "CalendarExportEnabled"),
                CalendarExportedAt = ReadNullableDateTime(reader, "CalendarExportedAt"),
                CalendarUid = ReadString(reader, "CalendarUid"),
                CalendarSequence = ReadInt(reader, "CalendarSequence"),
                DurationMinutes = ReadInt(reader, "DurationMinutes"),
                CalendarTitle = ReadString(reader, "CalendarTitle"),
                CalendarDescription = ReadString(reader, "CalendarDescription"),
                Notes = ReadString(reader, "Notes")
            };

            NormalizeTask(task);
            return task;
        }

        private static void NormalizeTask(PracticeTask task)
        {
            task.Id = string.IsNullOrWhiteSpace(task.Id) ? Guid.NewGuid().ToString("N") : task.Id.Trim();
            task.PracticeId = task.PracticeId?.Trim() ?? "";
            task.Type = task.Type?.Trim() ?? "";
            task.Title = task.Title?.Trim() ?? "";
            task.Description = task.Description?.Trim() ?? "";
            task.Status = string.IsNullOrWhiteSpace(task.Status) ? PracticeTaskStatus.Open : task.Status.Trim();
            task.Channel = task.Channel?.Trim() ?? "";
            task.ColorKey = task.ColorKey?.Trim() ?? "";
            task.Source = task.Source?.Trim() ?? "";
            task.CalendarUid = string.IsNullOrWhiteSpace(task.CalendarUid)
                ? task.Id + "@TherapieTerminPlaner" // bisherige Kennung, damit vorhandene Kalendereinträge aktualisiert statt doppelt angelegt werden
                : task.CalendarUid.Trim();
            task.CalendarTitle = string.IsNullOrWhiteSpace(task.CalendarTitle) ? task.Title : task.CalendarTitle.Trim();
            task.CalendarDescription = string.IsNullOrWhiteSpace(task.CalendarDescription) ? task.Description : task.CalendarDescription.Trim();
            task.Notes = task.Notes?.Trim() ?? "";
            task.PriorityComputed = CalculatePriority(task);
            task.DurationMinutes = task.DurationMinutes <= 0 ? 30 : task.DurationMinutes;
        }

        private static int CalculatePriority(PracticeTask task)
        {
            int priority = task.PriorityBase;

            if (task.DueAt.HasValue)
            {
                int daysUntilDue = (task.DueAt.Value.Date - DateTime.Today).Days;

                if (daysUntilDue < 0) priority += 20;
                else if (daysUntilDue == 0) priority += 10;
                else if (daysUntilDue <= 3) priority += 5;
            }

            return priority;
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

        private static bool ReadBool(SqliteDataReader reader, string name)
        {
            return ReadInt(reader, name) != 0;
        }

        private static DateTime? ReadNullableDateTime(SqliteDataReader reader, string name)
        {
            string value = ReadString(reader, name);

            return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime parsed)
                ? parsed
                : null;
        }

        private static string FormatDate(DateTime date)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static string FormatDateTime(DateTime date)
        {
            return date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }
    }
}
