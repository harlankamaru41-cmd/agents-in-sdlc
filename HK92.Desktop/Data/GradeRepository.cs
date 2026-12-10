using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace HK92.Desktop.Data;

public sealed record SynthesizedComponentDto(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("index")] int Index,
    [property: JsonPropertyName("score")] int Score,
    [property: JsonPropertyName("source")] string Source
);

public sealed record StudentGradeSyncItemDto(
    [property: JsonPropertyName("anggota_rombel_id")] string AnggotaRombelId,
    [property: JsonPropertyName("nisn")] string Nisn,
    [property: JsonPropertyName("nama_siswa")] string NamaSiswa,
    [property: JsonPropertyName("nilai_rapor")] int NilaiRapor,
    [property: JsonPropertyName("components")] IReadOnlyList<SynthesizedComponentDto> Components,
    [property: JsonPropertyName("tp_dikuasai")] string TpDikuasai,
    [property: JsonPropertyName("tp_perlu_peningkatan")] string TpPerluPeningkatan,
    [property: JsonPropertyName("validation_status")] string ValidationStatus
);

public sealed record StudentGradeSyncPayload(
    [property: JsonPropertyName("semester_id")] string SemesterId,
    [property: JsonPropertyName("rombel_nama")] string RombelNama,
    [property: JsonPropertyName("mapel_nama")] string MapelNama,
    [property: JsonPropertyName("exported_at")] string ExportedAt,
    [property: JsonPropertyName("students")] IReadOnlyList<StudentGradeSyncItemDto> Students
);

public sealed class GradeRepository(Database database, AcademicRepository academic)
{
    public int EnsureClassroomEnrollments(int periodId, int classroomId)
    {
        using var connection = database.OpenConnection();

        string? targetClassName = null;
        using (var clsCmd = connection.CreateCommand())
        {
            clsCmd.CommandText = "SELECT Name FROM Classrooms WHERE Id = @cid LIMIT 1;";
            clsCmd.Parameters.AddWithValue("@cid", classroomId);
            object? raw = clsCmd.ExecuteScalar();
            if (raw != null && raw != DBNull.Value)
                targetClassName = Convert.ToString(raw)?.Trim();
        }

        if (string.IsNullOrWhiteSpace(targetClassName))
            return 0;

        string digits = Regex.Replace(targetClassName, @"[^0-9]", "");

        var matchingClassIds = new List<int> { classroomId };
        using (var matchCmd = connection.CreateCommand())
        {
            matchCmd.CommandText = "SELECT Id, Name FROM Classrooms;";
            using var r = matchCmd.ExecuteReader();
            while (r.Read())
            {
                int id = r.GetInt32(0);
                string cName = r.IsDBNull(1) ? "" : r.GetString(1).Trim();
                string cDigits = Regex.Replace(cName, @"[^0-9]", "");

                bool isMatch =
                    string.Equals(cName, targetClassName, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(digits) && string.Equals(cDigits, digits, StringComparison.OrdinalIgnoreCase));

                if (isMatch && !matchingClassIds.Contains(id))
                    matchingClassIds.Add(id);
            }
        }

        string inClause = string.Join(",", matchingClassIds);
        int affected = 0;

        if (matchingClassIds.Count > 1)
        {
            using var updateExistingPeriodCmd = connection.CreateCommand();
            updateExistingPeriodCmd.CommandText = $"""
                UPDATE Enrollments
                SET ClassroomId = @targetClassroomId
                WHERE AcademicPeriodId = @periodId
                  AND ClassroomId IN ({inClause})
                  AND ClassroomId <> @targetClassroomId;
                """;
            updateExistingPeriodCmd.Parameters.AddWithValue("@targetClassroomId", classroomId);
            updateExistingPeriodCmd.Parameters.AddWithValue("@periodId", periodId);
            affected += updateExistingPeriodCmd.ExecuteNonQuery();
        }

        using (var syncFromAnyPeriodCmd = connection.CreateCommand())
        {
            syncFromAnyPeriodCmd.CommandText = $"""
                INSERT INTO Enrollments (StudentId, ClassroomId, AcademicPeriodId)
                SELECT DISTINCT e.StudentId, @targetClassroomId, @periodId
                FROM Enrollments e
                JOIN Students s ON s.Id = e.StudentId AND s.IsActive = 1
                WHERE e.ClassroomId IN ({inClause})
                  AND NOT EXISTS (
                      SELECT 1 FROM Enrollments cur
                      WHERE cur.StudentId = e.StudentId
                        AND cur.AcademicPeriodId = @periodId
                  );
                """;
            syncFromAnyPeriodCmd.Parameters.AddWithValue("@targetClassroomId", classroomId);
            syncFromAnyPeriodCmd.Parameters.AddWithValue("@periodId", periodId);
            affected += syncFromAnyPeriodCmd.ExecuteNonQuery();
        }

        if (TableExists(connection, "DirectReportGrades"))
        {
            using var syncFromReportCmd = connection.CreateCommand();
            syncFromReportCmd.CommandText = """
                INSERT INTO Enrollments (StudentId, ClassroomId, AcademicPeriodId)
                SELECT DISTINCT s.Id, @targetClassroomId, @periodId
                FROM Students s
                JOIN DirectReportGrades d
                  ON (d.StudentLocalId = s.Id OR LOWER(TRIM(d.StudentName)) = LOWER(TRIM(s.FullName)))
                WHERE s.IsActive = 1
                  AND (
                      LOWER(TRIM(d.ClassroomName)) = LOWER(TRIM(@clsName))
                      OR (@digits <> '' AND LOWER(TRIM(d.ClassroomName)) = LOWER('kelas ' || @digits))
                  )
                  AND NOT EXISTS (
                      SELECT 1 FROM Enrollments cur
                      WHERE cur.StudentId = s.Id
                        AND cur.AcademicPeriodId = @periodId
                  );
                """;
            syncFromReportCmd.Parameters.AddWithValue("@targetClassroomId", classroomId);
            syncFromReportCmd.Parameters.AddWithValue("@periodId", periodId);
            syncFromReportCmd.Parameters.AddWithValue("@clsName", targetClassName);
            syncFromReportCmd.Parameters.AddWithValue("@digits", digits);
            affected += syncFromReportCmd.ExecuteNonQuery();
        }

        return affected;
    }

    public IReadOnlyList<GradeRow> GetRows(int periodId, int classroomId, int subjectId)
    {
        EnsureClassroomEnrollments(periodId, classroomId);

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

    /// <summary>
    /// Membangkitkan komponen rincian nilai (TP 1..N + SAS) secara deterministik dari Nilai Akhir Rapor
    /// dengan menjaga komponen berstatus 'Manual' atau IsLocked = 1 agar tidak pernah ditimpa.
    /// </summary>
    public IReadOnlyList<SynthesizedComponentDto> SynthesizeReverseGrades(
        int periodId,
        int classroomId,
        int subjectId,
        int studentId,
        int targetFinalScore,
        int tpCount = 3)
    {
        if (targetFinalScore is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(targetFinalScore), "Nilai akhir rapor harus 0–100.");
        if (tpCount < 1)
            throw new ArgumentOutOfRangeException(nameof(tpCount), "Jumlah TP minimal 1.");

        using var connection = database.OpenConnection();

        string? anggotaRombelId = null;
        using (var studentCmd = connection.CreateCommand())
        {
            studentCmd.CommandText = "SELECT DapodikAnggotaRombelId FROM Students WHERE Id = @sid LIMIT 1;";
            studentCmd.Parameters.AddWithValue("@sid", studentId);
            var rawUuid = studentCmd.ExecuteScalar();
            if (rawUuid is not null && rawUuid != DBNull.Value)
                anggotaRombelId = Convert.ToString(rawUuid)?.Trim();
        }

        // Ambil komponen yang sudah ada beserta status pengunciannya
        var existing = new Dictionary<(string Type, int Index), (int Score, string Source, bool IsLocked)>();
        using (var loadCmd = connection.CreateCommand())
        {
            loadCmd.CommandText =
                """
                SELECT ComponentType, ComponentIndex, NumericScore, SourceType, IsLocked
                FROM AssessmentScores
                WHERE AcademicPeriodId = @periodId
                  AND ClassroomId = @classroomId
                  AND SubjectId = @subjectId
                  AND StudentId = @studentId;
                """;
            loadCmd.Parameters.AddWithValue("@periodId", periodId);
            loadCmd.Parameters.AddWithValue("@classroomId", classroomId);
            loadCmd.Parameters.AddWithValue("@subjectId", subjectId);
            loadCmd.Parameters.AddWithValue("@studentId", studentId);
            using var reader = loadCmd.ExecuteReader();
            while (reader.Read())
            {
                var type = reader.GetString(0);
                var idx = reader.GetInt32(1);
                var score = reader.GetInt32(2);
                var src = reader.GetString(3);
                var locked = reader.GetInt32(4) == 1 || string.Equals(src, "Manual", StringComparison.OrdinalIgnoreCase);
                existing[(type, idx)] = (score, src, locked);
            }
        }

        // Susun slot K komponen: TP 1..tpCount dan SAS (index 0)
        var slots = new List<(string Type, int Index)>();
        for (int i = 1; i <= tpCount; i++)
            slots.Add(("TP", i));
        slots.Add(("SAS", 0));

        int totalSlots = slots.Count;
        int lockedSum = 0;
        var mutableIndices = new List<int>();

        for (int i = 0; i < totalSlots; i++)
        {
            if (existing.TryGetValue(slots[i], out var item) && item.IsLocked)
                lockedSum += item.Score;
            else
                mutableIndices.Add(i);
        }

        var finalScores = new int[totalSlots];
        var finalSources = new string[totalSlots];

        for (int i = 0; i < totalSlots; i++)
        {
            if (existing.TryGetValue(slots[i], out var item) && item.IsLocked)
            {
                finalScores[i] = item.Score;
                finalSources[i] = item.Source;
            }
        }

        if (mutableIndices.Count > 0)
        {
            // Target jumlah K komponen agar Math.Round(sum / (double)K, 0, AwayFromZero) == targetFinalScore
            int desiredTotalSum = targetFinalScore * totalSlots;
            int remainingNeededSum = desiredTotalSum - lockedSum;

            // Pola variasi deterministik terkendali (±2..±4) berdasarkan StudentId dan indeks komponen
            int[] offsets = [-2, 2, -3, 3, -4, 4];
            int allocatedMutableSum = 0;

            for (int m = 0; m < mutableIndices.Count - 1; m++)
            {
                int slotIdx = mutableIndices[m];
                int baseEstimate = (int)Math.Round(
                    (remainingNeededSum - allocatedMutableSum) / (double)(mutableIndices.Count - m),
                    0,
                    MidpointRounding.AwayFromZero);
                int delta = offsets[(studentId + slotIdx) % offsets.Length];
                int candidate = Math.Clamp(baseEstimate + delta, 0, 100);

                finalScores[slotIdx] = candidate;
                finalSources[slotIdx] = "AutoSynthesized";
                allocatedMutableSum += candidate;
            }

            // Komponen bebas terakhir menjadi residu pengunci agar pembulatan tepat ke targetFinalScore
            int lastMutableSlot = mutableIndices[^1];
            int residual = Math.Clamp(remainingNeededSum - allocatedMutableSum, 0, 100);
            finalScores[lastMutableSlot] = residual;
            finalSources[lastMutableSlot] = "AutoSynthesized";

            // Koreksi mikro ±1 poin jika nilai batas ekstrem (0 atau 100) menggeser rata-rata pembulatan
            int currentSum = finalScores.Sum();
            int roundedNow = (int)Math.Round(currentSum / (double)totalSlots, 0, MidpointRounding.AwayFromZero);
            int guard = 0;
            while (roundedNow != targetFinalScore && guard < 20)
            {
                int step = roundedNow < targetFinalScore ? 1 : -1;
                bool adjusted = false;
                foreach (int idx in mutableIndices)
                {
                    int nextVal = finalScores[idx] + step;
                    if (nextVal is >= 0 and <= 100)
                    {
                        finalScores[idx] = nextVal;
                        adjusted = true;
                        break;
                    }
                }
                if (!adjusted) break;
                roundedNow = (int)Math.Round(finalScores.Sum() / (double)totalSlots, 0, MidpointRounding.AwayFromZero);
                guard++;
            }
        }

        using var transaction = connection.BeginTransaction();
        var output = new List<SynthesizedComponentDto>(totalSlots);

        for (int i = 0; i < totalSlots; i++)
        {
            var (type, index) = slots[i];
            int score = finalScores[i];
            string source = finalSources[i];
            bool isLocked = string.Equals(source, "Manual", StringComparison.OrdinalIgnoreCase);

            using var upsertCmd = connection.CreateCommand();
            upsertCmd.Transaction = transaction;
            upsertCmd.CommandText =
                """
                INSERT INTO AssessmentScores
                    (AcademicPeriodId, ClassroomId, SubjectId, StudentId, AnggotaRombelId,
                     ComponentType, ComponentIndex, NumericScore, SourceType, IsLocked, UpdatedAt)
                VALUES
                    (@periodId, @classroomId, @subjectId, @studentId, @anggotaRombelId,
                     @type, @index, @score, @source, @isLocked, datetime('now'))
                ON CONFLICT(AcademicPeriodId, ClassroomId, SubjectId, StudentId, ComponentType, ComponentIndex)
                DO UPDATE SET
                    AnggotaRombelId = COALESCE(excluded.AnggotaRombelId, AssessmentScores.AnggotaRombelId),
                    NumericScore = CASE WHEN AssessmentScores.IsLocked = 1 OR AssessmentScores.SourceType = 'Manual'
                                        THEN AssessmentScores.NumericScore
                                        ELSE excluded.NumericScore END,
                    UpdatedAt = datetime('now');
                """;
            upsertCmd.Parameters.AddWithValue("@periodId", periodId);
            upsertCmd.Parameters.AddWithValue("@classroomId", classroomId);
            upsertCmd.Parameters.AddWithValue("@subjectId", subjectId);
            upsertCmd.Parameters.AddWithValue("@studentId", studentId);
            upsertCmd.Parameters.AddWithValue("@anggotaRombelId", (object?)anggotaRombelId ?? DBNull.Value);
            upsertCmd.Parameters.AddWithValue("@type", type);
            upsertCmd.Parameters.AddWithValue("@index", index);
            upsertCmd.Parameters.AddWithValue("@score", score);
            upsertCmd.Parameters.AddWithValue("@source", source);
            upsertCmd.Parameters.AddWithValue("@isLocked", isLocked ? 1 : 0);
            upsertCmd.ExecuteNonQuery();

            output.Add(new SynthesizedComponentDto(type, index, score, source));
        }

        transaction.Commit();
        return output;
    }

    /// <summary>
    /// Menyusun payload JSON baku StudentGradeSyncPayload untuk dikonsumsi oleh n8n AI Agent.
    /// </summary>
    public StudentGradeSyncPayload BuildN8nSyncPayload(int periodId, int classroomId, int subjectId)
    {
        var period = academic.GetPeriods().FirstOrDefault(p => p.Id == periodId)
            ?? throw new InvalidOperationException($"Periode akademik ID {periodId} tidak ditemukan.");
        var classroom = academic.GetClassrooms(includeInactive: true).FirstOrDefault(c => c.Id == classroomId)
            ?? throw new InvalidOperationException($"Kelas ID {classroomId} tidak ditemukan.");
        var subject = academic.GetSubjects(includeInactive: true).FirstOrDefault(s => s.Id == subjectId)
            ?? throw new InvalidOperationException($"Mata pelajaran ID {subjectId} tidak ditemukan.");

        string yearDigits = Regex.Replace(period.AcademicYear, @"[^0-9]", "");
        string startYear = yearDigits.Length >= 4 ? yearDigits[..4] : DateTime.Now.Year.ToString(CultureInfo.InvariantCulture);
        string semCode = string.Equals(period.Semester, "Genap", StringComparison.OrdinalIgnoreCase) ? "2" : "1";
        string semesterId = $"{startYear}{semCode}";

        var rows = GetRows(periodId, classroomId, subjectId);

        using var connection = database.OpenConnection();
        var uuidByStudentId = new Dictionary<int, string?>();
        using (var uuidCmd = connection.CreateCommand())
        {
            uuidCmd.CommandText = "SELECT Id, DapodikAnggotaRombelId FROM Students WHERE IsActive = 1;";
            using var r = uuidCmd.ExecuteReader();
            while (r.Read())
                uuidByStudentId[r.GetInt32(0)] = r.IsDBNull(1) ? null : r.GetString(1).Trim();
        }

        var studentItems = new List<StudentGradeSyncItemDto>(rows.Count);
        foreach (var row in rows)
        {
            int nilaiRapor = row.FinalScore.HasValue
                ? (int)Math.Round(row.FinalScore.Value, 0, MidpointRounding.AwayFromZero)
                : 0;

            var components = row.FinalScore.HasValue
                ? SynthesizeReverseGrades(periodId, classroomId, subjectId, row.StudentId, nilaiRapor)
                : Array.Empty<SynthesizedComponentDto>();

            var tpComponents = components.Where(c => c.Type == "TP").ToList();
            string tpDikuasai = string.Empty;
            string tpPerluPeningkatan = string.Empty;

            if (tpComponents.Count > 0)
            {
                int maxTpScore = tpComponents.Max(c => c.Score);
                int minTpScore = tpComponents.Min(c => c.Score);
                var mastered = tpComponents.Where(c => c.Score == maxTpScore).Select(c => c.Index).ToList();
                tpDikuasai = string.Join(",", mastered);

                if (minTpScore < maxTpScore)
                {
                    var needsWork = tpComponents
                        .Where(c => c.Score == minTpScore && !mastered.Contains(c.Index))
                        .Select(c => c.Index);
                    tpPerluPeningkatan = string.Join(",", needsWork);
                }
            }

            uuidByStudentId.TryGetValue(row.StudentId, out var rawUuid);
            bool hasUuid = !string.IsNullOrWhiteSpace(rawUuid);
            bool hasScore = row.FinalScore.HasValue;

            string validationStatus = (hasUuid, hasScore) switch
            {
                (true, true) => "VALID",
                (false, true) => "MISSING_DAPODIK_UUID",
                (true, false) => "INCOMPLETE_SCORE",
                _ => "MISSING_UUID_AND_SCORE"
            };

            studentItems.Add(new StudentGradeSyncItemDto(
                AnggotaRombelId: rawUuid ?? string.Empty,
                Nisn: row.StudentNumber ?? string.Empty,
                NamaSiswa: row.FullName,
                NilaiRapor: nilaiRapor,
                Components: components,
                TpDikuasai: tpDikuasai,
                TpPerluPeningkatan: tpPerluPeningkatan,
                ValidationStatus: validationStatus));
        }

        return new StudentGradeSyncPayload(
            SemesterId: semesterId,
            RombelNama: classroom.Name,
            MapelNama: subject.Name,
            ExportedAt: DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture),
            Students: studentItems);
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
                int defaultTeaching = IsDefaultSchoolDay(date) ? 1 : 0;

                using var insert = connection.CreateCommand();
                insert.Transaction = transaction;
                insert.CommandText =
                    """
                    INSERT INTO LessonMeetings
                        (AcademicPeriodId, ClassroomId, SubjectId, MeetingDate, IsTeachingDay)
                    VALUES (@periodId, @classroomId, @subjectId, @meetingDate, @isTeaching)
                    ON CONFLICT(AcademicPeriodId, ClassroomId, SubjectId, MeetingDate) DO NOTHING;
                    """;
                AddMeetingParameters(insert, periodId, classroomId, subjectId, date);
                insert.Parameters.AddWithValue("@isTeaching", defaultTeaching);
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
        EnsureClassroomEnrollments(periodId, classroomId);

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
            var meetingScores = meetings.ToDictionary(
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
        if (scoresByDate.Values.SelectMany(scores => scores).Any(item => item.Score is < 0 or > 100))
        {
            throw new ArgumentOutOfRangeException(nameof(scoresByDate), "Nilai harus berada pada rentang 0–100.");
        }

        using var connection = database.OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var dateEntry in scoresByDate)
        {
            bool hasAnyScore = dateEntry.Value.Any(v => v.Score.HasValue);

            using (var ensureMeetingCmd = connection.CreateCommand())
            {
                ensureMeetingCmd.Transaction = transaction;
                ensureMeetingCmd.CommandText = hasAnyScore
                    ? """
                      INSERT INTO LessonMeetings
                          (AcademicPeriodId, ClassroomId, SubjectId, MeetingDate, IsTeachingDay)
                      VALUES (@periodId, @classroomId, @subjectId, @meetingDate, 1)
                      ON CONFLICT(AcademicPeriodId, ClassroomId, SubjectId, MeetingDate)
                      DO UPDATE SET IsTeachingDay = 1;
                      """
                    : """
                      INSERT INTO LessonMeetings
                          (AcademicPeriodId, ClassroomId, SubjectId, MeetingDate, IsTeachingDay)
                      VALUES (@periodId, @classroomId, @subjectId, @meetingDate, 1)
                      ON CONFLICT(AcademicPeriodId, ClassroomId, SubjectId, MeetingDate) DO NOTHING;
                      """;
                AddMeetingParameters(ensureMeetingCmd, periodId, classroomId, subjectId, dateEntry.Key);
                ensureMeetingCmd.ExecuteNonQuery();
            }

            int meetingId;
            using (var meetingCommand = connection.CreateCommand())
            {
                meetingCommand.Transaction = transaction;
                meetingCommand.CommandText =
                    """
                    SELECT Id FROM LessonMeetings
                    WHERE AcademicPeriodId = @periodId AND ClassroomId = @classroomId
                      AND SubjectId = @subjectId AND MeetingDate = @meetingDate;
                    """;
                AddMeetingParameters(meetingCommand, periodId, classroomId, subjectId, dateEntry.Key);
                meetingId = Convert.ToInt32(meetingCommand.ExecuteScalar());
            }

            foreach (var item in dateEntry.Value)
            {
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
public sealed record DailySynthesisSummary(
    int ClassroomId,
    int SubjectId,
    int ProcessedStudents,
    int SkippedStudentsWithoutReportScore,
    IReadOnlyList<string> MeetingDatesUsed);

public DailySynthesisSummary SynthesizeAndSaveDailyScoresFromReport(
    int periodId,
    int classroomId,
    int subjectId,
    int? year = null,
    int? month = null)
{
    var rows = GetRows(periodId, classroomId, subjectId);

    // 1. Tentukan daftar tanggal pertemuan mengajar (IsTeachingDay = 1)
    var teachingDates = new List<DateOnly>();
    using (var connection = database.OpenConnection())
    using (var cmd = connection.CreateCommand())
    {
        cmd.CommandText =
            """
            SELECT DISTINCT MeetingDate
            FROM LessonMeetings
            WHERE AcademicPeriodId = @periodId
              AND ClassroomId = @classroomId
              AND SubjectId = @subjectId
              AND IsTeachingDay = 1
            ORDER BY MeetingDate;
            """;
        cmd.Parameters.AddWithValue("@periodId", periodId);
        cmd.Parameters.AddWithValue("@classroomId", classroomId);
        cmd.Parameters.AddWithValue("@subjectId", subjectId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            teachingDates.Add(DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
    }

    // Jika belum ada jadwal pertemuan di database, inisialisasi bulan berjalan / bulan parameter
    if (teachingDates.Count == 0)
    {
        var now = DateOnly.FromDateTime(DateTime.Today);
        var generatedMeetings = GetLessonMeetings(periodId, classroomId, subjectId, year ?? now.Year, month ?? now.Month);
        teachingDates = generatedMeetings
            .Where(m => m.IsTeachingDay)
            .Select(m => m.MeetingDate)
            .ToList();
    }

    if (teachingDates.Count == 0)
    {
        throw new InvalidOperationException("Tidak ditemukan hari efektif mengajar (IsTeachingDay = 1) untuk kelas dan mata pelajaran ini.");
    }

    // 2. Bangun matriks nilai harian per tanggal berdasarkan hasil SynthesizeReverseGrades
    var scoresByDate = teachingDates.ToDictionary(
        d => d,
        _ => new List<(int StudentId, decimal? Score)>());
    // Ambil nilai rapor langsung dari Menu Input Rapor (DirectReportGrades) sebagai prioritas utama (Opsi 2)
    var directReportById = new Dictionary<int, decimal>();
    var directReportByName = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
    using (var drConn = database.OpenConnection())
    if (TableExists(drConn, "DirectReportGrades"))
    {
        string clsName = "";
        string subjName = "";
        string acadYear = "";
        string semester = "";

        using (var metaCmd = drConn.CreateCommand())
        {
            metaCmd.CommandText = """
                SELECT
                    (SELECT Name FROM Classrooms WHERE Id = @cid LIMIT 1),
                    (SELECT Name FROM Subjects WHERE Id = @sid LIMIT 1),
                    (SELECT AcademicYear FROM AcademicPeriods WHERE Id = @pid LIMIT 1),
                    (SELECT Semester FROM AcademicPeriods WHERE Id = @pid LIMIT 1);
                """;
            metaCmd.Parameters.AddWithValue("@cid", classroomId);
            metaCmd.Parameters.AddWithValue("@sid", subjectId);
            metaCmd.Parameters.AddWithValue("@pid", periodId);
            using var mr = metaCmd.ExecuteReader();
            if (mr.Read())
            {
                clsName = mr.IsDBNull(0) ? "" : mr.GetString(0).Trim();
                subjName = mr.IsDBNull(1) ? "" : mr.GetString(1).Trim();
                acadYear = mr.IsDBNull(2) ? "" : mr.GetString(2).Trim();
                semester = mr.IsDBNull(3) ? "" : mr.GetString(3).Trim();
            }
        }

        string digits = new string(clsName.Where(char.IsDigit).ToArray());
        using var drCmd = drConn.CreateCommand();
        drCmd.CommandText = """
            SELECT StudentLocalId, StudentName, FinalScore
            FROM DirectReportGrades
            WHERE FinalScore IS NOT NULL
              AND LOWER(TRIM(SubjectName)) = LOWER(TRIM(@subj))
              AND LOWER(TRIM(AcademicYear)) = LOWER(TRIM(@year))
              AND LOWER(TRIM(Semester)) = LOWER(TRIM(@sem))
              AND (
                  LOWER(TRIM(ClassroomName)) = LOWER(TRIM(@cls))
                  OR (@digits <> '' AND LOWER(TRIM(ClassroomName)) = LOWER('kelas ' || @digits))
                  OR (@digits <> '' AND TRIM(ClassroomName) = @digits)
              );
            """;
        drCmd.Parameters.AddWithValue("@subj", subjName);
        drCmd.Parameters.AddWithValue("@year", acadYear);
        drCmd.Parameters.AddWithValue("@sem", semester);
        drCmd.Parameters.AddWithValue("@cls", clsName);
        drCmd.Parameters.AddWithValue("@digits", digits);

        using var drReader = drCmd.ExecuteReader();
        while (drReader.Read())
        {
            int localId = drReader.GetInt32(0);
            string stName = drReader.IsDBNull(1) ? "" : drReader.GetString(1).Trim();
            decimal score = Convert.ToDecimal(drReader.GetDouble(2));
            if (localId > 0) directReportById[localId] = score;
            if (!string.IsNullOrWhiteSpace(stName)) directReportByName[stName] = score;
        }
        using (var stCmd = drConn.CreateCommand())
        {
            stCmd.CommandText = "SELECT Id, FullName FROM Students WHERE IsActive = 1;";
            using var stReader = stCmd.ExecuteReader();
            while (stReader.Read())
            {
                int sid = stReader.GetInt32(0);
                string sname = stReader.IsDBNull(1) ? "" : stReader.GetString(1).Trim();
                if (!directReportById.ContainsKey(sid) && directReportByName.TryGetValue(sname, out var sc))
                    directReportById[sid] = sc;
            }
        }
    }

    int processed = 0;
    int skipped = 0;

    foreach (var row in rows)
    {
        // Prioritas 1: Nilai dari Menu Input Rapor Langsung (DirectReportGrades)
        // Prioritas 2: Fallback ke FinalScore / DailyAverage reguler jika DirectReportGrades kosong
        decimal? directScore = null;
        if (directReportById.TryGetValue(row.StudentId, out var byId))
            directScore = byId;

        decimal? targetScore = directScore ?? row.FinalScore ?? row.DailyAverage;
        if (!targetScore.HasValue || targetScore.Value <= 0)
        {
            skipped++;
            foreach (var date in teachingDates)
                scoresByDate[date].Add((row.StudentId, null));
            continue;
        }

        int roundedTarget = (int)Math.Round(targetScore.Value, 0, MidpointRounding.AwayFromZero);
        var components = SynthesizeReverseGrades(periodId, classroomId, subjectId, row.StudentId, roundedTarget);
        var tpScores = components
            .Where(c => c.Type == "TP")
            .OrderBy(c => c.Index)
            .Select(c => (decimal)c.Score)
            .ToList();

        if (tpScores.Count == 0)
            tpScores.Add(roundedTarget);

        // Distribusikan nilai TP secara merata ke tanggal-tanggal pertemuan dan pastikan rata-ratanya presisi
        for (int i = 0; i < teachingDates.Count; i++)
        {
            decimal dailyScore = tpScores[i % tpScores.Count];
            scoresByDate[teachingDates[i]].Add((row.StudentId, dailyScore));
        }

        processed++;
    }

    // 3. Simpan ke SQLite dalam satu transaksi atomik
    SaveDailyScores(
        periodId,
        classroomId,
        subjectId,
        scoresByDate.ToDictionary(
            kv => kv.Key,
            kv => (IReadOnlyList<(int StudentId, decimal? Score)>)kv.Value));

    return new DailySynthesisSummary(
        classroomId,
        subjectId,
        processed,
        skipped,
        teachingDates.Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToList());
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

    private static bool IsDefaultSchoolDay(DateOnly date) =>
        date.DayOfWeek != DayOfWeek.Sunday;

    private static bool TableExists(SqliteConnection conn, string tableName)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type='table' AND name=@name LIMIT 1;";
        cmd.Parameters.AddWithValue("@name", tableName);
        return cmd.ExecuteScalar() != null;
    }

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


