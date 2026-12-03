using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Data
{
    public class DirectReportRepository
    {
        private readonly string _dbPath;

        public DirectReportRepository()
            : this(ResolveDefaultDatabasePath())
        {
        }

        public DirectReportRepository(string dbPath)
        {
            _dbPath = dbPath;
            EnsureSchemaAndSanitize();
        }

        private static string ResolveDefaultDatabasePath()
        {
            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HK92");
            Directory.CreateDirectory(appDataDir);
            return Path.Combine(appDataDir, "hk92.db");
        }

        private SqliteConnection OpenConnection()
        {
            string? dir = Path.GetDirectoryName(_dbPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var conn = new SqliteConnection($"Data Source={_dbPath};Foreign Keys=True");
            conn.Open();
            return conn;
        }

        private void EnsureSchemaAndSanitize()
        {
            using var conn = OpenConnection();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = """
                    CREATE TABLE IF NOT EXISTS DirectReportGrades (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        ClassroomName TEXT NOT NULL,
                        SubjectName TEXT NOT NULL,
                        SubjectCategory INTEGER NOT NULL DEFAULT 0,
                        SubjectOrder INTEGER NOT NULL DEFAULT 1,
                        AcademicYear TEXT NOT NULL,
                        Semester TEXT NOT NULL,
                        StudentLocalId INTEGER NOT NULL DEFAULT 0,
                        Nis TEXT NOT NULL DEFAULT '',
                        Nisn TEXT NOT NULL DEFAULT '',
                        StudentName TEXT NOT NULL,
                        FinalScore REAL NULL,
                        Predicate TEXT NOT NULL DEFAULT '-',
                        MasteredDescription TEXT NOT NULL DEFAULT '',
                        NeedsGuidanceDescription TEXT NOT NULL DEFAULT '',
                        CombinedReportDescription TEXT NOT NULL DEFAULT '',
                        IsManualDescription INTEGER NOT NULL DEFAULT 0,
                        UpdatedAt TEXT NOT NULL DEFAULT '',
                        LastUpdatedAt TEXT NOT NULL DEFAULT ''
                    );

                    CREATE TABLE IF NOT EXISTS DirectLearningObjectives (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        ClassroomName TEXT NOT NULL,
                        SubjectName TEXT NOT NULL,
                        Semester TEXT NOT NULL,
                        Code TEXT NOT NULL DEFAULT '',
                        Description TEXT NOT NULL,
                        IsSelected INTEGER NOT NULL DEFAULT 1
                    );

                    CREATE TABLE IF NOT EXISTS DirectHomeroomSummaries (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        ClassroomName TEXT NOT NULL,
                        AcademicYear TEXT NOT NULL,
                        Semester TEXT NOT NULL,
                        StudentLocalId INTEGER NOT NULL DEFAULT 0,
                        StudentName TEXT NOT NULL,
                        Nis TEXT NOT NULL DEFAULT '',
                        Nisn TEXT NOT NULL DEFAULT '',
                        Phase TEXT NOT NULL DEFAULT 'B',
                        CoCurricularNote TEXT NOT NULL DEFAULT '',
                        Extracurricular1Name TEXT NOT NULL DEFAULT '',
                        Extracurricular1Desc TEXT NOT NULL DEFAULT '',
                        Extracurricular2Name TEXT NOT NULL DEFAULT '',
                        Extracurricular2Desc TEXT NOT NULL DEFAULT '',
                        SickDays INTEGER NULL,
                        PermissionDays INTEGER NULL,
                        AbsentDays INTEGER NULL,
                        HomeroomNote TEXT NOT NULL DEFAULT '',
                        UpdatedAt TEXT NOT NULL DEFAULT ''
                    );

                    CREATE TABLE IF NOT EXISTS DirectReportSchoolMeta (
                        Id INTEGER PRIMARY KEY CHECK (Id = 1),
                        SchoolName TEXT NOT NULL DEFAULT '',
                        SchoolAddress TEXT NOT NULL DEFAULT '',
                        DefaultPhase TEXT NOT NULL DEFAULT 'B',
                        IssuePlaceAndDate TEXT NOT NULL DEFAULT '',
                        HomeroomTeacherName TEXT NOT NULL DEFAULT '',
                        HomeroomTeacherNip TEXT NOT NULL DEFAULT '',
                        PrincipalName TEXT NOT NULL DEFAULT '',
                        PrincipalNip TEXT NOT NULL DEFAULT ''
                    );
                    """;
                cmd.ExecuteNonQuery();
            }

            // Migrasi otomatis kolom jika tabel DirectReportGrades berasal dari versi sebelumnya
            EnsureColumnExists(conn, "DirectReportGrades", "SubjectCategory", "INTEGER NOT NULL DEFAULT 0");
            EnsureColumnExists(conn, "DirectReportGrades", "SubjectOrder", "INTEGER NOT NULL DEFAULT 1");
            EnsureColumnExists(conn, "DirectReportGrades", "StudentLocalId", "INTEGER NOT NULL DEFAULT 0");
            EnsureColumnExists(conn, "DirectReportGrades", "Nis", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectReportGrades", "Nisn", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectReportGrades", "FinalScore", "REAL NULL");
            EnsureColumnExists(conn, "DirectReportGrades", "Predicate", "TEXT NOT NULL DEFAULT '-'");
            EnsureColumnExists(conn, "DirectReportGrades", "MasteredDescription", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectReportGrades", "NeedsGuidanceDescription", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectReportGrades", "CombinedReportDescription", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectReportGrades", "IsManualDescription", "INTEGER NOT NULL DEFAULT 0");
            EnsureColumnExists(conn, "DirectReportGrades", "UpdatedAt", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectReportGrades", "LastUpdatedAt", "TEXT NOT NULL DEFAULT ''");

            // Migrasi otomatis kolom jika tabel DirectHomeroomSummaries berasal dari versi sebelumnya
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "StudentLocalId", "INTEGER NOT NULL DEFAULT 0");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "Nis", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "Nisn", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "Phase", "TEXT NOT NULL DEFAULT 'B'");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "CoCurricularNote", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "Extracurricular1Name", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "Extracurricular1Desc", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "Extracurricular2Name", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "Extracurricular2Desc", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "SickDays", "INTEGER NULL");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "PermissionDays", "INTEGER NULL");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "AbsentDays", "INTEGER NULL");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "HomeroomNote", "TEXT NOT NULL DEFAULT ''");
            EnsureColumnExists(conn, "DirectHomeroomSummaries", "UpdatedAt", "TEXT NOT NULL DEFAULT ''");

            using (var idxCmd = conn.CreateCommand())
            {
                idxCmd.CommandText = """
                    CREATE UNIQUE INDEX IF NOT EXISTS UX_DirectReportGrades_Key
                    ON DirectReportGrades (ClassroomName, SubjectName, AcademicYear, Semester, StudentName);

                    CREATE UNIQUE INDEX IF NOT EXISTS UX_DirectHomeroomSummaries_Key
                    ON DirectHomeroomSummaries (ClassroomName, AcademicYear, Semester, StudentName);
                    """;
                idxCmd.ExecuteNonQuery();
            }

            using var cleanCmd = conn.CreateCommand();
            cleanCmd.CommandText = """
                DELETE FROM DirectReportGrades
                WHERE FinalScore IS NULL
                   OR StudentName LIKE 'MURID BARU %'
                   OR StudentName LIKE 'MURID %'
                   OR StudentName LIKE '% Aktif%'
                   OR StudentName LIKE '% Islam%'
                   OR StudentName LIKE '% Kristen%'
                   OR StudentName LIKE '% Katolik%'
                   OR StudentName LIKE '% Hindu%'
                   OR StudentName LIKE '% Buddha%'
                   OR StudentName LIKE '%Kelas %'
                   OR StudentName LIKE '%LAPORAN DATA%';
                """;
            cleanCmd.ExecuteNonQuery();
        }

        private static void EnsureColumnExists(SqliteConnection conn, string tableName, string columnName, string columnDefinition)
        {
            using var infoCmd = conn.CreateCommand();
            infoCmd.CommandText = $"PRAGMA table_info({tableName});";
            using var r = infoCmd.ExecuteReader();
            while (r.Read())
            {
                string existingCol = r.IsDBNull(1) ? "" : r.GetString(1);
                if (string.Equals(existingCol, columnName, StringComparison.OrdinalIgnoreCase))
                    return;
            }
            r.Close();

            using var alterCmd = conn.CreateCommand();
            alterCmd.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
            alterCmd.ExecuteNonQuery();
        }

        public List<string> GetAvailableClassrooms()
        {
            var result = new List<string>();
            using var conn = OpenConnection();

            if (TableExists(conn, "Classrooms"))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT Name FROM Classrooms WHERE IsActive = 1 ORDER BY Name COLLATE NOCASE;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    string val = r.IsDBNull(0) ? "" : r.GetString(0).Trim();
                    if (!string.IsNullOrEmpty(val) && !result.Contains(val, StringComparer.OrdinalIgnoreCase))
                        result.Add(val);
                }
            }

            if (result.Count == 0)
                result.AddRange(new[] { "1", "2", "3", "4", "5", "6" });

            return result;
        }

        public List<string> GetConfiguredSubjectNames()
        {
            var list = new List<string>();
            using var conn = OpenConnection();

            if (TableExists(conn, "Subjects"))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT Name FROM Subjects WHERE IsActive = 1 ORDER BY Id ASC;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    string name = r.IsDBNull(0) ? "" : r.GetString(0).Trim();
                    if (!string.IsNullOrEmpty(name) && !list.Contains(name, StringComparer.OrdinalIgnoreCase))
                        list.Add(name);
                }
            }

            if (list.Count == 0)
            {
                list.AddRange(new[]
                {
                    "IPAS",
                    "Matematika",
                    "Bahasa Indonesia",
                    "Pendidikan Pancasila"
                });
            }

            return list;
        }

        public (string AcademicYear, string Semester, decimal Kktp) GetActivePeriodAndKktp()
        {
            string year = "2026/2027";
            string sem = "Ganjil";
            decimal kktp = 75m;

            using var conn = OpenConnection();
            if (TableExists(conn, "AcademicPeriods"))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT Id, AcademicYear, Semester FROM AcademicPeriods WHERE IsActive = 1 LIMIT 1;";
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    int periodId = r.GetInt32(0);
                    year = r.IsDBNull(1) ? year : r.GetString(1).Trim();
                    sem = r.IsDBNull(2) ? sem : r.GetString(2).Trim();
                    r.Close();

                    if (TableExists(conn, "PeriodGradingSettings"))
                    {
                        using var kCmd = conn.CreateCommand();
                        kCmd.CommandText = "SELECT PassingScore FROM PeriodGradingSettings WHERE AcademicPeriodId = @pid LIMIT 1;";
                        kCmd.Parameters.AddWithValue("@pid", periodId);
                        object? raw = kCmd.ExecuteScalar();
                        if (raw != null && raw != DBNull.Value)
                        {
                            decimal parsed = Convert.ToDecimal(raw);
                            if (parsed > 0 && parsed <= 100)
                                kktp = parsed;
                        }
                    }
                }
            }

            return (year, sem, kktp);
        }

        public List<(int StudentId, string Nis, string Nisn, string FullName, int GradedSubjectCount)> GetStudentsInClassroom(
            string classroomName,
            string academicYear,
            string semester)
        {
            var students = new List<(int LocalId, string Nis, string Nisn, string Name)>();
            using var conn = OpenConnection();

            string targetClass = classroomName.Trim();
            string classDigits = Regex.Replace(targetClass, @"[^0-9]", "");

            if (TableExists(conn, "Students") && TableExists(conn, "Classrooms") && TableExists(conn, "Enrollments"))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    SELECT DISTINCT s.Id,
                           COALESCE(s.StudentNumber, ''),
                           COALESCE(s.Nisn, ''),
                           s.FullName
                    FROM Enrollments e
                    INNER JOIN Students s ON s.Id = e.StudentId
                    INNER JOIN Classrooms c ON c.Id = e.ClassroomId
                    WHERE s.IsActive = 1
                      AND (
                          LOWER(TRIM(c.Name)) = LOWER(TRIM(@cls))
                          OR (@digits <> '' AND LOWER(TRIM(c.Name)) = LOWER('kelas ' || @digits))
                      )
                    ORDER BY s.FullName COLLATE NOCASE;
                    """;
                cmd.Parameters.AddWithValue("@cls", targetClass);
                cmd.Parameters.AddWithValue("@digits", classDigits);

                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    AddCleanUniqueStudent(students, r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3), targetClass);
                }
            }

            using (var gCmd = conn.CreateCommand())
            {
                gCmd.CommandText = """
                    SELECT DISTINCT StudentLocalId, Nis, Nisn, StudentName
                    FROM DirectReportGrades
                    WHERE LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls));
                    """;
                gCmd.Parameters.AddWithValue("@cls", targetClass);
                using var r = gCmd.ExecuteReader();
                while (r.Read())
                {
                    AddCleanUniqueStudent(
                        students,
                        r.GetInt32(0),
                        r.IsDBNull(1) ? "" : r.GetString(1),
                        r.IsDBNull(2) ? "" : r.GetString(2),
                        r.GetString(3),
                        targetClass);
                }
            }

            var countsByStudent = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            using (var cCmd = conn.CreateCommand())
            {
                cCmd.CommandText = """
                    SELECT StudentName, COUNT(DISTINCT SubjectName)
                    FROM DirectReportGrades
                    WHERE LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls))
                      AND AcademicYear = @year
                      AND Semester = @sem
                      AND FinalScore IS NOT NULL
                    GROUP BY StudentName;
                    """;
                cCmd.Parameters.AddWithValue("@cls", targetClass);
                cCmd.Parameters.AddWithValue("@year", academicYear.Trim());
                cCmd.Parameters.AddWithValue("@sem", semester.Trim());
                using var r = cCmd.ExecuteReader();
                while (r.Read())
                {
                    countsByStudent[r.GetString(0).Trim()] = r.GetInt32(1);
                }
            }

            return students
                .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .Select(s => (
                    s.LocalId,
                    s.Nis,
                    s.Nisn,
                    s.Name,
                    countsByStudent.TryGetValue(s.Name, out int cnt) ? cnt : 0
                ))
                .ToList();
        }

        public List<(int StudentId, string Nis, string Nisn, string FullName, string EnrolledClassroom)> GetAllMasterStudents()
        {
            var list = new List<(int StudentId, string Nis, string Nisn, string FullName, string EnrolledClassroom)>();
            using var conn = OpenConnection();

            if (!TableExists(conn, "Students"))
                return list;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT s.Id,
                       COALESCE(s.StudentNumber, ''),
                       COALESCE(s.Nisn, ''),
                       s.FullName,
                       COALESCE((
                           SELECT c.Name
                           FROM Enrollments e
                           INNER JOIN Classrooms c ON c.Id = e.ClassroomId
                           WHERE e.StudentId = s.Id
                           ORDER BY e.Id DESC
                           LIMIT 1
                       ), '')
                FROM Students s
                WHERE s.IsActive = 1
                ORDER BY s.FullName COLLATE NOCASE;
                """;

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                string cleanName = CleanStudentName(r.GetString(3), "", out string autoNisn, out _);
                if (string.IsNullOrWhiteSpace(cleanName))
                    continue;

                string nisn = r.GetString(2).Trim();
                if (string.IsNullOrEmpty(nisn)) nisn = autoNisn;

                list.Add((r.GetInt32(0), r.GetString(1).Trim(), nisn, cleanName, r.GetString(4).Trim()));
            }

            return list;
        }

        public List<DirectReportRowModel> LoadStudentAllSubjects(
            string classroomName,
            string academicYear,
            string semester,
            int studentLocalId,
            string nis,
            string nisn,
            string studentName)
        {
            var configuredSubjects = GetConfiguredSubjectNames();
            var savedBySubject = new Dictionary<string, DirectReportRowModel>(StringComparer.OrdinalIgnoreCase);

            using var conn = OpenConnection();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = """
                    SELECT SubjectName, SubjectCategory, SubjectOrder, FinalScore, Predicate,
                           MasteredDescription, NeedsGuidanceDescription, CombinedReportDescription,
                           IsManualDescription
                    FROM DirectReportGrades
                    WHERE LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls))
                      AND AcademicYear = @year
                      AND Semester = @sem
                      AND LOWER(TRIM(StudentName)) = LOWER(TRIM(@name))
                    ORDER BY SubjectCategory ASC, SubjectOrder ASC, Id ASC;
                    """;
                cmd.Parameters.AddWithValue("@cls", classroomName.Trim());
                cmd.Parameters.AddWithValue("@year", academicYear.Trim());
                cmd.Parameters.AddWithValue("@sem", semester.Trim());
                cmd.Parameters.AddWithValue("@name", studentName.Trim());

                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    string subjName = r.GetString(0).Trim();
                    savedBySubject[subjName] = new DirectReportRowModel
                    {
                        StudentLocalId = studentLocalId,
                        Nis = nis,
                        Nisn = nisn,
                        StudentName = studentName.Trim(),
                        SubjectName = subjName,
                        SubjectCategory = r.GetInt32(1) == 1 ? ReportSubjectCategory.Pilihan : ReportSubjectCategory.Wajib,
                        SubjectOrder = r.GetInt32(2),
                        FinalScore = r.IsDBNull(3) ? null : Convert.ToDecimal(r.GetDouble(3)),
                        Predicate = r.IsDBNull(4) ? "-" : r.GetString(4),
                        MasteredDescription = r.IsDBNull(5) ? "" : r.GetString(5),
                        NeedsGuidanceDescription = r.IsDBNull(6) ? "" : r.GetString(6),
                        CombinedReportDescription = r.IsDBNull(7) ? "" : r.GetString(7),
                        IsDescriptionManuallyEdited = r.GetInt32(8) == 1
                    };
                }
            }

            var result = new List<DirectReportRowModel>();
            int no = 1;
            foreach (string subj in configuredSubjects)
            {
                if (savedBySubject.TryGetValue(subj, out var existing))
                {
                    existing.No = no++;
                    existing.SubjectName = subj;
                    result.Add(existing);
                    savedBySubject.Remove(subj);
                }
                else
                {
                    bool isPilihan = subj.Contains("Seni", StringComparison.OrdinalIgnoreCase) ||
                                     subj.Contains("Muatan Lokal", StringComparison.OrdinalIgnoreCase) ||
                                     subj.Contains("Mulok", StringComparison.OrdinalIgnoreCase) ||
                                     subj.Contains("Pilihan", StringComparison.OrdinalIgnoreCase);

                    result.Add(new DirectReportRowModel
                    {
                        No = no,
                        StudentLocalId = studentLocalId,
                        Nis = nis,
                        Nisn = nisn,
                        StudentName = studentName.Trim(),
                        SubjectName = subj,
                        SubjectCategory = isPilihan ? ReportSubjectCategory.Pilihan : ReportSubjectCategory.Wajib,
                        SubjectOrder = no,
                        Predicate = "-"
                    });
                    no++;
                }
            }

            foreach (var leftover in savedBySubject.Values)
            {
                leftover.No = no++;
                result.Add(leftover);
            }

            return result;
        }

        public int SaveStudentAllSubjects(
            string classroomName,
            string academicYear,
            string semester,
            int studentLocalId,
            string nis,
            string nisn,
            string studentName,
            IEnumerable<DirectReportRowModel> subjectRows,
            bool createBackupFirst = true)
        {
            if (createBackupFirst)
                CreateAutomaticBackup();

            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();
            int savedCount = 0;
            int orderCounter = 1;
            string nowStamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

            foreach (var row in subjectRows)
            {
                if (string.IsNullOrWhiteSpace(row.SubjectName))
                    continue;

                if (!row.FinalScore.HasValue)
                {
                    using var delCmd = conn.CreateCommand();
                    delCmd.Transaction = tx;
                    delCmd.CommandText = """
                        DELETE FROM DirectReportGrades
                        WHERE LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls))
                          AND LOWER(TRIM(SubjectName)) = LOWER(TRIM(@subj))
                          AND AcademicYear = @year
                          AND Semester = @sem
                          AND LOWER(TRIM(StudentName)) = LOWER(TRIM(@name));
                        """;
                    delCmd.Parameters.AddWithValue("@cls", classroomName.Trim());
                    delCmd.Parameters.AddWithValue("@subj", row.SubjectName.Trim());
                    delCmd.Parameters.AddWithValue("@year", academicYear.Trim());
                    delCmd.Parameters.AddWithValue("@sem", semester.Trim());
                    delCmd.Parameters.AddWithValue("@name", studentName.Trim());
                    delCmd.ExecuteNonQuery();
                    continue;
                }

                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO DirectReportGrades (
                        ClassroomName, SubjectName, SubjectCategory, SubjectOrder,
                        AcademicYear, Semester, StudentLocalId, Nis, Nisn, StudentName,
                        FinalScore, Predicate, MasteredDescription, NeedsGuidanceDescription,
                        CombinedReportDescription, IsManualDescription, UpdatedAt, LastUpdatedAt
                    )
                    VALUES (
                        @cls, @subj, @cat, @ord,
                        @year, @sem, @sid, @nis, @nisn, @name,
                        @score, @pred, @mDesc, @nDesc,
                        @cDesc, @manual, @updated, @updated
                    )
                    ON CONFLICT(ClassroomName, SubjectName, AcademicYear, Semester, StudentName)
                    DO UPDATE SET
                        SubjectCategory = excluded.SubjectCategory,
                        SubjectOrder = excluded.SubjectOrder,
                        StudentLocalId = excluded.StudentLocalId,
                        Nis = excluded.Nis,
                        Nisn = excluded.Nisn,
                        FinalScore = excluded.FinalScore,
                        Predicate = excluded.Predicate,
                        MasteredDescription = excluded.MasteredDescription,
                        NeedsGuidanceDescription = excluded.NeedsGuidanceDescription,
                        CombinedReportDescription = excluded.CombinedReportDescription,
                        IsManualDescription = excluded.IsManualDescription,
                        UpdatedAt = excluded.UpdatedAt,
                        LastUpdatedAt = excluded.LastUpdatedAt;
                    """;

                cmd.Parameters.AddWithValue("@cls", classroomName.Trim());
                cmd.Parameters.AddWithValue("@subj", row.SubjectName.Trim());
                cmd.Parameters.AddWithValue("@cat", (int)row.SubjectCategory);
                cmd.Parameters.AddWithValue("@ord", orderCounter++);
                cmd.Parameters.AddWithValue("@year", academicYear.Trim());
                cmd.Parameters.AddWithValue("@sem", semester.Trim());
                cmd.Parameters.AddWithValue("@sid", studentLocalId);
                cmd.Parameters.AddWithValue("@nis", nis?.Trim() ?? string.Empty);
                cmd.Parameters.AddWithValue("@nisn", nisn?.Trim() ?? string.Empty);
                cmd.Parameters.AddWithValue("@name", studentName.Trim());
                cmd.Parameters.AddWithValue("@score", (double)row.FinalScore.Value);
                cmd.Parameters.AddWithValue("@pred", row.Predicate ?? "-");
                cmd.Parameters.AddWithValue("@mDesc", row.MasteredDescription ?? string.Empty);
                cmd.Parameters.AddWithValue("@nDesc", row.NeedsGuidanceDescription ?? string.Empty);
                cmd.Parameters.AddWithValue("@cDesc", row.CombinedReportDescription ?? string.Empty);
                cmd.Parameters.AddWithValue("@manual", row.IsDescriptionManuallyEdited ? 1 : 0);
                cmd.Parameters.AddWithValue("@updated", nowStamp);

                cmd.ExecuteNonQuery();
                savedCount++;
            }

            tx.Commit();
            return savedCount;
        }

        private static void AddCleanUniqueStudent(
            List<(int LocalId, string Nis, string Nisn, string Name)> target,
            int localId,
            string rawNis,
            string rawNisn,
            string rawName,
            string expectedClassroom)
        {
            string cleanName = CleanStudentName(rawName, expectedClassroom, out string extractedNisn, out bool belongsToOtherClass);
            if (belongsToOtherClass || string.IsNullOrWhiteSpace(cleanName))
                return;

            string nis = rawNis.Trim();
            string nisn = !string.IsNullOrWhiteSpace(rawNisn) ? rawNisn.Trim() : extractedNisn;

            int existingIdx = target.FindIndex(x =>
                (localId > 0 && x.LocalId == localId) ||
                (!string.IsNullOrEmpty(nisn) && string.Equals(x.Nisn, nisn, StringComparison.OrdinalIgnoreCase)) ||
                string.Equals(x.Name, cleanName, StringComparison.OrdinalIgnoreCase));

            if (existingIdx >= 0)
            {
                var cur = target[existingIdx];
                target[existingIdx] = (
                    cur.LocalId > 0 ? cur.LocalId : localId,
                    !string.IsNullOrEmpty(cur.Nis) ? cur.Nis : nis,
                    !string.IsNullOrEmpty(cur.Nisn) ? cur.Nisn : nisn,
                    cur.Name
                );
                return;
            }

            target.Add((localId, nis, nisn, cleanName));
        }

        public static string CleanStudentName(
            string rawName,
            string expectedClassroom,
            out string extractedNisn,
            out bool belongsToOtherClass)
        {
            extractedNisn = string.Empty;
            belongsToOtherClass = false;

            if (string.IsNullOrWhiteSpace(rawName))
                return string.Empty;

            string text = rawName.Replace("\r", " ").Replace("\n", " ").Trim();

            if (text.StartsWith("MURID BARU ", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("MURID ", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("LAPORAN DATA", StringComparison.OrdinalIgnoreCase) ||
                text.Contains("Kepala Sekolah", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("Jln ", StringComparison.OrdinalIgnoreCase))
            {
                belongsToOtherClass = true;
                return string.Empty;
            }

            var kelasMatch = Regex.Match(text, @"\bKelas\s+([A-Za-z0-9]+)\b", RegexOptions.IgnoreCase);
            if (kelasMatch.Success && !string.IsNullOrWhiteSpace(expectedClassroom))
            {
                string embeddedClass = kelasMatch.Groups[1].Value.Trim();
                string expectedDigits = Regex.Replace(expectedClassroom, @"[^A-Za-z0-9]", "");
                if (!string.Equals(embeddedClass, expectedDigits, StringComparison.OrdinalIgnoreCase) &&
                    !expectedClassroom.Contains(embeddedClass, StringComparison.OrdinalIgnoreCase))
                {
                    belongsToOtherClass = true;
                    return string.Empty;
                }
            }

            var nisnMatch = Regex.Match(text, @"\b(\d{8,12})\b");
            if (nisnMatch.Success)
            {
                extractedNisn = nisnMatch.Groups[1].Value;
                text = text[..nisnMatch.Index].Trim();
            }

            text = Regex.Replace(text, @"\s+(L|P)\s*[-–].*$", "", RegexOptions.IgnoreCase).Trim();
            text = Regex.Replace(text, @"\s+(Islam|Kristen|Katolik|Hindu|Buddha|Konghucu)\b.*$", "", RegexOptions.IgnoreCase).Trim();
            text = Regex.Replace(text, @"\s+Kelas\s+.*$", "", RegexOptions.IgnoreCase).Trim();
            text = Regex.Replace(text, @"\s+Aktif\s*$", "", RegexOptions.IgnoreCase).Trim();

            return Regex.Replace(text, @"\s{2,}", " ").Trim();
        }

        public List<LearningObjectiveItem> LoadObjectives(string classroomName, string subjectName, string semester)
        {
            var list = new List<LearningObjectiveItem>();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT Id, Code, Description, IsSelected
                FROM DirectLearningObjectives
                WHERE LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls))
                  AND LOWER(TRIM(SubjectName)) = LOWER(TRIM(@subj))
                  AND LOWER(TRIM(Semester)) = LOWER(TRIM(@sem))
                ORDER BY Id ASC;
                """;
            cmd.Parameters.AddWithValue("@cls", classroomName.Trim());
            cmd.Parameters.AddWithValue("@subj", subjectName.Trim());
            cmd.Parameters.AddWithValue("@sem", semester.Trim());

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new LearningObjectiveItem
                {
                    Id = r.GetInt32(0),
                    ClassroomName = classroomName.Trim(),
                    SubjectName = subjectName.Trim(),
                    Semester = semester.Trim(),
                    Code = r.IsDBNull(1) ? "" : r.GetString(1),
                    Description = r.GetString(2),
                    IsSelected = r.GetInt32(3) == 1
                });
            }
            return list;
        }

        public void SaveObjectives(string classroomName, string subjectName, string semester, IEnumerable<LearningObjectiveItem> items)
        {
            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();

            using (var del = conn.CreateCommand())
            {
                del.Transaction = tx;
                del.CommandText = """
                    DELETE FROM DirectLearningObjectives
                    WHERE LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls))
                      AND LOWER(TRIM(SubjectName)) = LOWER(TRIM(@subj))
                      AND LOWER(TRIM(Semester)) = LOWER(TRIM(@sem));
                    """;
                del.Parameters.AddWithValue("@cls", classroomName.Trim());
                del.Parameters.AddWithValue("@subj", subjectName.Trim());
                del.Parameters.AddWithValue("@sem", semester.Trim());
                del.ExecuteNonQuery();
            }

            foreach (var item in items)
            {
                if (string.IsNullOrWhiteSpace(item.Description))
                    continue;

                using var ins = conn.CreateCommand();
                ins.Transaction = tx;
                ins.CommandText = """
                    INSERT INTO DirectLearningObjectives (ClassroomName, SubjectName, Semester, Code, Description, IsSelected)
                    VALUES (@cls, @subj, @sem, @code, @desc, @sel);
                    """;
                ins.Parameters.AddWithValue("@cls", classroomName.Trim());
                ins.Parameters.AddWithValue("@subj", subjectName.Trim());
                ins.Parameters.AddWithValue("@sem", semester.Trim());
                ins.Parameters.AddWithValue("@code", item.Code ?? string.Empty);
                ins.Parameters.AddWithValue("@desc", item.Description.Trim());
                ins.Parameters.AddWithValue("@sel", item.IsSelected ? 1 : 0);
                ins.ExecuteNonQuery();
            }

            tx.Commit();
        }

        public StudentHomeroomSummary LoadHomeroomSummary(
            string classroomName,
            string academicYear,
            string semester,
            int studentLocalId,
            string studentName)
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT Nis, Nisn, Phase, CoCurricularNote,
                       Extracurricular1Name, Extracurricular1Desc,
                       Extracurricular2Name, Extracurricular2Desc,
                       SickDays, PermissionDays, AbsentDays, HomeroomNote
                FROM DirectHomeroomSummaries
                WHERE LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls))
                  AND AcademicYear = @year
                  AND Semester = @sem
                  AND LOWER(TRIM(StudentName)) = LOWER(TRIM(@name))
                LIMIT 1;
                """;
            cmd.Parameters.AddWithValue("@cls", classroomName.Trim());
            cmd.Parameters.AddWithValue("@year", academicYear.Trim());
            cmd.Parameters.AddWithValue("@sem", semester.Trim());
            cmd.Parameters.AddWithValue("@name", studentName.Trim());

            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                return new StudentHomeroomSummary
                {
                    StudentLocalId = studentLocalId,
                    StudentName = studentName.Trim(),
                    Nis = r.IsDBNull(0) ? "" : r.GetString(0),
                    Nisn = r.IsDBNull(1) ? "" : r.GetString(1),
                    Phase = r.IsDBNull(2) ? "B" : r.GetString(2),
                    CoCurricularNote = r.IsDBNull(3) ? "" : r.GetString(3),
                    Extracurricular1Name = r.IsDBNull(4) ? "" : r.GetString(4),
                    Extracurricular1Desc = r.IsDBNull(5) ? "" : r.GetString(5),
                    Extracurricular2Name = r.IsDBNull(6) ? "" : r.GetString(6),
                    Extracurricular2Desc = r.IsDBNull(7) ? "" : r.GetString(7),
                    SickDays = r.IsDBNull(8) ? null : r.GetInt32(8),
                    PermissionDays = r.IsDBNull(9) ? null : r.GetInt32(9),
                    AbsentDays = r.IsDBNull(10) ? null : r.GetInt32(10),
                    HomeroomNote = r.IsDBNull(11) ? "" : r.GetString(11)
                };
            }

            return new StudentHomeroomSummary
            {
                StudentLocalId = studentLocalId,
                StudentName = studentName.Trim(),
                Phase = InferPhaseFromClassroom(classroomName)
            };
        }

        public void SaveHomeroomSummary(string classroomName, string academicYear, string semester, StudentHomeroomSummary summary)
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO DirectHomeroomSummaries (
                    ClassroomName, AcademicYear, Semester, StudentLocalId, StudentName,
                    Nis, Nisn, Phase, CoCurricularNote,
                    Extracurricular1Name, Extracurricular1Desc,
                    Extracurricular2Name, Extracurricular2Desc,
                    SickDays, PermissionDays, AbsentDays, HomeroomNote, UpdatedAt
                )
                VALUES (
                    @cls, @year, @sem, @sid, @name,
                    @nis, @nisn, @phase, @cocurr,
                    @ex1n, @ex1d, @ex2n, @ex2d,
                    @sick, @perm, @abs, @note, @updated
                )
                ON CONFLICT(ClassroomName, AcademicYear, Semester, StudentName)
                DO UPDATE SET
                    StudentLocalId = excluded.StudentLocalId,
                    Nis = excluded.Nis,
                    Nisn = excluded.Nisn,
                    Phase = excluded.Phase,
                    CoCurricularNote = excluded.CoCurricularNote,
                    Extracurricular1Name = excluded.Extracurricular1Name,
                    Extracurricular1Desc = excluded.Extracurricular1Desc,
                    Extracurricular2Name = excluded.Extracurricular2Name,
                    Extracurricular2Desc = excluded.Extracurricular2Desc,
                    SickDays = excluded.SickDays,
                    PermissionDays = excluded.PermissionDays,
                    AbsentDays = excluded.AbsentDays,
                    HomeroomNote = excluded.HomeroomNote,
                    UpdatedAt = excluded.UpdatedAt;
                """;

            cmd.Parameters.AddWithValue("@cls", classroomName.Trim());
            cmd.Parameters.AddWithValue("@year", academicYear.Trim());
            cmd.Parameters.AddWithValue("@sem", semester.Trim());
            cmd.Parameters.AddWithValue("@sid", summary.StudentLocalId);
            cmd.Parameters.AddWithValue("@name", summary.StudentName.Trim());
            cmd.Parameters.AddWithValue("@nis", summary.Nis ?? string.Empty);
            cmd.Parameters.AddWithValue("@nisn", summary.Nisn ?? string.Empty);
            cmd.Parameters.AddWithValue("@phase", string.IsNullOrWhiteSpace(summary.Phase) ? "B" : summary.Phase.Trim());
            cmd.Parameters.AddWithValue("@cocurr", summary.CoCurricularNote ?? string.Empty);
            cmd.Parameters.AddWithValue("@ex1n", summary.Extracurricular1Name ?? string.Empty);
            cmd.Parameters.AddWithValue("@ex1d", summary.Extracurricular1Desc ?? string.Empty);
            cmd.Parameters.AddWithValue("@ex2n", summary.Extracurricular2Name ?? string.Empty);
            cmd.Parameters.AddWithValue("@ex2d", summary.Extracurricular2Desc ?? string.Empty);
            cmd.Parameters.AddWithValue("@sick", summary.SickDays.HasValue ? summary.SickDays.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@perm", summary.PermissionDays.HasValue ? summary.PermissionDays.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@abs", summary.AbsentDays.HasValue ? summary.AbsentDays.Value : DBNull.Value);
            cmd.Parameters.AddWithValue("@note", summary.HomeroomNote ?? string.Empty);
            cmd.Parameters.AddWithValue("@updated", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            cmd.ExecuteNonQuery();
        }

        public OfficialReportSchoolMetadata LoadSchoolMetadata()
        {
            var meta = new OfficialReportSchoolMetadata();
            using var conn = OpenConnection();

            if (TableExists(conn, "SchoolProfile"))
            {
                using var pCmd = conn.CreateCommand();
                pCmd.CommandText = "SELECT SchoolName, Address, TeacherName, TeacherNip, PrincipalName, PrincipalNip FROM SchoolProfile WHERE Id = 1 LIMIT 1;";
                using var pr = pCmd.ExecuteReader();
                if (pr.Read())
                {
                    meta.SchoolName = pr.IsDBNull(0) ? "" : pr.GetString(0);
                    meta.SchoolAddress = pr.IsDBNull(1) ? "" : pr.GetString(1);
                    meta.HomeroomTeacherName = pr.IsDBNull(2) ? "" : pr.GetString(2);
                    meta.HomeroomTeacherNip = pr.IsDBNull(3) ? "" : pr.GetString(3);
                    meta.PrincipalName = pr.IsDBNull(4) ? "" : pr.GetString(4);
                    meta.PrincipalNip = pr.IsDBNull(5) ? "" : pr.GetString(5);
                }
            }

            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT SchoolName, SchoolAddress, DefaultPhase, IssuePlaceAndDate,
                       HomeroomTeacherName, HomeroomTeacherNip, PrincipalName, PrincipalNip
                FROM DirectReportSchoolMeta WHERE Id = 1 LIMIT 1;
                """;
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                if (!r.IsDBNull(0) && !string.IsNullOrWhiteSpace(r.GetString(0))) meta.SchoolName = r.GetString(0);
                if (!r.IsDBNull(1) && !string.IsNullOrWhiteSpace(r.GetString(1))) meta.SchoolAddress = r.GetString(1);
                if (!r.IsDBNull(2) && !string.IsNullOrWhiteSpace(r.GetString(2))) meta.Phase = r.GetString(2);
                if (!r.IsDBNull(3) && !string.IsNullOrWhiteSpace(r.GetString(3))) meta.IssuePlaceAndDate = r.GetString(3);
                if (!r.IsDBNull(4) && !string.IsNullOrWhiteSpace(r.GetString(4))) meta.HomeroomTeacherName = r.GetString(4);
                if (!r.IsDBNull(5) && !string.IsNullOrWhiteSpace(r.GetString(5))) meta.HomeroomTeacherNip = r.GetString(5);
                if (!r.IsDBNull(6) && !string.IsNullOrWhiteSpace(r.GetString(6))) meta.PrincipalName = r.GetString(6);
                if (!r.IsDBNull(7) && !string.IsNullOrWhiteSpace(r.GetString(7))) meta.PrincipalNip = r.GetString(7);
            }

            if (string.IsNullOrWhiteSpace(meta.IssuePlaceAndDate))
                meta.IssuePlaceAndDate = DateTime.Now.ToString("dd MMMM yyyy", new CultureInfo("id-ID"));

            return meta;
        }

        public void SaveSchoolMetadata(OfficialReportSchoolMetadata meta)
        {
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO DirectReportSchoolMeta (
                    Id, SchoolName, SchoolAddress, DefaultPhase, IssuePlaceAndDate,
                    HomeroomTeacherName, HomeroomTeacherNip, PrincipalName, PrincipalNip
                )
                VALUES (1, @sn, @sa, @ph, @dt, @hn, @hnip, @pn, @pnip)
                ON CONFLICT(Id) DO UPDATE SET
                    SchoolName = excluded.SchoolName,
                    SchoolAddress = excluded.SchoolAddress,
                    DefaultPhase = excluded.DefaultPhase,
                    IssuePlaceAndDate = excluded.IssuePlaceAndDate,
                    HomeroomTeacherName = excluded.HomeroomTeacherName,
                    HomeroomTeacherNip = excluded.HomeroomTeacherNip,
                    PrincipalName = excluded.PrincipalName,
                    PrincipalNip = excluded.PrincipalNip;
                """;
            cmd.Parameters.AddWithValue("@sn", meta.SchoolName ?? string.Empty);
            cmd.Parameters.AddWithValue("@sa", meta.SchoolAddress ?? string.Empty);
            cmd.Parameters.AddWithValue("@ph", string.IsNullOrWhiteSpace(meta.Phase) ? "B" : meta.Phase.Trim());
            cmd.Parameters.AddWithValue("@dt", meta.IssuePlaceAndDate ?? string.Empty);
            cmd.Parameters.AddWithValue("@hn", meta.HomeroomTeacherName ?? string.Empty);
            cmd.Parameters.AddWithValue("@hnip", meta.HomeroomTeacherNip ?? string.Empty);
            cmd.Parameters.AddWithValue("@pn", meta.PrincipalName ?? string.Empty);
            cmd.Parameters.AddWithValue("@pnip", meta.PrincipalNip ?? string.Empty);
            cmd.ExecuteNonQuery();
        }

        public OfficialStudentReportPackage BuildStudentReportPackage(
            string classroomName,
            string academicYear,
            string semester,
            string studentName,
            string nis,
            string nisn)
        {
            var schoolMeta = LoadSchoolMetadata();
            var summary = LoadHomeroomSummary(classroomName, academicYear, semester, 0, studentName);

            schoolMeta.ClassroomName = classroomName.Trim();
            schoolMeta.AcademicYear = academicYear.Trim();
            schoolMeta.SemesterNumber = semester.Equals("Genap", StringComparison.OrdinalIgnoreCase) ? "2" : "1";
            schoolMeta.Phase = string.IsNullOrWhiteSpace(summary.Phase)
                ? InferPhaseFromClassroom(classroomName)
                : summary.Phase;

            var mandatory = new List<OfficialReportSubjectLine>();
            var elective = new List<OfficialReportSubjectLine>();

            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT SubjectName, SubjectCategory, SubjectOrder, FinalScore, CombinedReportDescription
                FROM DirectReportGrades
                WHERE LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls))
                  AND AcademicYear = @year
                  AND Semester = @sem
                  AND LOWER(TRIM(StudentName)) = LOWER(TRIM(@name))
                  AND FinalScore IS NOT NULL
                ORDER BY SubjectCategory ASC, SubjectOrder ASC, Id ASC;
                """;
            cmd.Parameters.AddWithValue("@cls", classroomName.Trim());
            cmd.Parameters.AddWithValue("@year", academicYear.Trim());
            cmd.Parameters.AddWithValue("@sem", semester.Trim());
            cmd.Parameters.AddWithValue("@name", studentName.Trim());

            int wNo = 1;
            int pNo = 1;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                int cat = r.GetInt32(1);
                var line = new OfficialReportSubjectLine
                {
                    SubjectName = r.GetString(0),
                    Category = cat == 1 ? ReportSubjectCategory.Pilihan : ReportSubjectCategory.Wajib,
                    FinalScore = r.IsDBNull(3) ? null : Convert.ToDecimal(r.GetDouble(3)),
                    CompetencyDescription = r.IsDBNull(4) ? "" : r.GetString(4)
                };

                if (cat == 1)
                {
                    line.OrderNo = pNo++;
                    elective.Add(line);
                }
                else
                {
                    line.OrderNo = wNo++;
                    mandatory.Add(line);
                }
            }

            var ekskul = new List<OfficialReportExtracurricularLine>
            {
                new() { No = 1, ActivityName = summary.Extracurricular1Name, Description = summary.Extracurricular1Desc },
                new() { No = 2, ActivityName = summary.Extracurricular2Name, Description = summary.Extracurricular2Desc }
            };

            return new OfficialStudentReportPackage
            {
                Metadata = schoolMeta,
                StudentName = studentName.Trim(),
                Nis = nis ?? string.Empty,
                Nisn = nisn ?? string.Empty,
                MandatorySubjects = mandatory,
                ElectiveSubjects = elective,
                CoCurricularNote = summary.CoCurricularNote,
                Extracurriculars = ekskul,
                SickDays = summary.SickDays,
                PermissionDays = summary.PermissionDays,
                AbsentDays = summary.AbsentDays,
                HomeroomNote = summary.HomeroomNote
            };
        }

        private void CreateAutomaticBackup()
        {
            if (!File.Exists(_dbPath))
                return;

            string backupDir = Path.Combine(Path.GetDirectoryName(_dbPath)!, "Backups");
            Directory.CreateDirectory(backupDir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string dest = Path.Combine(backupDir, $"hk92_autobackup_{stamp}.db");
            File.Copy(_dbPath, dest, overwrite: true);
        }

        private static string InferPhaseFromClassroom(string cls)
        {
            if (cls.Contains('1') || cls.Contains('2')) return "A";
            if (cls.Contains('3') || cls.Contains('4')) return "B";
            return "C";
        }

        private static bool TableExists(SqliteConnection conn, string tableName)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name=@name LIMIT 1;";
            cmd.Parameters.AddWithValue("@name", tableName);
            return cmd.ExecuteScalar() != null;
        }
    }
}