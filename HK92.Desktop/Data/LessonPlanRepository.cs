using HK92.Desktop.Models;

namespace HK92.Desktop.Data;

public sealed class LessonPlanRepository(Database database)
{
    private const string GeminiApiKeySetting = "GeminiApiKey";

    public string GetGeminiApiKey()
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM AppSettings WHERE Key = @key;";
        command.Parameters.AddWithValue("@key", GeminiApiKeySetting);
        return command.ExecuteScalar()?.ToString() ?? string.Empty;
    }

    public void SaveGeminiApiKey(string apiKey)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO AppSettings (Key, Value)
            VALUES (@key, @value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value;
            """;
        command.Parameters.AddWithValue("@key", GeminiApiKeySetting);
        command.Parameters.AddWithValue("@value", apiKey.Trim());
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<LessonPlanRecord> GetAll(string? keyword = null)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        var trimmed = keyword?.Trim() ?? string.Empty;

        if (trimmed.Length == 0)
        {
            command.CommandText =
                """
                SELECT Id, AcademicPeriodId, ClassroomName, SubjectName, Phase, Topic, Duration,
                       LearningObjectives, ContentMarkdown, CreatedAt, UpdatedAt
                FROM LessonPlans
                ORDER BY UpdatedAt DESC, Id DESC;
                """;
        }
        else
        {
            command.CommandText =
                """
                SELECT Id, AcademicPeriodId, ClassroomName, SubjectName, Phase, Topic, Duration,
                       LearningObjectives, ContentMarkdown, CreatedAt, UpdatedAt
                FROM LessonPlans
                WHERE Topic LIKE @pattern COLLATE NOCASE
                   OR SubjectName LIKE @pattern COLLATE NOCASE
                   OR ClassroomName LIKE @pattern COLLATE NOCASE
                ORDER BY UpdatedAt DESC, Id DESC;
                """;
            command.Parameters.AddWithValue("@pattern", $"%{trimmed}%");
        }

        using var reader = command.ExecuteReader();
        var results = new List<LessonPlanRecord>();
        while (reader.Read())
        {
            results.Add(ReadRecord(reader));
        }

        return results;
    }

    public LessonPlanRecord? GetById(int id)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT Id, AcademicPeriodId, ClassroomName, SubjectName, Phase, Topic, Duration,
                   LearningObjectives, ContentMarkdown, CreatedAt, UpdatedAt
            FROM LessonPlans
            WHERE Id = @id;
            """;
        command.Parameters.AddWithValue("@id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadRecord(reader) : null;
    }

    public int Save(LessonPlanRecord plan)
    {
        if (string.IsNullOrWhiteSpace(plan.Topic))
        {
            throw new ArgumentException("Topik atau materi pokok wajib diisi.", nameof(plan));
        }

        if (string.IsNullOrWhiteSpace(plan.ContentMarkdown))
        {
            throw new ArgumentException("Isi modul ajar tidak boleh kosong.", nameof(plan));
        }

        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();

        if (plan.Id <= 0)
        {
            command.CommandText =
                """
                INSERT INTO LessonPlans
                    (AcademicPeriodId, ClassroomName, SubjectName, Phase, Topic, Duration, LearningObjectives, ContentMarkdown)
                VALUES
                    (@periodId, @classroom, @subject, @phase, @topic, @duration, @objectives, @content);
                SELECT last_insert_rowid();
                """;
        }
        else
        {
            command.CommandText =
                """
                UPDATE LessonPlans
                SET AcademicPeriodId = @periodId,
                    ClassroomName = @classroom,
                    SubjectName = @subject,
                    Phase = @phase,
                    Topic = @topic,
                    Duration = @duration,
                    LearningObjectives = @objectives,
                    ContentMarkdown = @content,
                    UpdatedAt = datetime('now', 'localtime')
                WHERE Id = @id;
                SELECT @id;
                """;
            command.Parameters.AddWithValue("@id", plan.Id);
        }

        command.Parameters.AddWithValue("@periodId", plan.AcademicPeriodId is int pid ? pid : DBNull.Value);
        command.Parameters.AddWithValue("@classroom", plan.ClassroomName.Trim());
        command.Parameters.AddWithValue("@subject", plan.SubjectName.Trim());
        command.Parameters.AddWithValue("@phase", plan.Phase.Trim());
        command.Parameters.AddWithValue("@topic", plan.Topic.Trim());
        command.Parameters.AddWithValue("@duration", plan.Duration.Trim());
        command.Parameters.AddWithValue("@objectives", plan.LearningObjectives.Trim());
        command.Parameters.AddWithValue("@content", plan.ContentMarkdown);

        return Convert.ToInt32(command.ExecuteScalar());
    }

    public void Delete(int id)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM LessonPlans WHERE Id = @id;";
        command.Parameters.AddWithValue("@id", id);
        command.ExecuteNonQuery();
    }

    private static LessonPlanRecord ReadRecord(Microsoft.Data.Sqlite.SqliteDataReader reader) =>
        new(
            reader.GetInt32(0),
            reader.IsDBNull(1) ? null : reader.GetInt32(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetString(4),
            reader.GetString(5),
            reader.GetString(6),
            reader.GetString(7),
            reader.GetString(8),
            reader.GetString(9),
            reader.GetString(10));
}
