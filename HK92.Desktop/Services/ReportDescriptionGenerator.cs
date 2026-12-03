using System;
using System.Collections.Generic;
using System.Linq;
using HK92.Desktop.Models;

namespace HK92.Desktop.Services
{
    public class ReportDescriptionGenerator
    {
        public string ComputePredicate(decimal? score, decimal kktp)
        {
            if (!score.HasValue)
                return "-";

            decimal val = score.Value;
            if (val < kktp)
                return "D";

            decimal span = 100m - kktp;
            if (span <= 0m)
                return "A";

            decimal step = span / 3m;
            if (val >= kktp + (2m * step))
                return "A";
            if (val >= kktp + step)
                return "B";

            return "C";
        }

        public void ApplyAutoEvaluation(
            DirectReportRowModel row,
            IReadOnlyList<LearningObjectiveItem> objectives,
            decimal kktp,
            bool forceOverwriteManual = false)
        {
            if (row == null)
                return;

            row.Predicate = ComputePredicate(row.FinalScore, kktp);

            if (!row.FinalScore.HasValue)
            {
                if (!row.IsDescriptionManuallyEdited || forceOverwriteManual)
                {
                    row.MasteredDescription = string.Empty;
                    row.NeedsGuidanceDescription = string.Empty;
                    row.CombinedReportDescription = string.Empty;
                }
                return;
            }

            if (row.IsDescriptionManuallyEdited && !forceOverwriteManual)
                return;

            var activeTps = objectives?
                .Where(o => o.IsSelected && !string.IsNullOrWhiteSpace(o.Description))
                .Select(o => o.Description.Trim().TrimEnd('.'))
                .ToList() ?? new List<string>();

            decimal score = row.FinalScore.Value;
            string subjectLabel = string.IsNullOrWhiteSpace(row.SubjectName) ? "mata pelajaran ini" : row.SubjectName.Trim();
            string tpPhrase = activeTps.Count > 0
                ? string.Join(", ", activeTps)
                : $"materi pembelajaran {subjectLabel} pada semester ini";

            if (score < kktp)
            {
                row.MasteredDescription = string.Empty;
                row.NeedsGuidanceDescription = $"Perlu bimbingan dan pendampingan dalam hal {tpPhrase}.";
                row.CombinedReportDescription = row.NeedsGuidanceDescription;
            }
            else if (row.Predicate == "A" || score >= 85m)
            {
                row.MasteredDescription = $"Mencapai Kompetensi dengan sangat baik dalam hal {tpPhrase}.";
                row.NeedsGuidanceDescription = string.Empty;
                row.CombinedReportDescription = row.MasteredDescription;
            }
            else if (row.Predicate == "B" || score >= 75m)
            {
                row.MasteredDescription = $"Mencapai Kompetensi dengan baik dalam hal {tpPhrase}.";
                row.NeedsGuidanceDescription = string.Empty;
                row.CombinedReportDescription = row.MasteredDescription;
            }
            else
            {
                row.MasteredDescription = $"Mencapai Kompetensi dengan cukup baik dalam hal {tpPhrase}.";
                row.NeedsGuidanceDescription = string.Empty;
                row.CombinedReportDescription = row.MasteredDescription;
            }

            row.IsDescriptionManuallyEdited = false;
        }
    }
}