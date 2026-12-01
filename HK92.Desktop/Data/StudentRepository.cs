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

    private static object DbValue(string? value) =>
        string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();
}
