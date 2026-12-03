using System.Text.RegularExpressions;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Data;

public sealed class StudentRepository(Database database)
{
    public int CountActive()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Students WHERE IsActive = 1;";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public IReadOnlyList<Student> GetAll(
        string? search = null,
        bool includeArchived = false,
        int? academicPeriodId = null)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT s.Id, s.FullName, s.StudentNumber, s.Nisn, s.IsActive, c.Id, c.Name
            FROM Students s
            LEFT JOIN Enrollments e
                ON e.StudentId = s.Id AND e.AcademicPeriodId = @periodId
            LEFT JOIN Classrooms c ON c.Id = e.ClassroomId
            WHERE (@includeArchived = 1 OR s.IsActive = 1)
              AND (@search = '' OR s.FullName LIKE @pattern OR s.StudentNumber LIKE @pattern OR s.Nisn LIKE @pattern)
            ORDER BY s.IsActive DESC, s.FullName COLLATE NOCASE;
            """;
        var normalizedSearch = search?.Trim() ?? string.Empty;
        command.Parameters.AddWithValue("@includeArchived", includeArchived ? 1 : 0);
        command.Parameters.AddWithValue("@search", normalizedSearch);
        command.Parameters.AddWithValue("@pattern", $"%{normalizedSearch}%");
        command.Parameters.AddWithValue("@periodId", academicPeriodId is null ? DBNull.Value : academicPeriodId.Value);

        using var reader = command.ExecuteReader();
        var students = new List<Student>();
        while (reader.Read())
        {
            students.Add(new Student(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.GetInt32(4) == 1,
                reader.IsDBNull(5) ? null : reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetString(6)));
        }

        return students;
    }

    public void Save(Student student, int? academicPeriodId)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = student.Id == 0
            ? """
              INSERT INTO Students (FullName, StudentNumber, Nisn)
              VALUES (@fullName, @studentNumber, @nisn)
              RETURNING Id;
              """
            : """
              UPDATE Students
              SET FullName = @fullName,
                  StudentNumber = @studentNumber,
                  Nisn = @nisn,
                  UpdatedAt = datetime('now')
              WHERE Id = @id;
              """;
        command.Parameters.AddWithValue("@fullName", student.FullName.Trim());
        command.Parameters.AddWithValue("@studentNumber", DbValue(student.StudentNumber));
        command.Parameters.AddWithValue("@nisn", DbValue(student.Nisn));
        if (student.Id != 0)
        {
            command.Parameters.AddWithValue("@id", student.Id);
        }

        int studentId;
        if (student.Id == 0)
        {
            studentId = Convert.ToInt32(command.ExecuteScalar());
        }
        else
        {
            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException($"Siswa dengan ID {student.Id} tidak ditemukan.");
            }

            studentId = student.Id;
        }

        if (academicPeriodId is not null)
        {
            using var enrollmentCommand = connection.CreateCommand();
            enrollmentCommand.Transaction = transaction;
            enrollmentCommand.Parameters.AddWithValue("@studentId", studentId);
            enrollmentCommand.Parameters.AddWithValue("@periodId", academicPeriodId.Value);
            if (student.ClassroomId is int classroomId)
            {
                enrollmentCommand.CommandText =
                    """
                    INSERT INTO Enrollments (StudentId, ClassroomId, AcademicPeriodId)
                    VALUES (@studentId, @classroomId, @periodId)
                    ON CONFLICT(StudentId, AcademicPeriodId) DO UPDATE SET ClassroomId = excluded.ClassroomId;
                    """;
                enrollmentCommand.Parameters.AddWithValue("@classroomId", classroomId);
            }
            else
            {
                enrollmentCommand.CommandText =
                    "DELETE FROM Enrollments WHERE StudentId = @studentId AND AcademicPeriodId = @periodId;";
            }

            enrollmentCommand.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public void SetActive(int id, bool isActive)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            "UPDATE Students SET IsActive = @isActive, UpdatedAt = datetime('now') WHERE Id = @id;";
        command.Parameters.AddWithValue("@isActive", isActive ? 1 : 0);
        command.Parameters.AddWithValue("@id", id);
        command.ExecuteNonQuery();
    }

    public void DeletePermanent(int id)
    {
        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();

        string? studentName = null;
        using (var nameCmd = connection.CreateCommand())
        {
            nameCmd.Transaction = transaction;
            nameCmd.CommandText = "SELECT FullName FROM Students WHERE Id = @id LIMIT 1;";
            nameCmd.Parameters.AddWithValue("@id", id);
            object? raw = nameCmd.ExecuteScalar();
            if (raw != null && raw != DBNull.Value)
                studentName = Convert.ToString(raw);
        }

        // Hapus data relasi anak (Enrollments, nilai, dll.) jika ada sebelum menghapus Students
        DeleteFromTableIfExists(connection, transaction, "Enrollments", "StudentId = @id", id, null);
        DeleteFromTableIfExists(connection, transaction, "DailyScores", "StudentId = @id", id, null);
        DeleteFromTableIfExists(connection, transaction, "MidtermScores", "StudentId = @id", id, null);
        DeleteFromTableIfExists(connection, transaction, "FinalScores", "StudentId = @id", id, null);
        DeleteFromTableIfExists(connection, transaction, "StudentAssessments", "StudentId = @id", id, null);
        DeleteFromTableIfExists(connection, transaction, "Grades", "StudentId = @id", id, null);

        if (!string.IsNullOrWhiteSpace(studentName))
        {
            DeleteFromTableIfExists(
                connection,
                transaction,
                "DirectReportGrades",
                "StudentLocalId = @id OR LOWER(TRIM(StudentName)) = LOWER(TRIM(@name))",
                id,
                studentName);

            DeleteFromTableIfExists(
                connection,
                transaction,
                "DirectHomeroomSummaries",
                "StudentLocalId = @id OR LOWER(TRIM(StudentName)) = LOWER(TRIM(@name))",
                id,
                studentName);
        }

        using (var delCmd = connection.CreateCommand())
        {
            delCmd.Transaction = transaction;
            delCmd.CommandText = "DELETE FROM Students WHERE Id = @id;";
            delCmd.Parameters.AddWithValue("@id", id);
            delCmd.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public int CleanupCorruptedAndDuplicateStudents()
    {
        var all = GetAll(search: null, includeArchived: true, academicPeriodId: null);
        var toDeleteIds = new HashSet<int>();

        foreach (var s in all)
        {
            string name = s.FullName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name))
            {
                toDeleteIds.Add(s.Id);
                continue;
            }

            // Deteksi baris sampah hasil impor PDF/Excel (header sekolah, kota/tanggal, total siswa, atau baris gabungan NISN+Agama+Kelas)
            bool isGarbage =
                name.StartsWith("Total:", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("SD NEGERI", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("SDN ", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("MURID ", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("MURID BARU", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("LAPORAN DATA", StringComparison.OrdinalIgnoreCase) ||
                name.Contains("Kepala Sekolah", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(name, @"^[A-Z\s\-]+,\s*\d{1,2}\s+[A-Za-z]+\s+\d{4}$") ||
                Regex.IsMatch(name, @"\b\d{8,12}\b.*\b(Kelas|Aktif|Islam|Kristen|Katolik|Hindu|Buddha)\b", RegexOptions.IgnoreCase);

            if (isGarbage)
            {
                toDeleteIds.Add(s.Id);
            }
        }

        // Deteksi duplikat nama/NISN pada sisa siswa yang valid (pertahankan yang datanya paling lengkap)
        var validRemaining = all
            .Where(s => !toDeleteIds.Contains(s.Id))
            .OrderByDescending(s => !string.IsNullOrWhiteSpace(s.ClassroomName))
            .ThenByDescending(s => !string.IsNullOrWhiteSpace(s.Nisn))
            .ThenByDescending(s => !string.IsNullOrWhiteSpace(s.StudentNumber))
            .ThenBy(s => s.Id)
            .ToList();

        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenNisns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var s in validRemaining)
        {
            string normName = Regex.Replace(s.FullName.Trim(), @"\s+", " ");
            string normNisn = s.Nisn?.Trim() ?? string.Empty;

            bool dupName = !seenNames.Add(normName);
            bool dupNisn = !string.IsNullOrEmpty(normNisn) && !seenNisns.Add(normNisn);

            if (dupName || dupNisn)
            {
                toDeleteIds.Add(s.Id);
            }
        }

        foreach (int id in toDeleteIds)
        {
            DeletePermanent(id);
        }

        return toDeleteIds.Count;
    }

    private static void DeleteFromTableIfExists(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tableName,
        string whereClause,
        int id,
        string? name)
    {
        using var checkCmd = connection.CreateCommand();
        checkCmd.Transaction = transaction;
        checkCmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name=@tbl LIMIT 1;";
        checkCmd.Parameters.AddWithValue("@tbl", tableName);
        if (checkCmd.ExecuteScalar() == null)
            return;

        using var delCmd = connection.CreateCommand();
        delCmd.Transaction = transaction;
        delCmd.CommandText = $"DELETE FROM {tableName} WHERE {whereClause};";
        delCmd.Parameters.AddWithValue("@id", id);
        if (name != null)
            delCmd.Parameters.AddWithValue("@name", name);
        delCmd.ExecuteNonQuery();
    }

    private static object DbValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();
}