namespace HK92.Desktop.Models;

public sealed record Student(
    int Id,
    string FullName,
    string? StudentNumber,
    string? Nisn,
    bool IsActive,
    int? ClassroomId = null,
    string? ClassroomName = null);
