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

        EnsureStudentWhatsAppColumn(connection);
    }

    private static void EnsureStudentWhatsAppColumn(SqliteConnection connection)
    {
        using var checkCmd = connection.CreateCommand();
        checkCmd.CommandText = "PRAGMA table_info(Students);";

        var hasColumn = false;
        using (var reader = checkCmd.ExecuteReader())
        {
            while (reader.Read())
            {
                var columnName = reader.GetString(1);
                if (string.Equals(columnName, "ParentWhatsApp", StringComparison.OrdinalIgnoreCase))
                {
                    hasColumn = true;
                    break;
                }
            }
        }

        if (!hasColumn)
        {
            using var alterCmd = connection.CreateCommand();
            alterCmd.CommandText = "ALTER TABLE Students ADD COLUMN ParentWhatsApp TEXT NOT NULL DEFAULT '';";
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
}
