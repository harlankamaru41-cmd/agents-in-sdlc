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

        var weakestNote = "Capaian nilai harian per pertemuan terpantau merata.";
        if (dailyGrades is { Count: > 0 })
        {
            var lowestMeeting = dailyGrades
                .SelectMany(d => d.MeetingScores)
                .Where(kv => kv.Value.HasValue)
                .GroupBy(kv => kv.Key)
                .Select(g => new { Date = g.Key, Avg = g.Average(x => x.Value!.Value) })
                .OrderBy(x => x.Avg)
                .FirstOrDefault();

            if (lowestMeeting is not null && lowestMeeting.Avg < passing)
            {
                weakestNote = $"Nilai terendah ditemukan pada pertemuan tanggal {lowestMeeting.Date:dd/MM/yyyy} dengan rata-rata kelas {lowestMeeting.Avg:F1} (di bawah KKTP {passing:F0}).";
            }
        }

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
}
