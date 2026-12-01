using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Data;

public sealed class AcademicRepository(Database database)
{
    public SchoolProfile GetSchoolProfile()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT SchoolName, Address, TeacherName, TeacherNip, PrincipalName, PrincipalNip
            FROM SchoolProfile WHERE Id = 1;
            """;
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new SchoolProfile(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5))
            : new SchoolProfile(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
    }

    public IReadOnlyList<AcademicPeriod> GetPeriods()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT Id, AcademicYear, Semester, IsActive
            FROM AcademicPeriods
            ORDER BY AcademicYear DESC, Semester;
            """;
        using var reader = command.ExecuteReader();
        var periods = new List<AcademicPeriod>();
        while (reader.Read())
        {
            periods.Add(new AcademicPeriod(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt32(3) == 1));
        }

        return periods;
    }

    public AcademicPeriod? GetActivePeriod()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT Id, AcademicYear, Semester, IsActive
            FROM AcademicPeriods WHERE IsActive = 1;
            """;
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new AcademicPeriod(reader.GetInt32(0), reader.GetString(1), reader.GetString(2), true)
            : null;
    }

    public GradingSettings? GetGradingSettings(int periodId)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT DailyWeight, EarlySummativeWeight, FinalSummativeWeight, PassingScore
            FROM PeriodGradingSettings WHERE AcademicPeriodId = @periodId;
            """;
        command.Parameters.AddWithValue("@periodId", periodId);
        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new GradingSettings(
                Convert.ToDecimal(reader.GetDouble(0)),
                Convert.ToDecimal(reader.GetDouble(1)),
                Convert.ToDecimal(reader.GetDouble(2)),
                Convert.ToDecimal(reader.GetDouble(3)))
            : null;
    }

    public int SaveConfiguration(
        SchoolProfile profile,
        string academicYear,
        string semester,
        GradingSettings gradingSettings)
    {
        var normalizedYear = academicYear.Trim();
        if (normalizedYear.Length == 0)
        {
            throw new ArgumentException("Tahun ajaran wajib diisi.", nameof(academicYear));
        }

        if (gradingSettings.DailyWeight + gradingSettings.EarlySummativeWeight
                + gradingSettings.FinalSummativeWeight != 100
            || gradingSettings.DailyWeight < 0
            || gradingSettings.EarlySummativeWeight < 0
            || gradingSettings.FinalSummativeWeight < 0
            || gradingSettings.PassingScore is < 0 or > 100)
        {
            throw new ArgumentException("Bobot harus berjumlah 100 dan batas ketuntasan berada pada rentang 0–100.");
        }

        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText =
                """
                INSERT INTO SchoolProfile
                    (Id, SchoolName, Address, TeacherName, TeacherNip, PrincipalName, PrincipalNip)
                VALUES (1, @schoolName, @address, @teacherName, @teacherNip, @principalName, @principalNip)
                ON CONFLICT(Id) DO UPDATE SET
                    SchoolName = excluded.SchoolName,
                    Address = excluded.Address,
                    TeacherName = excluded.TeacherName,
                    TeacherNip = excluded.TeacherNip,
                    PrincipalName = excluded.PrincipalName,
                    PrincipalNip = excluded.PrincipalNip;

                INSERT INTO AcademicPeriods (AcademicYear, Semester, IsActive)
                VALUES (@academicYear, @semester, 0)
                ON CONFLICT(AcademicYear, Semester) DO NOTHING;

                UPDATE AcademicPeriods SET IsActive = 0 WHERE IsActive = 1;
                UPDATE AcademicPeriods SET IsActive = 1
                WHERE AcademicYear = @academicYear AND Semester = @semester;

                INSERT INTO PeriodGradingSettings
                    (AcademicPeriodId, DailyWeight, EarlySummativeWeight, FinalSummativeWeight, PassingScore)
                SELECT Id, @dailyWeight, @earlyWeight, @finalWeight, @passingScore
                FROM AcademicPeriods
                WHERE AcademicYear = @academicYear AND Semester = @semester
                ON CONFLICT(AcademicPeriodId) DO UPDATE SET
                    DailyWeight = excluded.DailyWeight,
                    EarlySummativeWeight = excluded.EarlySummativeWeight,
                    FinalSummativeWeight = excluded.FinalSummativeWeight,
                    PassingScore = excluded.PassingScore;
                """;
            command.Parameters.AddWithValue("@schoolName", profile.SchoolName.Trim());
            command.Parameters.AddWithValue("@address", profile.Address.Trim());
            command.Parameters.AddWithValue("@teacherName", profile.TeacherName.Trim());
            command.Parameters.AddWithValue("@teacherNip", profile.TeacherNip.Trim());
            command.Parameters.AddWithValue("@principalName", profile.PrincipalName.Trim());
            command.Parameters.AddWithValue("@principalNip", profile.PrincipalNip.Trim());
            command.Parameters.AddWithValue("@academicYear", normalizedYear);
            command.Parameters.AddWithValue("@semester", semester);
            command.Parameters.AddWithValue("@dailyWeight", (double)gradingSettings.DailyWeight);
            command.Parameters.AddWithValue("@earlyWeight", (double)gradingSettings.EarlySummativeWeight);
            command.Parameters.AddWithValue("@finalWeight", (double)gradingSettings.FinalSummativeWeight);
            command.Parameters.AddWithValue("@passingScore", (double)gradingSettings.PassingScore);
            command.ExecuteNonQuery();
        }

        int periodId;
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText =
                "SELECT Id FROM AcademicPeriods WHERE AcademicYear = @year AND Semester = @semester;";
            command.Parameters.AddWithValue("@year", normalizedYear);
            command.Parameters.AddWithValue("@semester", semester);
            periodId = Convert.ToInt32(command.ExecuteScalar());
        }

        transaction.Commit();
        return periodId;
    }

    public IReadOnlyList<LookupItem> GetClassrooms(bool includeInactive = false) =>
        GetLookupItems("Classrooms", includeInactive);

    public IReadOnlyList<LookupItem> GetSubjects(bool includeInactive = false) =>
        GetLookupItems("Subjects", includeInactive);

    public void AddClassroom(string name) => AddLookupItem("Classrooms", name);

    public void AddSubject(string name) => AddLookupItem("Subjects", name);

    public void UpdateClassroom(int id, string newName) =>
        UpdateLookupItem("Classrooms", "Kelas", id, newName);

    public void UpdateSubject(int id, string newName) =>
        UpdateLookupItem("Subjects", "Mata pelajaran", id, newName);

    public bool DeleteClassroom(int id)
    {
        using var connection = database.OpenConnection();
        using (var pragmaCommand = connection.CreateCommand())
        {
            pragmaCommand.CommandText = "PRAGMA foreign_keys = ON;";
            pragmaCommand.ExecuteNonQuery();
        }

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Classrooms WHERE Id = @id;";
            command.Parameters.AddWithValue("@id", id);
            command.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 19)
        {
            return false;
        }
    }

    public bool DeleteSubject(int id)
    {
        using var connection = database.OpenConnection();
        using (var pragmaCommand = connection.CreateCommand())
        {
            pragmaCommand.CommandText = "PRAGMA foreign_keys = ON;";
            pragmaCommand.ExecuteNonQuery();
        }

        using (var checkCommand = connection.CreateCommand())
        {
            checkCommand.CommandText =
                """
                SELECT 1 FROM Grades WHERE SubjectId = @id
                UNION ALL
                SELECT 1 FROM LessonMeetings WHERE SubjectId = @id
                LIMIT 1;
                """;
            checkCommand.Parameters.AddWithValue("@id", id);
            if (checkCommand.ExecuteScalar() is not null)
            {
                return false;
            }
        }

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Subjects WHERE Id = @id;";
            command.Parameters.AddWithValue("@id", id);
            command.ExecuteNonQuery();
            return true;
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 19)
        {
            return false;
        }
    }

    public void SetClassroomActive(int id, bool isActive) =>
        SetLookupItemActive("Classrooms", id, isActive);

    public void SetSubjectActive(int id, bool isActive) =>
        SetLookupItemActive("Subjects", id, isActive);

    public IReadOnlyList<LookupItem> SearchClassrooms(string keyword, bool includeInactive = false) =>
        SearchLookupItems("Classrooms", keyword, includeInactive);

    public IReadOnlyList<LookupItem> SearchSubjects(string keyword, bool includeInactive = false) =>
        SearchLookupItems("Subjects", keyword, includeInactive);

    public int CountSubjects()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Subjects WHERE IsActive = 1;";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private void UpdateLookupItem(string table, string label, int id, string newName)
    {
        var normalizedName = newName.Trim();
        if (normalizedName.Length == 0)
        {
            throw new ArgumentException($"Nama {label.ToLowerInvariant()} tidak boleh kosong.", nameof(newName));
        }

        using var connection = database.OpenConnection();
        using (var checkCommand = connection.CreateCommand())
        {
            checkCommand.CommandText = $"SELECT 1 FROM {table} WHERE Name = @name COLLATE NOCASE AND Id <> @id;";
            checkCommand.Parameters.AddWithValue("@name", normalizedName);
            checkCommand.Parameters.AddWithValue("@id", id);
            if (checkCommand.ExecuteScalar() is not null)
            {
                throw new InvalidOperationException($"{label} '{normalizedName}' sudah digunakan.");
            }
        }

        using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE {table} SET Name = @name WHERE Id = @id;";
        command.Parameters.AddWithValue("@name", normalizedName);
        command.Parameters.AddWithValue("@id", id);
        command.ExecuteNonQuery();
    }

    private void SetLookupItemActive(string table, int id, bool isActive)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE {table} SET IsActive = @isActive WHERE Id = @id;";
        command.Parameters.AddWithValue("@isActive", isActive ? 1 : 0);
        command.Parameters.AddWithValue("@id", id);
        command.ExecuteNonQuery();
    }

    private IReadOnlyList<LookupItem> SearchLookupItems(string table, string keyword, bool includeInactive)
    {
        var normalizedKeyword = keyword.Trim();
        if (normalizedKeyword.Length == 0)
        {
            return GetLookupItems(table, includeInactive);
        }

        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            $"""
            SELECT Id, Name FROM {table}
            WHERE (@includeInactive = 1 OR IsActive = 1)
              AND Name LIKE @pattern COLLATE NOCASE
            ORDER BY Name COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("@includeInactive", includeInactive ? 1 : 0);
        command.Parameters.AddWithValue("@pattern", $"%{normalizedKeyword}%");
        using var reader = command.ExecuteReader();
        var items = new List<LookupItem>();
        while (reader.Read())
        {
            items.Add(new LookupItem(reader.GetInt32(0), reader.GetString(1)));
        }

        return items;
    }

    private IReadOnlyList<LookupItem> GetLookupItems(string table, bool includeInactive)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT Id, Name FROM {table}
            WHERE (@includeInactive = 1 OR IsActive = 1)
            ORDER BY Name COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("@includeInactive", includeInactive ? 1 : 0);
        using var reader = command.ExecuteReader();
        var items = new List<LookupItem>();
        while (reader.Read())
        {
            items.Add(new LookupItem(reader.GetInt32(0), reader.GetString(1)));
        }

        return items;
    }

    private void AddLookupItem(string table, string name)
    {
        var normalizedName = name.Trim();
        if (normalizedName.Length == 0)
        {
            throw new ArgumentException("Nama tidak boleh kosong.", nameof(name));
        }

        using var connection = database.OpenConnection();

        int? existingInactiveId = null;
        using (var checkCommand = connection.CreateCommand())
        {
            checkCommand.CommandText = $"SELECT Id, IsActive FROM {table} WHERE Name = @name COLLATE NOCASE;";
            checkCommand.Parameters.AddWithValue("@name", normalizedName);
            using var reader = checkCommand.ExecuteReader();
            if (reader.Read())
            {
                var isActive = reader.GetInt32(1) == 1;
                if (isActive)
                {
                    throw new InvalidOperationException($"'{normalizedName}' sudah ada di dalam daftar.");
                }

                existingInactiveId = reader.GetInt32(0);
            }
        }

        if (existingInactiveId.HasValue)
        {
            using var reactivateCommand = connection.CreateCommand();
            reactivateCommand.CommandText = $"UPDATE {table} SET IsActive = 1, Name = @name WHERE Id = @id;";
            reactivateCommand.Parameters.AddWithValue("@name", normalizedName);
            reactivateCommand.Parameters.AddWithValue("@id", existingInactiveId.Value);
            reactivateCommand.ExecuteNonQuery();
            return;
        }

        using var insertCommand = connection.CreateCommand();
        insertCommand.CommandText = $"INSERT INTO {table} (Name) VALUES (@name);";
        insertCommand.Parameters.AddWithValue("@name", normalizedName);
        insertCommand.ExecuteNonQuery();
    }
}