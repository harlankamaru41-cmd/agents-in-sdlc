using System.Globalization;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Data;

public sealed class Database
{
    private readonly string _connectionString;

    public Database(string? databasePath = null)
    {
        if (databasePath is null)
        {
            var applicationDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HK92");
            Directory.CreateDirectory(applicationDirectory);
            databasePath = Path.Combine(applicationDirectory, "hk92.db");
        }
        else
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(databasePath));
            if (directory is not null)
            {
                Directory.CreateDirectory(directory);
            }
        }

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        }.ToString();
    }

    public SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    public void Initialize()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            CREATE TABLE IF NOT EXISTS Students (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL CHECK (length(trim(FullName)) > 0),
                StudentNumber TEXT NULL UNIQUE,
                Nisn TEXT NULL UNIQUE,
                DapodikAnggotaRombelId TEXT NULL,
                ParentWhatsApp TEXT NOT NULL DEFAULT '',
                IsActive INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0, 1)),
                CreatedAt TEXT NOT NULL DEFAULT (datetime('now')),
                UpdatedAt TEXT NOT NULL DEFAULT (datetime('now'))
            );

            CREATE TABLE IF NOT EXISTS SchoolProfile (
                Id INTEGER PRIMARY KEY CHECK (Id = 1),
                SchoolName TEXT NOT NULL DEFAULT '',
                Address TEXT NOT NULL DEFAULT '',
                TeacherName TEXT NOT NULL DEFAULT '',
                TeacherNip TEXT NOT NULL DEFAULT '',
                PrincipalName TEXT NOT NULL DEFAULT '',
                PrincipalNip TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS AcademicPeriods (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                AcademicYear TEXT NOT NULL,
                Semester TEXT NOT NULL CHECK (Semester IN ('Ganjil', 'Genap')),
                IsActive INTEGER NOT NULL DEFAULT 0 CHECK (IsActive IN (0, 1)),
                UNIQUE (AcademicYear, Semester)
            );
            CREATE UNIQUE INDEX IF NOT EXISTS IX_AcademicPeriods_Active
                ON AcademicPeriods(IsActive) WHERE IsActive = 1;

            CREATE TABLE IF NOT EXISTS Classrooms (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL COLLATE NOCASE UNIQUE,
                IsActive INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0, 1))
            );

            CREATE TABLE IF NOT EXISTS Subjects (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Name TEXT NOT NULL COLLATE NOCASE UNIQUE,
                IsActive INTEGER NOT NULL DEFAULT 1 CHECK (IsActive IN (0, 1))
            );

            CREATE TABLE IF NOT EXISTS Enrollments (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                StudentId INTEGER NOT NULL REFERENCES Students(Id),
                ClassroomId INTEGER NOT NULL REFERENCES Classrooms(Id),
                AcademicPeriodId INTEGER NOT NULL REFERENCES AcademicPeriods(Id),
                UNIQUE (StudentId, AcademicPeriodId),
                UNIQUE (StudentId, ClassroomId, AcademicPeriodId)
            );

            CREATE TABLE IF NOT EXISTS PeriodGradingSettings (
                AcademicPeriodId INTEGER PRIMARY KEY REFERENCES AcademicPeriods(Id),
                DailyWeight REAL NOT NULL CHECK (DailyWeight BETWEEN 0 AND 100),
                EarlySummativeWeight REAL NOT NULL CHECK (EarlySummativeWeight BETWEEN 0 AND 100),
                FinalSummativeWeight REAL NOT NULL CHECK (FinalSummativeWeight BETWEEN 0 AND 100),
                PassingScore REAL NOT NULL CHECK (PassingScore BETWEEN 0 AND 100),
                CHECK (abs(DailyWeight + EarlySummativeWeight + FinalSummativeWeight - 100) < 0.000001)
            );

            CREATE TABLE IF NOT EXISTS Grades (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                AcademicPeriodId INTEGER NOT NULL,
                ClassroomId INTEGER NOT NULL,
                SubjectId INTEGER NOT NULL REFERENCES Subjects(Id),
                StudentId INTEGER NOT NULL REFERENCES Students(Id),
                DailyAverage REAL NULL CHECK (DailyAverage IS NULL OR DailyAverage BETWEEN 0 AND 100),
                EarlySummative REAL NULL CHECK (EarlySummative IS NULL OR EarlySummative BETWEEN 0 AND 100),
                FinalSummative REAL NULL CHECK (FinalSummative IS NULL OR FinalSummative BETWEEN 0 AND 100),
                UpdatedAt TEXT NOT NULL DEFAULT (datetime('now')),
                UNIQUE (AcademicPeriodId, ClassroomId, SubjectId, StudentId),
                FOREIGN KEY (StudentId, ClassroomId, AcademicPeriodId)
                    REFERENCES Enrollments(StudentId, ClassroomId, AcademicPeriodId)
            );

            CREATE TABLE IF NOT EXISTS AssessmentScores (
                ScoreId INTEGER PRIMARY KEY AUTOINCREMENT,
                AcademicPeriodId INTEGER NOT NULL REFERENCES AcademicPeriods(Id),
                ClassroomId INTEGER NOT NULL REFERENCES Classrooms(Id),
                SubjectId INTEGER NOT NULL REFERENCES Subjects(Id),
                StudentId INTEGER NOT NULL REFERENCES Students(Id),
                AnggotaRombelId TEXT NULL,
                ComponentType TEXT NOT NULL CHECK (ComponentType IN ('TP', 'SAS')),
                ComponentIndex INTEGER NOT NULL CHECK (ComponentIndex >= 0),
                NumericScore INTEGER NOT NULL CHECK (NumericScore BETWEEN 0 AND 100),
                SourceType TEXT NOT NULL DEFAULT 'AutoSynthesized' CHECK (SourceType IN ('Manual', 'AutoSynthesized')),
                IsLocked INTEGER NOT NULL DEFAULT 0 CHECK (IsLocked IN (0, 1)),
                UpdatedAt TEXT NOT NULL DEFAULT (datetime('now')),
                UNIQUE (AcademicPeriodId, ClassroomId, SubjectId, StudentId, ComponentType, ComponentIndex)
            );

            CREATE TABLE IF NOT EXISTS LessonMeetings (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                AcademicPeriodId INTEGER NOT NULL REFERENCES AcademicPeriods(Id),
                ClassroomId INTEGER NOT NULL REFERENCES Classrooms(Id),
                SubjectId INTEGER NOT NULL REFERENCES Subjects(Id),
                MeetingDate TEXT NOT NULL,
                IsTeachingDay INTEGER NOT NULL DEFAULT 1 CHECK (IsTeachingDay IN (0, 1)),
                UNIQUE (AcademicPeriodId, ClassroomId, SubjectId, MeetingDate)
            );

            CREATE TABLE IF NOT EXISTS DailyScores (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                LessonMeetingId INTEGER NOT NULL REFERENCES LessonMeetings(Id),
                StudentId INTEGER NOT NULL REFERENCES Students(Id),
                Score REAL NOT NULL CHECK (Score BETWEEN 0 AND 100),
                UpdatedAt TEXT NOT NULL DEFAULT (datetime('now')),
                UNIQUE (LessonMeetingId, StudentId)
            );

            CREATE TABLE IF NOT EXISTS AppSettings (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL DEFAULT ''
            );

            CREATE TABLE IF NOT EXISTS LessonPlans (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                AcademicPeriodId INTEGER NULL REFERENCES AcademicPeriods(Id) ON DELETE SET NULL,
                ClassroomName TEXT NOT NULL,
                SubjectName TEXT NOT NULL,
                Phase TEXT NOT NULL DEFAULT '',
                Topic TEXT NOT NULL,
                Duration TEXT NOT NULL DEFAULT '2 x 35 menit',
                LearningObjectives TEXT NOT NULL DEFAULT '',
                ContentMarkdown TEXT NOT NULL,
                CreatedAt TEXT NOT NULL DEFAULT (datetime('now', 'localtime')),
                UpdatedAt TEXT NOT NULL DEFAULT (datetime('now', 'localtime'))
            );

            INSERT INTO Subjects (Name)
            SELECT defaultSubjects.Name
            FROM (
                SELECT 'IPAS' AS Name
                UNION ALL SELECT 'Matematika'
                UNION ALL SELECT 'Bahasa Indonesia'
                UNION ALL SELECT 'Pendidikan Pancasila'
            ) AS defaultSubjects
            WHERE NOT EXISTS (SELECT 1 FROM Subjects);
            """;
        command.ExecuteNonQuery();

        EnsureStudentColumn(connection, "ParentWhatsApp", "TEXT NOT NULL DEFAULT ''");
        EnsureStudentColumn(connection, "DapodikAnggotaRombelId", "TEXT NULL");
    }

    private static void EnsureStudentColumn(SqliteConnection connection, string targetColumnName, string columnDefinition)
    {
        using var checkCmd = connection.CreateCommand();
        checkCmd.CommandText = "PRAGMA table_info(Students);";

        var hasColumn = false;
        using (var reader = checkCmd.ExecuteReader())
        {
            while (reader.Read())
            {
                var columnName = reader.GetString(1);
                if (string.Equals(columnName, targetColumnName, StringComparison.OrdinalIgnoreCase))
                {
                    hasColumn = true;
                    break;
                }
            }
        }

        if (!hasColumn)
        {
            using var alterCmd = connection.CreateCommand();
            alterCmd.CommandText = $"ALTER TABLE Students ADD COLUMN {targetColumnName} {columnDefinition};";
            alterCmd.ExecuteNonQuery();
        }
    }

    public string GetStudentParentWhatsApp(int studentId)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COALESCE(ParentWhatsApp, '') FROM Students WHERE Id = $id LIMIT 1;";
        command.Parameters.AddWithValue("$id", studentId);

        var result = command.ExecuteScalar();
        return result?.ToString() ?? string.Empty;
    }

    public void UpdateStudentParentWhatsApp(int studentId, string? phoneNumber)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            UPDATE Students
            SET ParentWhatsApp = $phone,
                UpdatedAt = datetime('now')
            WHERE Id = $id;
            """;
        command.Parameters.AddWithValue("$phone", phoneNumber?.Trim() ?? string.Empty);
        command.Parameters.AddWithValue("$id", studentId);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<DailyGradeRow> GetDailyGradeRowsForAnalysis(int? academicPeriodId, string classroomName, string subjectName)
    {
        var empty = new List<DailyGradeRow>();
        if (academicPeriodId is null || string.IsNullOrWhiteSpace(classroomName) || string.IsNullOrWhiteSpace(subjectName))
            return empty;

        using var connection = OpenConnection();
        int? classroomId = null;
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT Id FROM Classrooms WHERE Name = $name LIMIT 1;";
            cmd.Parameters.AddWithValue("$name", classroomName.Trim());
            var obj = cmd.ExecuteScalar();
            if (obj is not null && obj != DBNull.Value)
                classroomId = Convert.ToInt32(obj, CultureInfo.InvariantCulture);
        }

        int? subjectId = null;
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT Id FROM Subjects WHERE Name = $name LIMIT 1;";
            cmd.Parameters.AddWithValue("$name", subjectName.Trim());
            var obj = cmd.ExecuteScalar();
            if (obj is not null && obj != DBNull.Value)
                subjectId = Convert.ToInt32(obj, CultureInfo.InvariantCulture);
        }

        if (classroomId is null || subjectId is null)
            return empty;

        var meetingIds = new List<int>();
        var meetingDates = new List<DateOnly>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT Id, MeetingDate FROM LessonMeetings WHERE AcademicPeriodId = $p AND ClassroomId = $c AND SubjectId = $s AND IsTeachingDay = 1 ORDER BY MeetingDate ASC;";
            cmd.Parameters.AddWithValue("$p", academicPeriodId.Value);
            cmd.Parameters.AddWithValue("$c", classroomId.Value);
            cmd.Parameters.AddWithValue("$s", subjectId.Value);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (DateOnly.TryParse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                {
                    meetingIds.Add(reader.GetInt32(0));
                    meetingDates.Add(d);
                }
            }
        }

        if (meetingIds.Count == 0)
            return empty;

        var studentIds = new List<int>();
        var studentNames = new List<string>();
        var studentNumbers = new List<string?>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT s.Id, s.FullName, s.StudentNumber FROM Enrollments e INNER JOIN Students s ON s.Id = e.StudentId WHERE e.AcademicPeriodId = $p AND e.ClassroomId = $c AND s.IsActive = 1 ORDER BY s.FullName ASC;";
            cmd.Parameters.AddWithValue("$p", academicPeriodId.Value);
            cmd.Parameters.AddWithValue("$c", classroomId.Value);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                studentIds.Add(reader.GetInt32(0));
                studentNames.Add(reader.GetString(1));
                studentNumbers.Add(reader.IsDBNull(2) ? null : reader.GetString(2));
            }
        }

        var scoreMap = new Dictionary<string, decimal>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT ds.StudentId, ds.LessonMeetingId, ds.Score FROM DailyScores ds INNER JOIN LessonMeetings lm ON lm.Id = ds.LessonMeetingId WHERE lm.AcademicPeriodId = $p AND lm.ClassroomId = $c AND lm.SubjectId = $s AND lm.IsTeachingDay = 1;";
            cmd.Parameters.AddWithValue("$p", academicPeriodId.Value);
            cmd.Parameters.AddWithValue("$c", classroomId.Value);
            cmd.Parameters.AddWithValue("$s", subjectId.Value);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                scoreMap[reader.GetInt32(0) + "_" + reader.GetInt32(1)] = Convert.ToDecimal(reader.GetDouble(2), CultureInfo.InvariantCulture);
        }

        var result = new List<DailyGradeRow>(studentIds.Count);
        for (var i = 0; i < studentIds.Count; i++)
        {
            var dict = new Dictionary<DateOnly, decimal?>();
            var values = new List<decimal>();
            for (var m = 0; m < meetingIds.Count; m++)
            {
                var key = studentIds[i] + "_" + meetingIds[m];
                if (scoreMap.TryGetValue(key, out var val))
                {
                    dict[meetingDates[m]] = val;
                    values.Add(val);
                }
                else
                {
                    dict[meetingDates[m]] = null;
                }
            }

            decimal? avg = values.Count > 0 ? Math.Round(values.Average(), 2) : null;
            var formula = values.Count > 0 ? ("Rata-rata " + values.Count + " pertemuan") : "Belum ada nilai";
            result.Add(new DailyGradeRow(studentIds[i], studentNames[i], studentNumbers[i], dict, avg, values.Count, formula));
        }

        return result;
    }
}