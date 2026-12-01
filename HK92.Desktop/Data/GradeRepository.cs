using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace HK92.Desktop.Data;

public sealed class GradeRepository(Database database, AcademicRepository academic)
{
    public IReadOnlyList<GradeRow> GetRows(int periodId, int classroomId, int subjectId)
    {
        var settings = academic.GetGradingSettings(periodId);
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT s.Id, s.FullName, s.Nisn,
                   COALESCE((
                       SELECT AVG(ds.Score)
                       FROM DailyScores ds
                       JOIN LessonMeetings lm ON lm.Id = ds.LessonMeetingId AND lm.IsTeachingDay = 1
                       WHERE lm.AcademicPeriodId = e.AcademicPeriodId
                         AND lm.ClassroomId = e.ClassroomId
                         AND lm.SubjectId = @subjectId
                         AND ds.StudentId = s.Id
                   ), g.DailyAverage) AS DailyAverage,
                   g.EarlySummative, g.FinalSummative
            FROM Enrollments e
            JOIN Students s ON s.Id = e.StudentId AND s.IsActive = 1
            LEFT JOIN Grades g
                ON g.StudentId = e.StudentId
               AND g.ClassroomId = e.ClassroomId
               AND g.AcademicPeriodId = e.AcademicPeriodId
               AND g.SubjectId = @subjectId
            WHERE e.AcademicPeriodId = @periodId AND e.ClassroomId = @classroomId
            ORDER BY s.FullName COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("@periodId", periodId);
        command.Parameters.AddWithValue("@classroomId", classroomId);
        command.Parameters.AddWithValue("@subjectId", subjectId);
        using var reader = command.ExecuteReader();
        var rows = new List<GradeRow>();
        while (reader.Read())
        {
            var daily = ReadScore(reader, 3);
            var early = ReadScore(reader, 4);
            var final = ReadScore(reader, 5);
            decimal? finalScore = null;
            var status = "Belum lengkap";
            if (settings is null)
            {
                status = "Bobot belum diatur";
            }
            else if (daily is not null && early is not null && final is not null)
            {
                finalScore = (daily.Value * settings.DailyWeight
                    + early.Value * settings.EarlySummativeWeight
                    + final.Value * settings.FinalSummativeWeight) / 100m;
                status = finalScore >= settings.PassingScore ? "Tuntas" : "Belum tuntas";
            }

            rows.Add(new GradeRow(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                daily,
                early,
                final,
                finalScore,
                status));
        }

        return rows;
    }

    public IReadOnlyList<LessonMeeting> GetLessonMeetings(
        int periodId,
        int classroomId,
        int subjectId,
        int year,
        int month)
    {
        var firstDate = new DateOnly(year, month, 1);
        var lastDate = firstDate.AddMonths(1).AddDays(-1);
        using var connection = database.OpenConnection();
        using (var transaction = connection.BeginTransaction())
        {
            for (var date = firstDate; date <= lastDate; date = date.AddDays(1))
            {
                if (!IsLearningWeekday(date))
                {
                    continue;
                }

                using var insert = connection.CreateCommand();
                insert.Transaction = transaction;
                insert.CommandText =
                    """
                    INSERT INTO LessonMeetings
                        (AcademicPeriodId, ClassroomId, SubjectId, MeetingDate, IsTeachingDay)
                    VALUES (@periodId, @classroomId, @subjectId, @meetingDate, 1)
                    ON CONFLICT(AcademicPeriodId, ClassroomId, SubjectId, MeetingDate) DO NOTHING;
                    """;
                AddMeetingParameters(insert, periodId, classroomId, subjectId, date);
                insert.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        using var query = connection.CreateCommand();
        query.CommandText =
            """
            SELECT Id, MeetingDate, IsTeachingDay
            FROM LessonMeetings
            WHERE AcademicPeriodId = @periodId AND ClassroomId = @classroomId
              AND SubjectId = @subjectId AND MeetingDate BETWEEN @firstDate AND @lastDate
            ORDER BY MeetingDate;
            """;
        AddMeetingParameters(query, periodId, classroomId, subjectId, firstDate);
        query.Parameters.AddWithValue("@firstDate", firstDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        query.Parameters.AddWithValue("@lastDate", lastDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using var reader = query.ExecuteReader();
        var meetings = new List<LessonMeeting>();
        while (reader.Read())
        {
            meetings.Add(new LessonMeeting(
                reader.GetInt32(0),
                DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                reader.GetInt32(2) == 1));
        }

        return meetings;
    }

    public void SaveLessonMeetingPlan(
        int periodId,
        int classroomId,
        int subjectId,
        int year,
        int month,
        IReadOnlySet<DateOnly> selectedDates)
    {
        var meetings = GetLessonMeetings(periodId, classroomId, subjectId, year, month);
        var availableDates = meetings.Select(meeting => meeting.MeetingDate).ToHashSet();
        if (selectedDates.Any(date => !availableDates.Contains(date)))
        {
            throw new ArgumentException("Tanggal pertemuan harus hari Senin sampai Kamis dalam bulan yang dipilih.");
        }

        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var meeting in meetings)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                "UPDATE LessonMeetings SET IsTeachingDay = @isTeachingDay WHERE Id = @id;";
            command.Parameters.AddWithValue("@isTeachingDay", selectedDates.Contains(meeting.MeetingDate) ? 1 : 0);
            command.Parameters.AddWithValue("@id", meeting.Id);
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public IReadOnlyList<DailyGradeRow> GetDailyRows(
        int periodId,
        int classroomId,
        int subjectId,
        IReadOnlyList<LessonMeeting> meetings)
    {
        var activeMeetings = meetings.Where(meeting => meeting.IsTeachingDay).ToList();
        using var connection = database.OpenConnection();
        var students = new List<(int Id, string Name, string? Nisn)>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT s.Id, s.FullName, s.Nisn
                FROM Enrollments e
                JOIN Students s ON s.Id = e.StudentId AND s.IsActive = 1
                WHERE e.AcademicPeriodId = @periodId AND e.ClassroomId = @classroomId
                ORDER BY s.FullName COLLATE NOCASE;
                """;
            command.Parameters.AddWithValue("@periodId", periodId);
            command.Parameters.AddWithValue("@classroomId", classroomId);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                students.Add((
                    reader.GetInt32(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2)));
            }
        }

        var monthlyScores = new Dictionary<(int StudentId, DateOnly Date), decimal>();
        var periodScores = new Dictionary<int, List<decimal>>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT ds.StudentId, lm.MeetingDate, ds.Score
                FROM DailyScores ds
                JOIN LessonMeetings lm ON lm.Id = ds.LessonMeetingId AND lm.IsTeachingDay = 1
                WHERE lm.AcademicPeriodId = @periodId
                  AND lm.ClassroomId = @classroomId AND lm.SubjectId = @subjectId
                ORDER BY lm.MeetingDate;
                """;
            command.Parameters.AddWithValue("@periodId", periodId);
            command.Parameters.AddWithValue("@classroomId", classroomId);
            command.Parameters.AddWithValue("@subjectId", subjectId);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var studentId = reader.GetInt32(0);
                var date = DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture);
                var score = Convert.ToDecimal(reader.GetDouble(2));
                monthlyScores[(studentId, date)] = score;
                if (!periodScores.TryGetValue(studentId, out var scores))
                {
                    scores = [];
                    periodScores.Add(studentId, scores);
                }
                scores.Add(score);
            }
        }

        return students.Select(student =>
        {
            var meetingScores = activeMeetings.ToDictionary(
                meeting => meeting.MeetingDate,
                meeting => monthlyScores.TryGetValue((student.Id, meeting.MeetingDate), out var score)
                    ? (decimal?)score
                    : null);
            if (!periodScores.TryGetValue(student.Id, out var scores) || scores.Count == 0)
            {
                return new DailyGradeRow(
                    student.Id,
                    student.Name,
                    student.Nisn,
                    meetingScores,
                    null,
                    0,
                    "Belum ada nilai harian");
            }

            var average = scores.Average();
            var formula = $"NH = ({string.Join(" + ", scores.Select(score => score.ToString("0.##", CultureInfo.CurrentCulture)))}) ÷ {scores.Count} = {average:0.##}";
            return new DailyGradeRow(
                student.Id,
                student.Name,
                student.Nisn,
                meetingScores,
                average,
                scores.Count,
                formula);
        }).ToList();
    }

    public void SaveDailyScores(
        int periodId,
        int classroomId,
        int subjectId,
        DateOnly meetingDate,
        IReadOnlyList<(int StudentId, decimal? Score)> scores)
    {
        SaveDailyScores(
            periodId,
            classroomId,
            subjectId,
            new Dictionary<DateOnly, IReadOnlyList<(int StudentId, decimal? Score)>>
            {
                [meetingDate] = scores
            });
    }

    public void SaveDailyScores(
        int periodId,
        int classroomId,
        int subjectId,
        IReadOnlyDictionary<DateOnly, IReadOnlyList<(int StudentId, decimal? Score)>> scoresByDate)
    {
        if (scoresByDate.Keys.Any(date => !IsLearningWeekday(date)))
        {
            throw new ArgumentException("Penilaian harian hanya dijadwalkan pada hari Senin sampai Kamis.");
        }
        if (scoresByDate.Values.SelectMany(scores => scores).Any(item => item.Score is < 0 or > 100))
        {
            throw new ArgumentOutOfRangeException(nameof(scoresByDate), "Nilai harus berada pada rentang 0–100.");
        }

        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var dateEntry in scoresByDate)
        {
            int meetingId;
            using (var meetingCommand = connection.CreateCommand())
            {
                meetingCommand.Transaction = transaction;
                meetingCommand.CommandText =
                    """
                    SELECT Id, IsTeachingDay FROM LessonMeetings
                    WHERE AcademicPeriodId = @periodId AND ClassroomId = @classroomId
                      AND SubjectId = @subjectId AND MeetingDate = @meetingDate;
                    """;
                AddMeetingParameters(meetingCommand, periodId, classroomId, subjectId, dateEntry.Key);
                using var reader = meetingCommand.ExecuteReader();
                if (!reader.Read() || reader.GetInt32(1) != 1)
                {
                    throw new InvalidOperationException("Tanggal ini tidak tercatat sebagai hari belajar aktif.");
                }
                meetingId = reader.GetInt32(0);
            }

            foreach (var item in dateEntry.Value)
            {
                using var enrollmentCommand = connection.CreateCommand();
                enrollmentCommand.Transaction = transaction;
                enrollmentCommand.CommandText =
                    """
                    SELECT EXISTS (
                        SELECT 1 FROM Enrollments e JOIN Students s ON s.Id = e.StudentId AND s.IsActive = 1
                        WHERE e.StudentId = @studentId AND e.ClassroomId = @classroomId
                          AND e.AcademicPeriodId = @periodId
                    );
                    """;
                enrollmentCommand.Parameters.AddWithValue("@studentId", item.StudentId);
                enrollmentCommand.Parameters.AddWithValue("@classroomId", classroomId);
                enrollmentCommand.Parameters.AddWithValue("@periodId", periodId);
                if (Convert.ToInt32(enrollmentCommand.ExecuteScalar()) != 1)
                {
                    throw new InvalidOperationException($"Siswa ID {item.StudentId} tidak terdaftar pada kelas dan periode ini.");
                }

                using var scoreCommand = connection.CreateCommand();
                scoreCommand.Transaction = transaction;
                if (item.Score is null)
                {
                    scoreCommand.CommandText =
                        "DELETE FROM DailyScores WHERE LessonMeetingId = @meetingId AND StudentId = @studentId;";
                }
                else
                {
                    scoreCommand.CommandText =
                        """
                        INSERT INTO DailyScores (LessonMeetingId, StudentId, Score, UpdatedAt)
                        VALUES (@meetingId, @studentId, @score, datetime('now'))
                        ON CONFLICT(LessonMeetingId, StudentId) DO UPDATE SET
                            Score = excluded.Score, UpdatedAt = datetime('now');
                        """;
                    scoreCommand.Parameters.AddWithValue("@score", (double)item.Score.Value);
                }
                scoreCommand.Parameters.AddWithValue("@meetingId", meetingId);
                scoreCommand.Parameters.AddWithValue("@studentId", item.StudentId);
                scoreCommand.ExecuteNonQuery();
            }
        }

        transaction.Commit();
    }

    public void SaveScores(
        int periodId,
        int classroomId,
        int subjectId,
        GradeComponent component,
        IReadOnlyList<(int StudentId, decimal? Score)> scores)
    {
        var column = component switch
        {
            GradeComponent.DailyAverage => "DailyAverage",
            GradeComponent.EarlySummative => "EarlySummative",
            GradeComponent.FinalSummative => "FinalSummative",
            _ => throw new ArgumentOutOfRangeException(nameof(component))
        };
        if (scores.Any(item => item.Score is < 0 or > 100))
        {
            throw new ArgumentOutOfRangeException(nameof(scores), "Nilai harus berada pada rentang 0–100.");
        }

        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var item in scores)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"""
                INSERT INTO Grades
                    (AcademicPeriodId, ClassroomId, SubjectId, StudentId, {column}, UpdatedAt)
                VALUES (@periodId, @classroomId, @subjectId, @studentId, @score, datetime('now'))
                ON CONFLICT(AcademicPeriodId, ClassroomId, SubjectId, StudentId)
                DO UPDATE SET {column} = excluded.{column}, UpdatedAt = datetime('now');
                """;
            command.Parameters.AddWithValue("@periodId", periodId);
            command.Parameters.AddWithValue("@classroomId", classroomId);
            command.Parameters.AddWithValue("@subjectId", subjectId);
            command.Parameters.AddWithValue("@studentId", item.StudentId);
            command.Parameters.AddWithValue("@score", item.Score is null ? DBNull.Value : (double)item.Score.Value);
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public GradeProgress GetProgress(int periodId, int subjectCount)
    {
        using var connection = database.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT
                (SELECT COUNT(*) FROM Enrollments e
                 JOIN Students s ON s.Id = e.StudentId AND s.IsActive = 1
                 WHERE e.AcademicPeriodId = @periodId),
                (SELECT COUNT(*) FROM (
                    SELECT DISTINCT ds.StudentId, lm.ClassroomId, lm.SubjectId
                    FROM DailyScores ds
                    JOIN LessonMeetings lm ON lm.Id = ds.LessonMeetingId AND lm.IsTeachingDay = 1
                    JOIN Students s ON s.Id = ds.StudentId AND s.IsActive = 1
                    WHERE lm.AcademicPeriodId = @periodId
                )) +
                COALESCE((
                    SELECT SUM(
                        (g.EarlySummative IS NOT NULL) +
                        (g.FinalSummative IS NOT NULL) +
                        (g.DailyAverage IS NOT NULL AND NOT EXISTS (
                            SELECT 1 FROM DailyScores ds
                            JOIN LessonMeetings lm ON lm.Id = ds.LessonMeetingId AND lm.IsTeachingDay = 1
                            WHERE ds.StudentId = g.StudentId
                              AND lm.AcademicPeriodId = g.AcademicPeriodId
                              AND lm.ClassroomId = g.ClassroomId
                              AND lm.SubjectId = g.SubjectId
                        ))
                    )
                    FROM Grades g
                    JOIN Students s ON s.Id = g.StudentId AND s.IsActive = 1
                    WHERE g.AcademicPeriodId = @periodId
                ), 0);
            """;
        command.Parameters.AddWithValue("@periodId", periodId);
        using var reader = command.ExecuteReader();
        reader.Read();
        var enrolledStudents = reader.GetInt32(0);
        var filled = reader.GetInt32(1);
        var total = enrolledStudents * subjectCount * 3;
        return new GradeProgress(filled, total);
    }

    private static decimal? ReadScore(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : Convert.ToDecimal(reader.GetDouble(ordinal));

    private static bool IsLearningWeekday(DateOnly date) =>
        date.DayOfWeek is DayOfWeek.Monday or DayOfWeek.Tuesday or DayOfWeek.Wednesday or DayOfWeek.Thursday;

    private static void AddMeetingParameters(
        SqliteCommand command,
        int periodId,
        int classroomId,
        int subjectId,
        DateOnly date)
    {
        command.Parameters.AddWithValue("@periodId", periodId);
        command.Parameters.AddWithValue("@classroomId", classroomId);
        command.Parameters.AddWithValue("@subjectId", subjectId);
        command.Parameters.AddWithValue("@meetingDate", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }
}