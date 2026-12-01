namespace HK92.Desktop.Models;

public sealed record AcademicPeriod(int Id, string AcademicYear, string Semester, bool IsActive);

public sealed record SchoolProfile(
    string SchoolName,
    string Address,
    string TeacherName,
    string TeacherNip,
    string PrincipalName,
    string PrincipalNip);

public sealed record GradingSettings(
    decimal DailyWeight,
    decimal EarlySummativeWeight,
    decimal FinalSummativeWeight,
    decimal PassingScore);

public sealed record LookupItem(int Id, string Name);

public sealed record LessonMeeting(int Id, DateOnly MeetingDate, bool IsTeachingDay);

public enum GradeComponent
{
    DailyAverage,
    EarlySummative,
    FinalSummative
}

public sealed record GradeRow(
    int StudentId,
    string FullName,
    string? StudentNumber,
    decimal? DailyAverage,
    decimal? EarlySummative,
    decimal? FinalSummative,
    decimal? FinalScore,
    string Status);

public sealed record GradeProgress(int Filled, int Total);

public sealed record DailyGradeRow(
    int StudentId,
    string FullName,
    string? StudentNumber,
    IReadOnlyDictionary<DateOnly, decimal?> MeetingScores,
    decimal? Average,
    int ScoredMeetings,
    string Formula);
