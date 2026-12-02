namespace HK92.Desktop.Models;

public sealed record DifferentiationAnalysisResult(
    string SubjectName,
    string ClassroomName,
    string Phase,
    string Topic,
    decimal PassingScore,
    decimal ClassAverage,
    IReadOnlyList<GradeRow> NeedsGuidanceGroup,   // Kelompok A: Perlu Bimbingan (< KKTP)
    IReadOnlyList<GradeRow> ProficientGroup,      // Kelompok B: Cukup Mahir (KKTP s.d. KKTP + 12)
    IReadOnlyList<GradeRow> AdvancedGroup,        // Kelompok C: Sangat Mahir (> KKTP + 12)
    string WeakestMeetingNote);

public static class DifferentiationAnalyzer
{
    public static DifferentiationAnalysisResult Analyze(
        string subjectName,
        string classroomName,
        string phase,
        string topic,
        GradingSettings settings,
        IReadOnlyList<GradeRow> grades,
        IReadOnlyList<DailyGradeRow>? dailyGrades = null)
    {
        var scored = grades.Where(g => g.FinalScore.HasValue).ToList();
        var classAvg = scored.Count > 0
            ? Math.Round(scored.Average(g => g.FinalScore!.Value), 2)
            : 0m;

        var passing = settings.PassingScore;
        var advancedThreshold = Math.Min(95m, passing + 12m);

        var needsGuidance = scored
            .Where(g => g.FinalScore!.Value < passing)
            .OrderBy(g => g.FinalScore)
            .ToList();

        var proficient = scored
            .Where(g => g.FinalScore!.Value >= passing && g.FinalScore!.Value <= advancedThreshold)
            .OrderBy(g => g.FullName)
            .ToList();

        var advanced = scored
            .Where(g => g.FinalScore!.Value > advancedThreshold)
            .OrderByDescending(g => g.FinalScore)
            .ToList();

        var weakestNote = BuildDailyDetectionNote(dailyGrades, passing);

        return new DifferentiationAnalysisResult(
            subjectName,
            classroomName,
            phase,
            topic,
            passing,
            classAvg,
            needsGuidance,
            proficient,
            advanced,
            weakestNote);
    }

    private static string BuildDailyDetectionNote(
        IReadOnlyList<DailyGradeRow>? dailyGrades,
        decimal passing)
    {
        if (dailyGrades is null || dailyGrades.Count == 0)
        {
            return "Belum ada catatan nilai harian yang terdeteksi untuk kelas dan mata pelajaran ini.";
        }

        var meetingSummaries = dailyGrades
            .SelectMany(d => d.MeetingScores)
            .Where(kv => kv.Value.HasValue)
            .GroupBy(kv => kv.Key)
            .Select(g => new
            {
                Date = g.Key,
                Avg = g.Average(x => x.Value!.Value),
                BelowCount = g.Count(x => x.Value!.Value < passing),
                TotalCount = g.Count()
            })
            .OrderBy(x => x.Avg)
            .ToList();

        if (meetingSummaries.Count == 0)
        {
            return "Pertemuan harian sudah terdaftar, namun skor nilai harian siswa belum diisi.";
        }

        var lowest = meetingSummaries[0];
        if (lowest.Avg < passing)
        {
            return $"Terdeteksi {meetingSummaries.Count} pertemuan harian. Nilai terendah pada {lowest.Date:dd/MM/yyyy} dengan rata-rata {lowest.Avg:F1} (di bawah KKTP {passing:F0}; {lowest.BelowCount} dari {lowest.TotalCount} siswa belum tuntas).";
        }

        return $"Terdeteksi {meetingSummaries.Count} pertemuan harian dengan capaian di atas KKTP ({passing:F0}). Rata-rata terendah tercatat pada {lowest.Date:dd/MM/yyyy} ({lowest.Avg:F1}).";
    }
}