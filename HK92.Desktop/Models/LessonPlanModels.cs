using HK92.Desktop.Models;

namespace HK92.Desktop.Models;

public sealed record LessonPlanRecord(
    int Id,
    int? AcademicPeriodId,
    string ClassroomName,
    string SubjectName,
    string Phase,
    string Topic,
    string Duration,
    string LearningObjectives,
    string ContentMarkdown,
    string CreatedAt,
    string UpdatedAt);

public sealed record LessonPlanDraftRequest(
    SchoolProfile School,
    AcademicPeriod? Period,
    string ClassroomName,
    string SubjectName,
    string Phase,
    string Topic,
    string Duration,
    string LearningObjectives,
    string TeachingModel,
    string AdditionalNotes);