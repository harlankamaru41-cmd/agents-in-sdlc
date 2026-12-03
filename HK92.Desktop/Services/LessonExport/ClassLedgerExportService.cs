using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ClosedXML.Excel;
using HK92.Desktop.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

using QColor = QuestPDF.Infrastructure.Color;
using QDocument = QuestPDF.Fluent.Document;

namespace HK92.Desktop.Services.LessonExport
{
    public sealed class ClassLedgerStudentRow
    {
        public int No { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string NisNisn { get; set; } = string.Empty;
        public Dictionary<string, decimal?> ScoresBySubject { get; } = new(StringComparer.OrdinalIgnoreCase);
        public decimal TotalScore => ScoresBySubject.Values.Where(v => v.HasValue).Sum(v => v!.Value);
        public int FilledCount => ScoresBySubject.Values.Count(v => v.HasValue);
        public decimal? AverageScore => FilledCount > 0 ? Math.Round(TotalScore / FilledCount, 2) : null;
        public int? Rank { get; set; }
        public int SickDays { get; set; }
        public int PermitDays { get; set; }
        public int AbsentDays { get; set; }
    }

    public sealed class ClassLedgerPackage
    {
        public OfficialReportSchoolMetadata Metadata { get; set; } = new();
        public List<string> SubjectHeaders { get; set; } = new();
        public List<ClassLedgerStudentRow> Rows { get; set; } = new();
    }

    public sealed class ClassLedgerExportService
    {
        public void ExportToExcel(string filePath, ClassLedgerPackage ledger)
        {
            if (ledger.Rows.Count == 0)
                throw new InvalidOperationException("Tidak ada data siswa pada kelas terpilih untuk diekspor ke Leger.");

            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("Leger Nilai");

            int totalCols = 3 + ledger.SubjectHeaders.Count + 6;

            ws.Cell(1, 1).Value = $"LEGER NILAI RAPOR SISWA — {ledger.Metadata.SchoolName.ToUpperInvariant()}";
            ws.Range(1, 1, 1, totalCols).Merge().Style
                .Font.SetBold().Font.SetFontSize(13)
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            ws.Cell(2, 1).Value = $"Kelas: {ledger.Metadata.ClassroomName}   |   Semester: {ledger.Metadata.SemesterNumber}   |   Tahun Ajaran: {ledger.Metadata.AcademicYear}";
            ws.Range(2, 1, 2, totalCols).Merge().Style
                .Font.SetBold().Font.SetFontSize(10)
                .Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

            int headerRow = 4;
            ws.Cell(headerRow, 1).Value = "No";
            ws.Cell(headerRow, 2).Value = "Nama Peserta Didik";
            ws.Cell(headerRow, 3).Value = "NIS / NISN";

            for (int i = 0; i < ledger.SubjectHeaders.Count; i++)
                ws.Cell(headerRow, 4 + i).Value = ledger.SubjectHeaders[i];

            int colJml = 4 + ledger.SubjectHeaders.Count;
            int colAvg = colJml + 1;
            int colRank = colJml + 2;
            int colS = colJml + 3;
            int colI = colJml + 4;
            int colA = colJml + 5;

            ws.Cell(headerRow, colJml).Value = "Jumlah";
            ws.Cell(headerRow, colAvg).Value = "Rata-Rata";
            ws.Cell(headerRow, colRank).Value = "Peringkat";
            ws.Cell(headerRow, colS).Value = "S";
            ws.Cell(headerRow, colI).Value = "I";
            ws.Cell(headerRow, colA).Value = "A";

            var headerRange = ws.Range(headerRow, 1, headerRow, totalCols);
            headerRange.Style.Font.SetBold();
            headerRange.Style.Fill.SetBackgroundColor(XLColor.FromHtml("#77216F"));
            headerRange.Style.Font.SetFontColor(XLColor.White);
            headerRange.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
            headerRange.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
            headerRange.Style.Alignment.SetWrapText(true);
            ws.Row(headerRow).Height = 32;

            int rIdx = headerRow + 1;
            foreach (var row in ledger.Rows)
            {
                ws.Cell(rIdx, 1).Value = row.No;
                ws.Cell(rIdx, 1).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                ws.Cell(rIdx, 2).Value = row.StudentName;
                ws.Cell(rIdx, 3).Value = row.NisNisn;
                ws.Cell(rIdx, 3).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

                for (int i = 0; i < ledger.SubjectHeaders.Count; i++)
                {
                    string subj = ledger.SubjectHeaders[i];
                    var cell = ws.Cell(rIdx, 4 + i);
                    if (row.ScoresBySubject.TryGetValue(subj, out var sc) && sc.HasValue)
                        cell.Value = (double)sc.Value;
                    else
                        cell.Value = "-";
                    cell.Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                }

                ws.Cell(rIdx, colJml).Value = row.FilledCount > 0 ? (double)row.TotalScore : 0;
                ws.Cell(rIdx, colAvg).Value = row.AverageScore.HasValue ? (double)row.AverageScore.Value : 0;
                ws.Cell(rIdx, colAvg).Style.NumberFormat.Format = "0.00";
                ws.Cell(rIdx, colRank).Value = row.Rank.HasValue ? row.Rank.Value : "-";
                ws.Cell(rIdx, colS).Value = row.SickDays;
                ws.Cell(rIdx, colI).Value = row.PermitDays;
                ws.Cell(rIdx, colA).Value = row.AbsentDays;

                ws.Range(rIdx, colJml, rIdx, colA).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                rIdx++;
            }

            string[] statLabels = ["Rata-Rata Mapel", "Nilai Tertinggi", "Nilai Terendah"];
            for (int s = 0; s < statLabels.Length; s++)
            {
                int statRow = rIdx + s;
                ws.Range(statRow, 1, statRow, 3).Merge().Value = statLabels[s];
                ws.Range(statRow, 1, statRow, 3).Style.Font.SetBold().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);

                for (int i = 0; i < ledger.SubjectHeaders.Count; i++)
                {
                    string subj = ledger.SubjectHeaders[i];
                    var vals = ledger.Rows
                        .Select(x => x.ScoresBySubject.TryGetValue(subj, out var v) ? v : null)
                        .Where(v => v.HasValue)
                        .Select(v => v!.Value)
                        .ToList();

                    var cell = ws.Cell(statRow, 4 + i);
                    if (vals.Count > 0)
                    {
                        decimal statVal = s switch
                        {
                            0 => Math.Round(vals.Average(), 2),
                            1 => vals.Max(),
                            _ => vals.Min()
                        };
                        cell.Value = (double)statVal;
                        if (s == 0) cell.Style.NumberFormat.Format = "0.00";
                    }
                    else
                    {
                        cell.Value = "-";
                    }
                    cell.Style.Font.SetBold().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);
                }

                ws.Range(statRow, 1, statRow, totalCols).Style.Fill.SetBackgroundColor(XLColor.FromHtml("#FFF1D6"));
            }

            var tableRange = ws.Range(headerRow, 1, rIdx + 2, totalCols);
            tableRange.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            tableRange.Style.Border.SetInsideBorder(XLBorderStyleValues.Thin);

            int signRow = rIdx + 5;
            ws.Cell(signRow, 2).Value = "Mengetahui,\nKepala Sekolah";
            ws.Cell(signRow + 4, 2).Value = $"{ledger.Metadata.PrincipalName}\nNIP. {ledger.Metadata.PrincipalNip}";
            ws.Cell(signRow + 4, 2).Style.Font.SetBold();

            int rightSignCol = Math.Max(4, totalCols - 3);
            ws.Cell(signRow, rightSignCol).Value = $"{ledger.Metadata.IssuePlaceAndDate}\nWali Kelas {ledger.Metadata.ClassroomName}";
            ws.Cell(signRow + 4, rightSignCol).Value = $"{ledger.Metadata.HomeroomTeacherName}\nNIP. {ledger.Metadata.HomeroomTeacherNip}";
            ws.Cell(signRow + 4, rightSignCol).Style.Font.SetBold();

            ws.Columns().AdjustToContents();
            ws.Column(2).Width = Math.Max(26, ws.Column(2).Width);

            workbook.SaveAs(filePath);
        }

        public void ExportToPdfLandscape(string filePath, ClassLedgerPackage ledger)
        {
            if (ledger.Rows.Count == 0)
                throw new InvalidOperationException("Tidak ada data siswa pada kelas terpilih untuk diekspor ke Leger PDF.");

            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.UseSystemFonts = true;

            QDocument.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(new PageSize(330, 215, Unit.Millimetre));
                    page.Margin(1.2f, Unit.Centimetre);
                    page.DefaultTextStyle(x => x.FontFamily("Segoe UI").FontSize(8));

                    page.Header().Column(col =>
                    {
                        col.Item().AlignCenter().Text($"LEGER NILAI RAPOR PESERTA DIDIK — {ledger.Metadata.SchoolName.ToUpperInvariant()}").Bold().FontSize(11);
                        col.Item().AlignCenter().Text($"Kelas: {ledger.Metadata.ClassroomName}   |   Semester: {ledger.Metadata.SemesterNumber}   |   Tahun Ajaran: {ledger.Metadata.AcademicYear}").FontSize(9);
                        col.Item().PaddingBottom(6);
                    });

                    page.Content().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(24);
                            cols.RelativeColumn(3.2f);
                            cols.RelativeColumn(1.6f);
                            for (int i = 0; i < ledger.SubjectHeaders.Count; i++)
                                cols.RelativeColumn(1.15f);
                            cols.ConstantColumn(34);
                            cols.ConstantColumn(34);
                            cols.ConstantColumn(28);
                            cols.ConstantColumn(20);
                            cols.ConstantColumn(20);
                            cols.ConstantColumn(20);
                        });

                        table.Header(header =>
                        {
                            void AddH(string text) =>
                                header.Cell().Background("#77216F").Border(0.5f).BorderColor("#4A4A4A").Padding(3)
                                    .AlignCenter().AlignMiddle().Text(text).FontColor(QColor.FromHex("#FFFFFF")).Bold().FontSize(7.5f);

                            AddH("No");
                            AddH("Nama Siswa");
                            AddH("NIS / NISN");
                            foreach (var subj in ledger.SubjectHeaders)
                                AddH(subj);
                            AddH("Jml");
                            AddH("Rata2");
                            AddH("Rank");
                            AddH("S");
                            AddH("I");
                            AddH("A");
                        });

                        foreach (var row in ledger.Rows)
                        {
                            void AddC(string text, bool alignLeft = false, bool bold = false)
                            {
                                var c = table.Cell().Border(0.5f).BorderColor("#4A4A4A").PaddingVertical(2.5f).PaddingHorizontal(3);
                                var t = alignLeft ? c.AlignLeft().Text(text) : c.AlignCenter().Text(text);
                                if (bold) t.Bold();
                            }

                            AddC(row.No.ToString());
                            AddC(row.StudentName, alignLeft: true);
                            AddC(row.NisNisn);

                            foreach (var subj in ledger.SubjectHeaders)
                            {
                                string val = row.ScoresBySubject.TryGetValue(subj, out var sc) && sc.HasValue
                                    ? sc.Value.ToString("0.##", CultureInfo.InvariantCulture)
                                    : "-";
                                AddC(val);
                            }

                            AddC(row.FilledCount > 0 ? row.TotalScore.ToString("0.##", CultureInfo.InvariantCulture) : "-", bold: true);
                            AddC(row.AverageScore.HasValue ? row.AverageScore.Value.ToString("0.00", CultureInfo.InvariantCulture) : "-", bold: true);
                            AddC(row.Rank?.ToString() ?? "-", bold: true);
                            AddC(row.SickDays.ToString());
                            AddC(row.PermitDays.ToString());
                            AddC(row.AbsentDays.ToString());
                        }
                    });

                    page.Footer().PaddingTop(10).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("Mengetahui,\nKepala Sekolah");
                            c.Item().PaddingTop(26).Text($"{ledger.Metadata.PrincipalName}\nNIP. {ledger.Metadata.PrincipalNip}").Bold();
                        });
                        row.RelativeItem().AlignRight().Column(c =>
                        {
                            c.Item().Text($"{ledger.Metadata.IssuePlaceAndDate}\nWali Kelas {ledger.Metadata.ClassroomName}");
                            c.Item().PaddingTop(26).Text($"{ledger.Metadata.HomeroomTeacherName}\nNIP. {ledger.Metadata.HomeroomTeacherNip}").Bold();
                        });
                    });
                });
            }).GeneratePdf(filePath);
        }
    }
}
