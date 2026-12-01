using System;
using System.Collections.Generic;

namespace HK92.Desktop.Models
{
    public sealed class P5PhotoItem
    {
        public string FilePath { get; set; } = string.Empty;
        public string Caption { get; set; } = string.Empty;
    }

    public sealed class P5ProjectReportRequest
    {
        public string SchoolName { get; set; } = string.Empty;
        public string AcademicYear { get; set; } = string.Empty;
        public string Semester { get; set; } = string.Empty;
        public string TeacherName { get; set; } = string.Empty;
        public string TeacherNip { get; set; } = string.Empty;
        public string PrincipalName { get; set; } = string.Empty;
        public string PrincipalNip { get; set; } = string.Empty;
        public string ClassName { get; set; } = string.Empty;
        public string Phase { get; set; } = "Fase B (Kelas 3-4 SD)";
        public string Theme { get; set; } = "Gaya Hidup Berkelanjutan";
        public string ProjectTitle { get; set; } = string.Empty;
        public string Dimensions { get; set; } = string.Empty;
        public string ActivityNarrative { get; set; } = string.Empty;
        public string ReflectionNotes { get; set; } = string.Empty;
        public DateTime ReportDate { get; set; } = DateTime.Today;
        public List<P5PhotoItem> Photos { get; set; } = new();
    }

    public static class P5ReferenceData
    {
        public static IReadOnlyList<string> Themes { get; } = new[]
        {
            "Gaya Hidup Berkelanjutan",
            "Kearifan Lokal",
            "Bhinneka Tunggal Ika",
            "Bangunlah Jiwa dan Raganya",
            "Rekayasa dan Teknologi",
            "Kewirausahaan"
        };

        public static IReadOnlyList<string> Phases { get; } = new[]
        {
            "Fase A (Kelas 1-2 SD)",
            "Fase B (Kelas 3-4 SD)",
            "Fase C (Kelas 5-6 SD)"
        };

        public static IReadOnlyList<string> Dimensions { get; } = new[]
        {
            "Beriman, Bertakwa kepada Tuhan YME, dan Berakhlak Mulia",
            "Berkebinekaan Global",
            "Bergotong Royong",
            "Mandiri",
            "Bernalar Kritis",
            "Kreatif"
        };
    }
}
