using System.Globalization;
using System.IO;
using ClosedXML.Excel;
using HK92.Desktop.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace HK92.Desktop.Data;

public sealed partial class ReportExportService(AcademicRepository academic, GradeRepository grades)
{
    private static readonly CultureInfo IdCulture = new("id-ID");

    static ReportExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    // =========================================================================
    // MODEL KOP SEKOLAH & DATA SIAP CETAK
    // =========================================================================
    public sealed record SchoolHeaderConfig(
        string DinasTitle,
        string SchoolName,
        string SchoolAddress,
        string? DinasLogoPath,
        string? SchoolLogoPath);

    public sealed record SubjectGradeItem(
        int No,
        string Nisn,
        string FullName,
        decimal? DailyAverage,
        decimal? EarlySummative,
        decimal? FinalSummative,
        decimal? FinalScore,
        string Predicate,
        string Status,
        bool IsPassed);

    public sealed record LedgerStudentItem(
        int No,
        int StudentId,
        string Nisn,
        string FullName,
        IReadOnlyDictionary<int, decimal?> SubjectScores,
        decimal TotalScore,
        decimal AverageScore,
        int Rank);

    public sealed record ClassLedgerData(
        IReadOnlyList<LookupItem> Subjects,
        IReadOnlyList<LedgerStudentItem> Students);

    public sealed record StudentSubjectResult(
        int No,
        string SubjectName,
        decimal? DailyAverage,
        decimal? EarlySummative,
        decimal? FinalSummative,
        decimal? FinalScore,
        decimal PassingScore,
        string Predicate,
        string Status);

    public sealed record StudentReportCardData(
        int StudentId,
        string Nisn,
        string FullName,
        IReadOnlyList<StudentSubjectResult> Results,
        decimal TotalScore,
        decimal AverageScore,
        int Rank,
        int TotalStudents);

    public sealed record RemedialItem(
        int No,
        string Nisn,
        string FullName,
        decimal? DailyAverage,
        decimal? EarlySummative,
        decimal? FinalSummative,
        decimal FinalScore,
        decimal PassingScore,
        decimal Gap);

    // =========================================================================
    // 1. RAPOR SEKOLAH -> PDF (QuestPDF)
    // =========================================================================
    public IReadOnlyList<StudentReportCardData> BuildStudentReportCards(
        int periodId,
        int classroomId,
        int? onlyStudentId = null)
    {
        var settings = academic.GetGradingSettings(periodId);
        var kktp = settings?.PassingScore ?? 75m;
        var ledger = BuildClassLedger(periodId, classroomId);

        var targetStudents = onlyStudentId is > 0
            ? ledger.Students.Where(s => s.StudentId == onlyStudentId.Value).ToList()
            : ledger.Students.ToList();

        var detailedBySubject = ledger.Subjects.ToDictionary(
            s => s.Id,
            s => grades.GetRows(periodId, classroomId, s.Id).ToDictionary(r => r.StudentId));

        var cards = new List<StudentReportCardData>(targetStudents.Count);
        foreach (var st in targetStudents)
        {
            var subjResults = new List<StudentSubjectResult>(ledger.Subjects.Count);
            int no = 1;
            foreach (var subj in ledger.Subjects)
            {
                detailedBySubject[subj.Id].TryGetValue(st.StudentId, out var row);
                var finalScore = row?.FinalScore;
                subjResults.Add(new StudentSubjectResult(
                    no++,
                    subj.Name,
                    row?.DailyAverage,
                    row?.EarlySummative,
                    row?.FinalSummative,
                    finalScore,
                    kktp,
                    CalculatePredicate(finalScore, kktp),
                    row?.Status ?? "Belum lengkap"));
            }

            cards.Add(new StudentReportCardData(
                st.StudentId,
                st.Nisn,
                st.FullName,
                subjResults,
                st.TotalScore,
                st.AverageScore,
                st.Rank,
                ledger.Students.Count));
        }

        return cards;
    }

    public void ExportStudentReportCardsToPdf(
        AcademicPeriod period,
        LookupItem classroom,
        int? onlyStudentId,
        SchoolHeaderConfig headerConfig,
        DateTime printDate,
        string filePath)
    {
        var profile = academic.GetSchoolProfile();
        var cards = BuildStudentReportCards(period.Id, classroom.Id, onlyStudentId);

        Document.Create(container =>
        {
            foreach (var card in cards)
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.DefaultTextStyle(x => x.FontSize(9.5f).FontFamily("Arial"));

                    page.Header().Column(col =>
                    {
                        ComposeHeader(col, headerConfig);
                        col.Item().PaddingTop(10).AlignCenter()
                            .Text("LAPORAN HASIL BELAJAR PESERTA DIDIK (RAPOR)")
                            .FontSize(12).Bold();
                        col.Item().PaddingBottom(10).AlignCenter()
                            .Text($"Tahun Ajaran {period.AcademicYear} — Semester {period.Semester}")
                            .FontSize(9.5f);

                        col.Item().PaddingBottom(10).Background(Colors.Grey.Lighten4).Padding(8).Row(row =>
                        {
                            row.RelativeItem().Column(left =>
                            {
                                left.Item().Text($"Nama Peserta Didik : {card.FullName}").Bold();
                                left.Item().Text($"NIS / NISN         : {card.Nisn}");
                                left.Item().Text($"Kelas              : {classroom.Name}");
                            });
                            row.RelativeItem().Column(right =>
                            {
                                right.Item().Text($"Sekolah        : {DisplayOrDefault(headerConfig.SchoolName, "-")}");
                                right.Item().Text($"Tahun Ajaran   : {period.AcademicYear}");
                                right.Item().Text($"Semester       : {period.Semester}");
                            });
                        });
                    });

                    page.Content().Column(col =>
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(26);   // No
                                columns.RelativeColumn(3.2f); // Mapel
                                columns.ConstantColumn(44);   // Harian
                                columns.ConstantColumn(48);   // Sum Awal
                                columns.ConstantColumn(48);   // Sum Akhir
                                columns.ConstantColumn(48);   // Nilai Akhir
                                columns.ConstantColumn(38);   // KKTP
                                columns.ConstantColumn(36);   // Predikat
                                columns.ConstantColumn(74);   // Capaian
                            });

                            table.Header(header =>
                            {
                                header.Cell().Element(HeaderCell).AlignCenter().Text("No").Bold();
                                header.Cell().Element(HeaderCell).AlignLeft().Text("Mata Pelajaran").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Harian").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Sum. Awal").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Sum. Akhir").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Nilai Akhir").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("KKTP").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Pred.").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Capaian").Bold();
                            });

                            foreach (var res in card.Results)
                            {
                                bool isBelow = res.FinalScore.HasValue && res.FinalScore.Value < res.PassingScore;
                                var color = isBelow ? Colors.Red.Darken2 : Colors.Black;

                                table.Cell().Element(BodyCell).AlignCenter().Text(res.No.ToString());
                                table.Cell().Element(BodyCell).AlignLeft().Text(res.SubjectName);
                                table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(res.DailyAverage));
                                table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(res.EarlySummative));
                                table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(res.FinalSummative));
                                table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(res.FinalScore)).Bold().FontColor(color);
                                table.Cell().Element(BodyCell).AlignCenter().Text($"{res.PassingScore:0}");
                                table.Cell().Element(BodyCell).AlignCenter().Text(res.Predicate).Bold().FontColor(color);
                                table.Cell().Element(BodyCell).AlignCenter().Text(res.Status).FontColor(color);
                            }
                        });

                        col.Item().PaddingTop(8).Border(0.5f).BorderColor(Colors.Grey.Medium).Padding(8).Row(row =>
                        {
                            row.RelativeItem().Text($"Jumlah Nilai: {card.TotalScore:0.0}").Bold();
                            row.RelativeItem().AlignCenter().Text($"Rata-Rata: {card.AverageScore:0.00}").Bold();
                            row.RelativeItem().AlignRight().Text($"Peringkat Kelas: {card.Rank} dari {card.TotalStudents} siswa").Bold();
                        });

                        col.Item().PaddingTop(10).Border(0.5f).BorderColor(Colors.Grey.Medium).Padding(8).Column(note =>
                        {
                            note.Item().Text("Catatan Wali Kelas:").Bold().FontSize(9f);
                            note.Item().PaddingTop(22).Text(" ");
                        });

                        ComposeRaporSignatureBlock(col, profile, printDate);
                    });

                    ComposeFooter(page);
                });
            }
        }).GeneratePdf(filePath);
    }

    // =========================================================================
    // 2. DAFTAR NILAI RESMI PER MATA PELAJARAN (PDF & EXCEL)
    // =========================================================================
    public IReadOnlyList<SubjectGradeItem> GetSubjectGradeItems(int periodId, int classroomId, int subjectId)
    {
        var settings = academic.GetGradingSettings(periodId);
        var passingScore = settings?.PassingScore ?? 75m;
        var rows = grades.GetRows(periodId, classroomId, subjectId);

        var result = new List<SubjectGradeItem>(rows.Count);
        int no = 1;
        foreach (var r in rows)
        {
            bool isPassed = r.FinalScore.HasValue && r.FinalScore.Value >= passingScore;
            result.Add(new SubjectGradeItem(
                no++,
                string.IsNullOrWhiteSpace(r.StudentNumber) ? "-" : r.StudentNumber,
                r.FullName,
                r.DailyAverage,
                r.EarlySummative,
                r.FinalSummative,
                r.FinalScore,
                CalculatePredicate(r.FinalScore, passingScore),
                r.Status,
                isPassed));
        }

        return result;
    }

    public void ExportSubjectGradesToPdf(
        AcademicPeriod period,
        LookupItem classroom,
        LookupItem subject,
        SchoolHeaderConfig headerConfig,
        DateTime printDate,
        string filePath)
    {
        var profile = academic.GetSchoolProfile();
        var settings = academic.GetGradingSettings(period.Id);
        var items = GetSubjectGradeItems(period.Id, classroom.Id, subject.Id);
        var kktp = settings?.PassingScore ?? 75m;

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.5f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontFamily("Arial"));

                page.Header().Column(col =>
                {
                    ComposeHeader(col, headerConfig);
                    col.Item().PaddingTop(8).AlignCenter()
                        .Text("DAFTAR NILAI RESMI MATA PELAJARAN").FontSize(12).Bold();
                    col.Item().PaddingBottom(8).AlignCenter()
                        .Text($"Tahun Ajaran {period.AcademicYear} — Semester {period.Semester}").FontSize(9.5f);

                    col.Item().PaddingBottom(8).Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text($"Mata Pelajaran : {subject.Name}").Bold();
                            left.Item().Text($"Kelas          : {classroom.Name}");
                        });
                        row.RelativeItem().Column(right =>
                        {
                            right.Item().Text($"Guru Pengampu  : {DisplayOrDash(profile.TeacherName)}");
                            right.Item().Text(settings is null
                                ? "Bobot Penilaian: Belum diatur"
                                : $"KKTP: {kktp:0.##} (H: {settings.DailyWeight:0}% | SA: {settings.EarlySummativeWeight:0}% | SAS: {settings.FinalSummativeWeight:0}%)");
                        });
                    });
                });

                page.Content().Column(col =>
                {
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(26);
                            columns.ConstantColumn(76);
                            columns.RelativeColumn(3);
                            columns.ConstantColumn(46);
                            columns.ConstantColumn(50);
                            columns.ConstantColumn(50);
                            columns.ConstantColumn(50);
                            columns.ConstantColumn(36);
                            columns.ConstantColumn(72);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).AlignCenter().Text("No").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("NIS / NISN").Bold();
                            header.Cell().Element(HeaderCell).AlignLeft().Text("Nama Peserta Didik").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("Harian").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("Sum. Awal").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("Sum. Akhir").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("Nilai Akhir").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("Pred.").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("Keterangan").Bold();
                        });

                        foreach (var item in items)
                        {
                            var statusColor = item.FinalScore is null
                                ? Colors.Grey.Darken2
                                : (item.IsPassed ? Colors.Black : Colors.Red.Darken2);

                            table.Cell().Element(BodyCell).AlignCenter().Text(item.No.ToString());
                            table.Cell().Element(BodyCell).AlignCenter().Text(item.Nisn);
                            table.Cell().Element(BodyCell).AlignLeft().Text(item.FullName);
                            table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(item.DailyAverage));
                            table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(item.EarlySummative));
                            table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(item.FinalSummative));
                            table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(item.FinalScore)).Bold().FontColor(statusColor);
                            table.Cell().Element(BodyCell).AlignCenter().Text(item.Predicate).Bold().FontColor(statusColor);
                            table.Cell().Element(BodyCell).AlignCenter().Text(item.Status).FontColor(statusColor);
                        }
                    });

                    var scored = items.Where(x => x.FinalScore.HasValue).ToList();
                    var avg = scored.Count > 0 ? scored.Average(x => x.FinalScore!.Value) : 0m;
                    var passed = items.Count(x => x.IsPassed);
                    var notPassed = items.Count(x => x.FinalScore.HasValue && !x.IsPassed);

                    col.Item().PaddingTop(8)
                        .Text($"Rekapitulasi: Rata-rata Nilai Akhir = {avg:0.00} | Tuntas = {passed} siswa | Belum Tuntas = {notPassed} siswa | Belum Lengkap = {items.Count - scored.Count} siswa")
                        .FontSize(8.5f).Italic();

                    ComposeSignatureBlock(col, profile, "Guru Mata Pelajaran", profile.TeacherName, profile.TeacherNip, printDate);
                });

                ComposeFooter(page);
            });
        }).GeneratePdf(filePath);
    }

    public void ExportSubjectGradesToExcel(
        AcademicPeriod period,
        LookupItem classroom,
        LookupItem subject,
        SchoolHeaderConfig headerConfig,
        string filePath)
    {
        var settings = academic.GetGradingSettings(period.Id);
        var items = GetSubjectGradeItems(period.Id, classroom.Id, subject.Id);
        var kktp = settings?.PassingScore ?? 75m;

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add(SanitizeSheetName($"Nilai {subject.Name}"));

        ws.Cell("A1").Value = DisplayOrDefault(headerConfig.SchoolName, "HK92 — PENGOLAHAN NILAI AKADEMIK").ToUpper();
        ws.Range("A1:I1").Merge().Style.Font.SetBold().Font.SetFontSize(13).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        ws.Cell("A2").Value = headerConfig.SchoolAddress;
        ws.Range("A2:I2").Merge().Style.Font.SetFontSize(9.5).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        ws.Cell("A4").Value = $"DAFTAR NILAI MATA PELAJARAN {subject.Name.ToUpper()} — KELAS {classroom.Name.ToUpper()}";
        ws.Range("A4:I4").Merge().Style.Font.SetBold().Font.SetFontSize(11).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        ws.Cell("A5").Value = $"Tahun Ajaran {period.AcademicYear} | Semester {period.Semester} | Batas Ketuntasan (KKTP): {kktp:0.##}";
        ws.Range("A5:I5").Merge().Style.Font.SetItalic().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        int headerRow = 7;
        string[] headers = ["No", "NIS / NISN", "Nama Peserta Didik", "Nilai Harian", "Sumatif Awal", "Sumatif Akhir", "Nilai Akhir", "Predikat", "Status"];
        for (int c = 0; c < headers.Length; c++)
        {
            ws.Cell(headerRow, c + 1).Value = headers[c];
        }

        var headerRange = ws.Range(headerRow, 1, headerRow, headers.Length);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#77216F");
        headerRange.Style.Font.FontColor = XLColor.White;
        headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        int row = headerRow + 1;
        foreach (var item in items)
        {
            ws.Cell(row, 1).Value = item.No;
            ws.Cell(row, 2).Value = item.Nisn;
            ws.Cell(row, 3).Value = item.FullName;

            SetNullableScoreCell(ws.Cell(row, 4), item.DailyAverage);
            SetNullableScoreCell(ws.Cell(row, 5), item.EarlySummative);
            SetNullableScoreCell(ws.Cell(row, 6), item.FinalSummative);
            SetNullableScoreCell(ws.Cell(row, 7), item.FinalScore);

            ws.Cell(row, 8).Value = item.Predicate;
            ws.Cell(row, 9).Value = item.Status;

            ws.Cell(row, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(row, 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(row, 8).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            ws.Cell(row, 9).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            if (item.FinalScore.HasValue && !item.IsPassed)
            {
                ws.Range(row, 7, row, 9).Style.Font.FontColor = XLColor.Red;
                ws.Range(row, 7, row, 9).Style.Font.Bold = true;
            }

            row++;
        }

        int lastDataRow = row - 1;
        if (lastDataRow >= headerRow + 1)
        {
            ws.Cell(row, 1).Value = "RATA-RATA KELAS";
            ws.Range(row, 1, row, 3).Merge().Style.Font.SetBold().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
            for (int col = 4; col <= 7; col++)
            {
                string colLetter = XLHelper.GetColumnLetterFromNumber(col);
                ws.Cell(row, col).FormulaA1 = $"=IFERROR(AVERAGE({colLetter}{headerRow + 1}:{colLetter}{lastDataRow}), 0)";
                ws.Cell(row, col).Style.NumberFormat.Format = "0.00";
                ws.Cell(row, col).Style.Font.Bold = true;
            }
        }

        var tableRange = ws.Range(headerRow, 1, row, headers.Length);
        tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

        ws.Columns().AdjustToContents();
        ws.Column(3).Width = Math.Max(ws.Column(3).Width, 28);
        workbook.SaveAs(filePath);
    }

    // =========================================================================
    // 3. LEGER NILAI KELAS (EXCEL & PDF)
    // =========================================================================
    public ClassLedgerData BuildClassLedger(int periodId, int classroomId)
    {
        var subjects = academic.GetSubjects();
        if (subjects.Count == 0)
        {
            return new ClassLedgerData(subjects, []);
        }

        var rowsBySubject = new Dictionary<int, IReadOnlyList<GradeRow>>();
        foreach (var subj in subjects)
        {
            rowsBySubject[subj.Id] = grades.GetRows(periodId, classroomId, subj.Id);
        }

        var baseStudents = rowsBySubject[subjects[0].Id];
        var tempList = new List<(int StudentId, string Nisn, string FullName, Dictionary<int, decimal?> Scores, decimal Total, decimal Avg)>();

        foreach (var st in baseStudents)
        {
            var scoreMap = new Dictionary<int, decimal?>();
            decimal sum = 0m;
            int filledCount = 0;

            foreach (var subj in subjects)
            {
                var match = rowsBySubject[subj.Id].FirstOrDefault(x => x.StudentId == st.StudentId);
                var val = match?.FinalScore;
                scoreMap[subj.Id] = val;
                if (val.HasValue)
                {
                    sum += val.Value;
                    filledCount++;
                }
            }

            decimal avg = filledCount > 0 ? sum / filledCount : 0m;
            tempList.Add((
                st.StudentId,
                string.IsNullOrWhiteSpace(st.StudentNumber) ? "-" : st.StudentNumber,
                st.FullName,
                scoreMap,
                sum,
                avg));
        }

        var rankMap = tempList
            .OrderByDescending(x => x.Total)
            .ThenBy(x => x.FullName, StringComparer.OrdinalIgnoreCase)
            .Select((item, idx) => (item.StudentId, Rank: idx + 1))
            .ToDictionary(x => x.StudentId, x => x.Rank);

        var finalStudents = tempList
            .Select((item, idx) => new LedgerStudentItem(
                idx + 1,
                item.StudentId,
                item.Nisn,
                item.FullName,
                item.Scores,
                item.Total,
                item.Avg,
                rankMap[item.StudentId]))
            .ToList();

        return new ClassLedgerData(subjects, finalStudents);
    }

    public void ExportClassLedgerToExcel(
        AcademicPeriod period,
        LookupItem classroom,
        SchoolHeaderConfig headerConfig,
        string filePath)
    {
        var settings = academic.GetGradingSettings(period.Id);
        var kktp = settings?.PassingScore ?? 75m;
        var ledger = BuildClassLedger(period.Id, classroom.Id);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add(SanitizeSheetName($"Leger {classroom.Name}"));

        int totalCols = 3 + ledger.Subjects.Count + 3;
        string lastCol = XLHelper.GetColumnLetterFromNumber(totalCols);

        ws.Cell("A1").Value = $"LEGER NILAI KELAS {classroom.Name.ToUpper()} — {DisplayOrDefault(headerConfig.SchoolName, "HK92").ToUpper()}";
        ws.Range($"A1:{lastCol}1").Merge().Style.Font.SetBold().Font.SetFontSize(13).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        ws.Cell("A2").Value = $"Tahun Ajaran {period.AcademicYear} | Semester {period.Semester} | Batas Ketuntasan: {kktp:0.##}";
        ws.Range($"A2:{lastCol}2").Merge().Style.Font.SetItalic().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        int headerRow = 4;
        ws.Cell(headerRow, 1).Value = "No";
        ws.Cell(headerRow, 2).Value = "NIS / NISN";
        ws.Cell(headerRow, 3).Value = "Nama Peserta Didik";

        int col = 4;
        foreach (var subj in ledger.Subjects)
        {
            ws.Cell(headerRow, col).Value = subj.Name;
            ws.Cell(headerRow, col).Style.Alignment.WrapText = true;
            col++;
        }

        int totalCol = col++;
        int avgCol = col++;
        int rankCol = col;

        ws.Cell(headerRow, totalCol).Value = "Jumlah";
        ws.Cell(headerRow, avgCol).Value = "Rata-Rata";
        ws.Cell(headerRow, rankCol).Value = "Peringkat";

        var headerRange = ws.Range(headerRow, 1, headerRow, totalCols);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#77216F");
        headerRange.Style.Font.FontColor = XLColor.White;
        headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        headerRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        int row = headerRow + 1;
        string firstSubjCol = XLHelper.GetColumnLetterFromNumber(4);
        string lastSubjCol = XLHelper.GetColumnLetterFromNumber(Math.Max(4, 4 + ledger.Subjects.Count - 1));

        foreach (var st in ledger.Students)
        {
            ws.Cell(row, 1).Value = st.No;
            ws.Cell(row, 2).Value = st.Nisn;
            ws.Cell(row, 3).Value = st.FullName;

            int sCol = 4;
            foreach (var subj in ledger.Subjects)
            {
                st.SubjectScores.TryGetValue(subj.Id, out var score);
                var cell = ws.Cell(row, sCol);
                SetNullableScoreCell(cell, score);

                if (score.HasValue && score.Value < kktp)
                {
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#FEE2E2");
                    cell.Style.Font.FontColor = XLColor.Red;
                }
                sCol++;
            }

            if (ledger.Subjects.Count > 0)
            {
                ws.Cell(row, totalCol).FormulaA1 = $"=SUM({firstSubjCol}{row}:{lastSubjCol}{row})";
                ws.Cell(row, avgCol).FormulaA1 = $"=IFERROR(AVERAGE({firstSubjCol}{row}:{lastSubjCol}{row}), 0)";
            }
            else
            {
                ws.Cell(row, totalCol).Value = 0;
                ws.Cell(row, avgCol).Value = 0;
            }

            ws.Cell(row, totalCol).Style.NumberFormat.Format = "0.0";
            ws.Cell(row, totalCol).Style.Font.Bold = true;
            ws.Cell(row, avgCol).Style.NumberFormat.Format = "0.00";
            ws.Cell(row, rankCol).Value = st.Rank;
            ws.Cell(row, rankCol).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            row++;
        }

        var fullTable = ws.Range(headerRow, 1, Math.Max(headerRow, row - 1), totalCols);
        fullTable.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        fullTable.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

        ws.SheetView.FreezeRows(headerRow);
        ws.SheetView.FreezeColumns(3);
        ws.Columns().AdjustToContents();
        ws.Column(3).Width = Math.Max(ws.Column(3).Width, 26);

        workbook.SaveAs(filePath);
    }

    public void ExportClassLedgerToPdf(
        AcademicPeriod period,
        LookupItem classroom,
        SchoolHeaderConfig headerConfig,
        DateTime printDate,
        string filePath)
    {
        var profile = academic.GetSchoolProfile();
        var settings = academic.GetGradingSettings(period.Id);
        var kktp = settings?.PassingScore ?? 75m;
        var ledger = BuildClassLedger(period.Id, classroom.Id);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(1.2f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(8.5f).FontFamily("Arial"));

                page.Header().Column(col =>
                {
                    ComposeHeader(col, headerConfig);
                    col.Item().PaddingTop(6).AlignCenter()
                        .Text($"LEGER NILAI KELAS {classroom.Name.ToUpper()} — TA {period.AcademicYear} ({period.Semester})")
                        .FontSize(11).Bold();
                    col.Item().PaddingBottom(6).AlignCenter()
                        .Text($"Batas Ketuntasan (KKTP): {kktp:0.##}")
                        .FontSize(8.5f);
                });

                page.Content().Column(col =>
                {
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(24);
                            columns.ConstantColumn(66);
                            columns.RelativeColumn(2.4f);
                            foreach (var _ in ledger.Subjects)
                            {
                                columns.RelativeColumn(1);
                            }
                            columns.ConstantColumn(44);
                            columns.ConstantColumn(42);
                            columns.ConstantColumn(34);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).AlignCenter().Text("No").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("NIS / NISN").Bold();
                            header.Cell().Element(HeaderCell).AlignLeft().Text("Nama Peserta Didik").Bold();

                            foreach (var subj in ledger.Subjects)
                            {
                                header.Cell().Element(HeaderCell).AlignCenter().Text(AbbreviateSubject(subj.Name)).Bold();
                            }

                            header.Cell().Element(HeaderCell).AlignCenter().Text("Jml").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("Rata2").Bold();
                            header.Cell().Element(HeaderCell).AlignCenter().Text("Rank").Bold();
                        });

                        foreach (var st in ledger.Students)
                        {
                            table.Cell().Element(BodyCell).AlignCenter().Text(st.No.ToString());
                            table.Cell().Element(BodyCell).AlignCenter().Text(st.Nisn);
                            table.Cell().Element(BodyCell).AlignLeft().Text(st.FullName);

                            foreach (var subj in ledger.Subjects)
                            {
                                st.SubjectScores.TryGetValue(subj.Id, out var score);
                                var color = score.HasValue && score.Value < kktp ? Colors.Red.Darken2 : Colors.Black;
                                table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(score)).FontColor(color);
                            }

                            table.Cell().Element(BodyCell).AlignCenter().Text($"{st.TotalScore:0.0}").Bold();
                            table.Cell().Element(BodyCell).AlignCenter().Text($"{st.AverageScore:0.0}");
                            table.Cell().Element(BodyCell).AlignCenter().Text(st.Rank.ToString()).Bold();
                        }
                    });

                    var legend = string.Join(" | ", ledger.Subjects.Select(s => $"{AbbreviateSubject(s.Name)}: {s.Name}"));
                    if (!string.IsNullOrWhiteSpace(legend))
                    {
                        col.Item().PaddingTop(6).Text($"Keterangan Singkatan Mapel: {legend}").FontSize(7.5f).Italic();
                    }

                    ComposeSignatureBlock(col, profile, "Wali Kelas / Guru", profile.TeacherName, profile.TeacherNip, printDate);
                });

                ComposeFooter(page);
            });
        }).GeneratePdf(filePath);
    }

    // =========================================================================
    // 4. DAFTAR SISWA REMEDIAL (PDF & EXCEL)
    // =========================================================================
    public IReadOnlyList<RemedialItem> GetRemedialItems(int periodId, int classroomId, int subjectId)
    {
        var settings = academic.GetGradingSettings(periodId);
        var kktp = settings?.PassingScore ?? 75m;
        var rows = grades.GetRows(periodId, classroomId, subjectId);

        int no = 1;
        return rows
            .Where(r => r.FinalScore.HasValue && r.FinalScore.Value < kktp)
            .Select(r => new RemedialItem(
                no++,
                string.IsNullOrWhiteSpace(r.StudentNumber) ? "-" : r.StudentNumber,
                r.FullName,
                r.DailyAverage,
                r.EarlySummative,
                r.FinalSummative,
                r.FinalScore!.Value,
                kktp,
                Math.Round(kktp - r.FinalScore.Value, 2)))
            .ToList();
    }

    public void ExportRemedialToPdf(
        AcademicPeriod period,
        LookupItem classroom,
        LookupItem subject,
        SchoolHeaderConfig headerConfig,
        DateTime printDate,
        string filePath)
    {
        var profile = academic.GetSchoolProfile();
        var settings = academic.GetGradingSettings(period.Id);
        var kktp = settings?.PassingScore ?? 75m;
        var items = GetRemedialItems(period.Id, classroom.Id, subject.Id);

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.5f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontFamily("Arial"));

                page.Header().Column(col =>
                {
                    ComposeHeader(col, headerConfig);
                    col.Item().PaddingTop(8).AlignCenter()
                        .Text("DAFTAR PESERTA DIDIK PROGRAM REMEDIAL").FontSize(12).Bold();
                    col.Item().PaddingBottom(8).AlignCenter()
                        .Text($"Kelas {classroom.Name} — Mata Pelajaran {subject.Name} (KKTP: {kktp:0.##})")
                        .FontSize(9.5f);
                });

                page.Content().Column(col =>
                {
                    if (items.Count == 0)
                    {
                        col.Item().PaddingVertical(24).AlignCenter()
                            .Text("Seluruh peserta didik yang memiliki nilai lengkap pada mata pelajaran ini telah mencapai batas ketuntasan.")
                            .Italic();
                    }
                    else
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(28);
                                columns.ConstantColumn(78);
                                columns.RelativeColumn(3);
                                columns.ConstantColumn(48);
                                columns.ConstantColumn(50);
                                columns.ConstantColumn(50);
                                columns.ConstantColumn(52);
                                columns.ConstantColumn(45);
                                columns.ConstantColumn(52);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Element(HeaderCell).AlignCenter().Text("No").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("NIS / NISN").Bold();
                                header.Cell().Element(HeaderCell).AlignLeft().Text("Nama Peserta Didik").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Harian").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Sum. Awal").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Sum. Akhir").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Nilai Akhir").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("KKTP").Bold();
                                header.Cell().Element(HeaderCell).AlignCenter().Text("Kurang").Bold();
                            });

                            foreach (var item in items)
                            {
                                table.Cell().Element(BodyCell).AlignCenter().Text(item.No.ToString());
                                table.Cell().Element(BodyCell).AlignCenter().Text(item.Nisn);
                                table.Cell().Element(BodyCell).AlignLeft().Text(item.FullName);
                                table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(item.DailyAverage));
                                table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(item.EarlySummative));
                                table.Cell().Element(BodyCell).AlignCenter().Text(FormatScore(item.FinalSummative));
                                table.Cell().Element(BodyCell).AlignCenter().Text($"{item.FinalScore:0.0}").Bold().FontColor(Colors.Red.Darken2);
                                table.Cell().Element(BodyCell).AlignCenter().Text($"{item.PassingScore:0}");
                                table.Cell().Element(BodyCell).AlignCenter().Text($"-{item.Gap:0.0}").Bold().FontColor(Colors.Red.Darken2);
                            }
                        });
                    }

                    ComposeSignatureBlock(col, profile, "Guru Mata Pelajaran", profile.TeacherName, profile.TeacherNip, printDate);
                });

                ComposeFooter(page);
            });
        }).GeneratePdf(filePath);
    }

    public void ExportRemedialToExcel(
        AcademicPeriod period,
        LookupItem classroom,
        LookupItem subject,
        SchoolHeaderConfig headerConfig,
        string filePath)
    {
        var items = GetRemedialItems(period.Id, classroom.Id, subject.Id);

        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add(SanitizeSheetName($"Remedial {subject.Name}"));

        ws.Cell("A1").Value = $"DAFTAR SISWA REMEDIAL — {DisplayOrDefault(headerConfig.SchoolName, "HK92").ToUpper()}";
        ws.Range("A1:I1").Merge().Style.Font.SetBold().Font.SetFontSize(13).Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        ws.Cell("A2").Value = $"Kelas: {classroom.Name} | Mata Pelajaran: {subject.Name} | TA {period.AcademicYear} ({period.Semester})";
        ws.Range("A2:I2").Merge().Style.Font.SetItalic().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center);

        int headerRow = 4;
        string[] headers = ["No", "NIS / NISN", "Nama Peserta Didik", "Nilai Harian", "Sumatif Awal", "Sumatif Akhir", "Nilai Akhir", "KKTP", "Selisih Kurang"];
        for (int c = 0; c < headers.Length; c++)
        {
            ws.Cell(headerRow, c + 1).Value = headers[c];
        }

        var headerRange = ws.Range(headerRow, 1, headerRow, headers.Length);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#E95420");
        headerRange.Style.Font.FontColor = XLColor.White;
        headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        int row = headerRow + 1;
        foreach (var item in items)
        {
            ws.Cell(row, 1).Value = item.No;
            ws.Cell(row, 2).Value = item.Nisn;
            ws.Cell(row, 3).Value = item.FullName;
            SetNullableScoreCell(ws.Cell(row, 4), item.DailyAverage);
            SetNullableScoreCell(ws.Cell(row, 5), item.EarlySummative);
            SetNullableScoreCell(ws.Cell(row, 6), item.FinalSummative);
            ws.Cell(row, 7).Value = item.FinalScore;
            ws.Cell(row, 8).Value = item.PassingScore;
            ws.Cell(row, 9).FormulaA1 = $"=H{row}-G{row}";

            ws.Range(row, 7, row, 9).Style.NumberFormat.Format = "0.0";
            ws.Cell(row, 7).Style.Font.FontColor = XLColor.Red;
            ws.Cell(row, 9).Style.Font.FontColor = XLColor.Red;
            ws.Cell(row, 9).Style.Font.Bold = true;
            row++;
        }

        var tableRange = ws.Range(headerRow, 1, Math.Max(headerRow, row - 1), headers.Length);
        tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;

        ws.Columns().AdjustToContents();
        ws.Column(3).Width = Math.Max(ws.Column(3).Width, 28);
        workbook.SaveAs(filePath);
    }

    // =========================================================================
    // HELPER UMUM & KOP SEKOLAH 2 LOGO
    // =========================================================================
    public static string CalculatePredicate(decimal? score, decimal passingScore)
    {
        if (score is null) return "-";
        if (score.Value < passingScore) return "D";
        decimal interval = (100m - passingScore) / 3m;
        if (score.Value >= 100m - interval) return "A";
        if (score.Value >= passingScore + interval) return "B";
        return "C";
    }

    private static string FormatScore(decimal? value) =>
        value.HasValue ? value.Value.ToString("0.0", IdCulture) : "-";

    private static void SetNullableScoreCell(IXLCell cell, decimal? value)
    {
        if (value.HasValue)
        {
            cell.Value = (double)value.Value;
            cell.Style.NumberFormat.Format = "0.0";
        }
        else
        {
            cell.Value = "-";
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }
    }

    private static string AbbreviateSubject(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length >= 2)
        {
            return string.Concat(words.Take(4).Select(w => char.ToUpperInvariant(w[0])));
        }
        return name.Length <= 5 ? name.ToUpperInvariant() : name[..5].ToUpperInvariant();
    }

    private static string DisplayOrDash(string? text) =>
        string.IsNullOrWhiteSpace(text) ? "-" : text.Trim();

    private static string DisplayOrDefault(string? text, string fallback) =>
        string.IsNullOrWhiteSpace(text) ? fallback : text.Trim();

    private static string SanitizeSheetName(string raw)
    {
        char[] invalid = [':', '\\', '/', '?', '*', '[', ']'];
        var cleaned = new string(raw.Where(c => !invalid.Contains(c)).ToArray()).Trim();
        if (cleaned.Length == 0) cleaned = "Sheet1";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }

    private static void ComposeHeader(ColumnDescriptor col, SchoolHeaderConfig header)
    {
        col.Item().Row(row =>
        {
            // Logo Dinas Pendidikan (Kiri)
            if (!string.IsNullOrWhiteSpace(header.DinasLogoPath) && File.Exists(header.DinasLogoPath))
            {
                row.ConstantItem(58).AlignMiddle().AlignLeft()
                   .Height(52).Image(header.DinasLogoPath).FitArea();
            }
            else
            {
                row.ConstantItem(58);
            }

            // Identitas Dinas & Sekolah (Tengah)
            row.RelativeItem().AlignMiddle().Column(center =>
            {
                if (!string.IsNullOrWhiteSpace(header.DinasTitle))
                {
                    center.Item().AlignCenter()
                          .Text(header.DinasTitle.Trim().ToUpperInvariant())
                          .FontSize(10.5f).Bold();
                }

                center.Item().AlignCenter()
                      .Text(DisplayOrDefault(header.SchoolName, "NAMA SEKOLAH BELUM DIATUR").ToUpperInvariant())
                      .FontSize(13.5f).Bold();

                if (!string.IsNullOrWhiteSpace(header.SchoolAddress))
                {
                    center.Item().AlignCenter()
                          .Text(header.SchoolAddress.Trim())
                          .FontSize(8.5f);
                }
            });

            // Logo Sekolah (Kanan)
            if (!string.IsNullOrWhiteSpace(header.SchoolLogoPath) && File.Exists(header.SchoolLogoPath))
            {
                row.ConstantItem(58).AlignMiddle().AlignRight()
                   .Height(52).Image(header.SchoolLogoPath).FitArea();
            }
            else
            {
                row.ConstantItem(58);
            }
        });

        col.Item().PaddingTop(5).LineHorizontal(1.8f).LineColor(Colors.Black);
        col.Item().PaddingTop(1.5f).LineHorizontal(0.6f).LineColor(Colors.Black);
    }

    private static void ComposeSignatureBlock(
        ColumnDescriptor col,
        SchoolProfile profile,
        string rightRoleTitle,
        string rightName,
        string rightNip,
        DateTime printDate)
    {
        col.Item().PaddingTop(22).ShowEntire().Row(row =>
        {
            row.RelativeItem().Column(left =>
            {
                left.Item().Text("Mengetahui,");
                left.Item().Text("Kepala Sekolah");
                left.Item().PaddingTop(42).Text(DisplayOrDefault(profile.PrincipalName, "________________________")).Bold().Underline();
                left.Item().Text($"NIP. {DisplayOrDash(profile.PrincipalNip)}");
            });

            row.ConstantItem(60);

            row.RelativeItem().Column(right =>
            {
                right.Item().Text($"Dicetak pada {printDate.ToString("dd MMMM yyyy", IdCulture)}");
                right.Item().Text(rightRoleTitle);
                right.Item().PaddingTop(42).Text(DisplayOrDefault(rightName, "________________________")).Bold().Underline();
                right.Item().Text($"NIP. {DisplayOrDash(rightNip)}");
            });
        });
    }

    private static void ComposeRaporSignatureBlock(
        ColumnDescriptor col,
        SchoolProfile profile,
        DateTime printDate)
    {
        col.Item().PaddingTop(18).ShowEntire().Column(sig =>
        {
            sig.Item().Row(row =>
            {
                row.RelativeItem().Column(left =>
                {
                    left.Item().Text("Mengetahui,");
                    left.Item().Text("Orang Tua / Wali Peserta Didik");
                    left.Item().PaddingTop(40).Text("________________________");
                });

                row.ConstantItem(40);

                row.RelativeItem().Column(right =>
                {
                    right.Item().Text($"Dicetak pada {printDate.ToString("dd MMMM yyyy", IdCulture)}");
                    right.Item().Text("Wali Kelas / Guru");
                    right.Item().PaddingTop(40).Text(DisplayOrDefault(profile.TeacherName, "________________________")).Bold().Underline();
                    right.Item().Text($"NIP. {DisplayOrDash(profile.TeacherNip)}");
                });
            });

            sig.Item().PaddingTop(14).AlignCenter().Column(center =>
            {
                center.Item().AlignCenter().Text("Mengetahui,");
                center.Item().AlignCenter().Text("Kepala Sekolah");
                center.Item().PaddingTop(40).AlignCenter().Text(DisplayOrDefault(profile.PrincipalName, "________________________")).Bold().Underline();
                center.Item().AlignCenter().Text($"NIP. {DisplayOrDash(profile.PrincipalNip)}");
            });
        });
    }

    private static void ComposeFooter(PageDescriptor page)
    {
        page.Footer().AlignRight().Text(text =>
        {
            text.DefaultTextStyle(x => x.FontSize(8).FontColor(Colors.Grey.Darken1));
            text.Span("HK92 — Pengolahan Nilai Akademik  |  Halaman ");
            text.CurrentPageNumber();
            text.Span(" dari ");
            text.TotalPages();
        });
    }

    private static IContainer HeaderCell(IContainer container) =>
        container.Border(0.5f).BorderColor(Colors.Grey.Darken1)
                 .Background(Colors.Grey.Lighten3)
                 .PaddingVertical(4).PaddingHorizontal(3)
                 .AlignMiddle();

    private static IContainer BodyCell(IContainer container) =>
        container.Border(0.5f).BorderColor(Colors.Grey.Lighten1)
                 .PaddingVertical(3).PaddingHorizontal(3)
                 .AlignMiddle();
}