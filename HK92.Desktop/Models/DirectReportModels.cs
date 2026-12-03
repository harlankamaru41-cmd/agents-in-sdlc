using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HK92.Desktop.Models
{
    public enum ReportSubjectCategory
    {
        Wajib = 0,
        Pilihan = 1
    }

    public class StudentRosterItem
    {
        public int StudentLocalId { get; set; }
        public string Nis { get; set; } = string.Empty;
        public string Nisn { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string ClassroomName { get; set; } = string.Empty;
        public int FilledSubjectCount { get; set; }
        public int TotalSubjectCount { get; set; }

        public string DisplayLabel =>
            string.IsNullOrWhiteSpace(Nisn)
                ? $"{StudentName}  ({FilledSubjectCount}/{TotalSubjectCount} mapel)"
                : $"{StudentName} — {Nisn}  ({FilledSubjectCount}/{TotalSubjectCount})";

        public override string ToString() => DisplayLabel;
    }

    public class DirectReportRowModel : INotifyPropertyChanged
    {
        private int _no;
        private int _subjectId;
        private string _subjectName = string.Empty;
        private ReportSubjectCategory _subjectCategory = ReportSubjectCategory.Wajib;
        private int _subjectOrder = 1;
        private int _studentLocalId;
        private string _nis = string.Empty;
        private string _nisn = string.Empty;
        private string _studentName = string.Empty;
        private decimal? _finalScore;
        private string _predicate = "-";
        private bool _isPassedKktp;
        private string _masteredDescription = string.Empty;
        private string _needsGuidanceDescription = string.Empty;
        private string _combinedReportDescription = string.Empty;
        private bool _isDescriptionManuallyEdited;

        public int No
        {
            get => _no;
            set { _no = value; OnPropertyChanged(); }
        }

        public int SubjectId
        {
            get => _subjectId;
            set { _subjectId = value; OnPropertyChanged(); }
        }

        public string SubjectName
        {
            get => _subjectName;
            set { _subjectName = value; OnPropertyChanged(); }
        }

        public ReportSubjectCategory SubjectCategory
        {
            get => _subjectCategory;
            set { _subjectCategory = value; OnPropertyChanged(); OnPropertyChanged(nameof(CategoryLabel)); }
        }

        public string CategoryLabel
        {
            get => _subjectCategory == ReportSubjectCategory.Pilihan ? "Mapel Pilihan" : "Mapel Wajib";
            set
            {
                _subjectCategory = string.Equals(value, "Mapel Pilihan", StringComparison.OrdinalIgnoreCase)
                    ? ReportSubjectCategory.Pilihan
                    : ReportSubjectCategory.Wajib;
                OnPropertyChanged();
                OnPropertyChanged(nameof(SubjectCategory));
            }
        }

        public int SubjectOrder
        {
            get => _subjectOrder;
            set { _subjectOrder = value; OnPropertyChanged(); }
        }

        public int StudentLocalId
        {
            get => _studentLocalId;
            set { _studentLocalId = value; OnPropertyChanged(); }
        }

        public string Nis
        {
            get => _nis;
            set { _nis = value; OnPropertyChanged(); }
        }

        public string Nisn
        {
            get => _nisn;
            set { _nisn = value; OnPropertyChanged(); }
        }

        public string StudentName
        {
            get => _studentName;
            set { _studentName = value; OnPropertyChanged(); }
        }

        public decimal? FinalScore
        {
            get => _finalScore;
            set { _finalScore = value; OnPropertyChanged(); }
        }

        public string Predicate
        {
            get => _predicate;
            set { _predicate = value; OnPropertyChanged(); }
        }

        public bool IsPassedKktp
        {
            get => _isPassedKktp;
            set { _isPassedKktp = value; OnPropertyChanged(); }
        }

        public string MasteredDescription
        {
            get => _masteredDescription;
            set
            {
                _masteredDescription = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HighestCompetencyDesc));
            }
        }

        public string NeedsGuidanceDescription
        {
            get => _needsGuidanceDescription;
            set
            {
                _needsGuidanceDescription = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ImprovementCompetencyDesc));
            }
        }

        public string HighestCompetencyDesc
        {
            get => _masteredDescription;
            set => MasteredDescription = value;
        }

        public string ImprovementCompetencyDesc
        {
            get => _needsGuidanceDescription;
            set => NeedsGuidanceDescription = value;
        }

        public string CombinedReportDescription
        {
            get => _combinedReportDescription;
            set { _combinedReportDescription = value; OnPropertyChanged(); }
        }

        public bool IsDescriptionManuallyEdited
        {
            get => _isDescriptionManuallyEdited;
            set { _isDescriptionManuallyEdited = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class LearningObjectiveItem
    {
        public int Id { get; set; }
        public string ClassroomName { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public string Semester { get; set; } = "Ganjil";
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsSelected { get; set; } = true;

        public override string ToString() =>
            string.IsNullOrWhiteSpace(Code) ? Description : $"[{Code}] {Description}";
    }

    public class StudentHomeroomSummary
    {
        public int StudentLocalId { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string Nis { get; set; } = string.Empty;
        public string Nisn { get; set; } = string.Empty;
        public string Phase { get; set; } = "C";
        public string CoCurricularNote { get; set; } = string.Empty;
        public string Extracurricular1Name { get; set; } = string.Empty;
        public string Extracurricular1Desc { get; set; } = string.Empty;
        public string Extracurricular2Name { get; set; } = string.Empty;
        public string Extracurricular2Desc { get; set; } = string.Empty;
        public int? SickDays { get; set; }
        public int? PermissionDays { get; set; }
        public int? AbsentDays { get; set; }
        public string HomeroomNote { get; set; } = string.Empty;
    }

    public class OfficialReportSchoolMetadata
    {
        public string SchoolName { get; set; } = string.Empty;
        public string SchoolAddress { get; set; } = string.Empty;
        public string ClassroomName { get; set; } = string.Empty;
        public string Phase { get; set; } = "C";
        public string SemesterNumber { get; set; } = "1";
        public string AcademicYear { get; set; } = "2026/2027";
        public string IssuePlaceAndDate { get; set; } = string.Empty;
        public string HomeroomTeacherName { get; set; } = string.Empty;
        public string HomeroomTeacherNip { get; set; } = string.Empty;
        public string PrincipalName { get; set; } = string.Empty;
        public string PrincipalNip { get; set; } = string.Empty;
    }

    public class OfficialReportSubjectLine
    {
        public int OrderNo { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public ReportSubjectCategory Category { get; set; } = ReportSubjectCategory.Wajib;
        public decimal? FinalScore { get; set; }
        public string CompetencyDescription { get; set; } = string.Empty;
    }

    public class OfficialReportExtracurricularLine
    {
        public int No { get; set; }
        public string ActivityName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public class OfficialStudentReportPackage
    {
        public OfficialReportSchoolMetadata Metadata { get; set; } = new();
        public string StudentName { get; set; } = string.Empty;
        public string Nis { get; set; } = string.Empty;
        public string Nisn { get; set; } = string.Empty;
        public List<OfficialReportSubjectLine> MandatorySubjects { get; set; } = new();
        public List<OfficialReportSubjectLine> ElectiveSubjects { get; set; } = new();
        public string CoCurricularNote { get; set; } = string.Empty;
        public List<OfficialReportExtracurricularLine> Extracurriculars { get; set; } = new();
        public int? SickDays { get; set; }
        public int? PermissionDays { get; set; }
        public int? AbsentDays { get; set; }
        public string HomeroomNote { get; set; } = string.Empty;
    }
}