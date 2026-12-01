using System.Globalization;
using ClosedXML.Excel;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;

namespace HK92.Desktop.Data;

public enum ExportDataKind
{
    StudentsOnly,
    SubjectGrades,
    CombinedStudentAndGrades
}

public sealed record ExportColumnOption(string Key, string Label, bool DefaultSelected);

public sealed record ExportRequest(
    string FilePath,
    bool IsPdf,
    ExportDataKind DataKind,
    string AcademicYear,
    string Semester,
    string ClassroomLabel,
    string? SubjectLabel,
    IReadOnlyList<string> SelectedColumnKeys,
    IReadOnlyList<ExportRowItem> Rows,
    SchoolProfile? Profile = null);

public sealed record ExportRowItem(
    string FullName,
    string? StudentNumber,
    string? Nisn,
    string? ClassroomName,
    decimal? DailyAverage,
    decimal? EarlySummative,
    decimal? FinalSummative,
    decimal? FinalScore,
    string? Status);

public sealed record ImportPreviewRow(
    int RowNumber,
    string FullName,
    string? StudentNumber,
    string? Nisn,
    string ClassroomName,
    decimal? DailyAverage,
    decimal? EarlySummative,
    decimal? FinalSummative,
    int? MatchedStudentId,
    string ActionLabel,
    bool IsValid,
    string ValidationNote);

public sealed record ImportSummary(
    int InsertedStudents,
    int UpdatedStudents,
    int SavedGradeRecords,
    int SkippedRows);

public static class DataTransferService
{
    static DataTransferService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static IReadOnlyList<ExportColumnOption> GetAvailableColumns(ExportDataKind kind) => kind switch
    {
        ExportDataKind.StudentsOnly => new List<ExportColumnOption>
        {
            new("No", "No", true),
            new("FullName", "Nama Siswa", true),
            new("StudentNumber", "Nomor Induk", true),
            new("Nisn", "NISN", true),
            new("ClassroomName", "Kelas", true)
        },
        ExportDataKind.SubjectGrades => new List<ExportColumnOption>
        {
            new("No", "No", true),
            new("FullName", "Nama Siswa", true),
            new("Nisn", "NISN", true),
            new("DailyAverage", "Nilai Harian (NH)", true),
            new("EarlySummative", "Sumatif Awal", true),
            new("FinalSummative", "Sumatif Akhir", true),
            new("FinalScore", "Nilai Akhir", true),
            new("Status", "Ketuntasan", true)
        },
        _ => new List<ExportColumnOption>
        {
            new("No", "No", true),
            new("FullName", "Nama Siswa", true),
            new("StudentNumber", "Nomor Induk", false),
            new("Nisn", "NISN", true),
            new("ClassroomName", "Kelas", true),
            new("DailyAverage", "Nilai Harian (NH)", true),
            new("EarlySummative", "Sumatif Awal", true),
            new("FinalSummative", "Sumatif Akhir", true),
            new("FinalScore", "Nilai Akhir", true),
            new("Status", "Ketuntasan", true)
        }
    };

    public static void Export(ExportRequest request)
    {
        if (request.SelectedColumnKeys.Count == 0)
        {
            throw new InvalidOperationException("Pilih minimal satu kolom sebelum melakukan export.");
        }

        if (request.IsPdf)
        {
            ExportPdf(request);
        }
        else
        {
            ExportExcel(request);
        }
    }

    public static void SaveImportReportExcel(
        string filePath,
        string academicYear,
        string semester,
        IReadOnlyList<ImportPreviewRow> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Hasil Import");

        sheet.Cell(1, 1).Value = "LAPORAN HASIL IMPORT DATA SISWA & NILAI";
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 13;

        sheet.Cell(2, 1).Value = $"Tahun Ajaran: {academicYear} | Semester: {semester} | Waktu Simpan: {DateTime.Now:dd/MM/yyyy HH:mm}";
        sheet.Cell(2, 1).Style.Font.FontColor = XLColor.DimGray;

        var headers = new[] { "No", "Nama Siswa", "Nomor Induk", "NISN", "Kelas", "Nilai Harian (NH)", "Sumatif Awal", "Sumatif Akhir", "Status Import" };
        const int headerRow = 4;
        for (int c = 0; c < headers.Length; c++)
        {
            var cell = sheet.Cell(headerRow, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#77216F");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        for (int r = 0; r < rows.Count; r++)
        {
            var item = rows[r];
            int excelRow = headerRow + 1 + r;
            sheet.Cell(excelRow, 1).Value = r + 1;
            sheet.Cell(excelRow, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            sheet.Cell(excelRow, 2).Value = item.FullName;
            sheet.Cell(excelRow, 3).Value = item.StudentNumber ?? string.Empty;
            sheet.Cell(excelRow, 4).Value = item.Nisn ?? string.Empty;
            sheet.Cell(excelRow, 5).Value = item.ClassroomName;
            sheet.Cell(excelRow, 5).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            SetNumericCell(sheet.Cell(excelRow, 6), item.DailyAverage);
            SetNumericCell(sheet.Cell(excelRow, 7), item.EarlySummative);
            SetNumericCell(sheet.Cell(excelRow, 8), item.FinalSummative);
            sheet.Cell(excelRow, 9).Value = item.ActionLabel;
        }

        var tableRange = sheet.Range(headerRow, 1, headerRow + Math.Max(1, rows.Count), headers.Length);
        tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.OutsideBorderColor = XLColor.LightGray;
        tableRange.Style.Border.InsideBorderColor = XLColor.LightGray;

        sheet.Columns().AdjustToContents();
        workbook.SaveAs(filePath);
    }

    private static void ExportExcel(ExportRequest request)
    {
        var allColumns = GetAvailableColumns(request.DataKind)
            .ToDictionary(c => c.Key, c => c.Label, StringComparer.Ordinal);
        var activeKeys = request.SelectedColumnKeys.Where(allColumns.ContainsKey).ToList();

        using var workbook = new XLWorkbook();
        var sheetTitle = request.DataKind == ExportDataKind.StudentsOnly ? "Data Siswa" : "Rekap Nilai";
        var sheet = workbook.Worksheets.Add(sheetTitle);

        sheet.Cell(1, 1).Value = request.DataKind == ExportDataKind.StudentsOnly
            ? "DAFTAR DATA SISWA"
            : $"REKAP NILAI — {request.SubjectLabel ?? "SEMUA MAPEL"}";
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 13;

        sheet.Cell(2, 1).Value = $"Tahun Ajaran: {request.AcademicYear} | Semester: {request.Semester} | Kelas: {request.ClassroomLabel}";
        sheet.Cell(2, 1).Style.Font.FontColor = XLColor.DimGray;

        const int headerRow = 4;
        for (int c = 0; c < activeKeys.Count; c++)
        {
            var cell = sheet.Cell(headerRow, c + 1);
            cell.Value = allColumns[activeKeys[c]];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#77216F");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        for (int r = 0; r < request.Rows.Count; r++)
        {
            var item = request.Rows[r];
            int excelRow = headerRow + 1 + r;
            for (int c = 0; c < activeKeys.Count; c++)
            {
                WriteExcelCell(sheet.Cell(excelRow, c + 1), activeKeys[c], r + 1, item);
            }
        }

        var tableRange = sheet.Range(headerRow, 1, headerRow + Math.Max(1, request.Rows.Count), activeKeys.Count);
        tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.OutsideBorderColor = XLColor.LightGray;
        tableRange.Style.Border.InsideBorderColor = XLColor.LightGray;

        sheet.Columns().AdjustToContents();
        for (int c = 1; c <= activeKeys.Count; c++)
        {
            if (sheet.Column(c).Width < 12)
            {
                sheet.Column(c).Width = 12;
            }
        }

        workbook.SaveAs(request.FilePath);
    }

    private static void WriteExcelCell(IXLCell cell, string key, int rowNumber, ExportRowItem item)
    {
        switch (key)
        {
            case "No":
                cell.Value = rowNumber;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                break;
            case "FullName":
                cell.Value = item.FullName;
                break;
            case "StudentNumber":
                cell.Value = item.StudentNumber ?? string.Empty;
                break;
            case "Nisn":
                cell.Value = item.Nisn ?? string.Empty;
                break;
            case "ClassroomName":
                cell.Value = item.ClassroomName ?? string.Empty;
                break;
            case "DailyAverage":
                SetNumericCell(cell, item.DailyAverage);
                break;
            case "EarlySummative":
                SetNumericCell(cell, item.EarlySummative);
                break;
            case "FinalSummative":
                SetNumericCell(cell, item.FinalSummative);
                break;
            case "FinalScore":
                SetNumericCell(cell, item.FinalScore);
                cell.Style.Font.Bold = true;
                break;
            case "Status":
                cell.Value = item.Status ?? "-";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                break;
        }
    }

    private static void SetNumericCell(IXLCell cell, decimal? value)
    {
        if (value.HasValue)
        {
            cell.Value = (double)Math.Round(value.Value, 2);
            cell.Style.NumberFormat.Format = "0.##";
        }
        else
        {
            cell.Value = string.Empty;
        }
        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
    }

    private static void ExportPdf(ExportRequest request)
    {
        var allColumns = GetAvailableColumns(request.DataKind)
            .ToDictionary(c => c.Key, c => c.Label, StringComparer.Ordinal);
        var activeKeys = request.SelectedColumnKeys.Where(allColumns.ContainsKey).ToList();
        var profile = request.Profile;
        var tanggalCetak = DateTime.Now.ToString("dd MMMM yyyy", new System.Globalization.CultureInfo("id-ID"));

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(activeKeys.Count > 6 ? PageSizes.A4.Landscape() : PageSizes.A4);
                page.Margin(1.5f, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(9.5f));

                page.Header().Column(col =>
                {
                    if (!string.IsNullOrWhiteSpace(profile?.SchoolName))
                    {
                        col.Item().Text(profile.SchoolName.ToUpperInvariant())
                            .Bold().FontSize(12).FontColor(Colors.Black);

                        if (!string.IsNullOrWhiteSpace(profile.Address))
                        {
                            col.Item().Text(profile.Address)
                                .FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                        }

                        col.Item().PaddingVertical(4).LineHorizontal(1f).LineColor("#77216F");
                    }

                    col.Item().Text(request.DataKind == ExportDataKind.StudentsOnly
                        ? "DAFTAR DATA SISWA"
                        : $"REKAP NILAI — {request.SubjectLabel ?? "MATA PELAJARAN"}")
                        .SemiBold().FontSize(13).FontColor("#77216F");

                    col.Item().PaddingBottom(6)
                        .Text($"Tahun Ajaran {request.AcademicYear} • Semester {request.Semester} • Kelas: {request.ClassroomLabel}")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                });

                page.Content().Column(content =>
                {
                    content.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            foreach (var key in activeKeys)
                            {
                                if (key == "No") columns.ConstantColumn(28);
                                else if (key == "FullName") columns.RelativeColumn(3f);
                                else if (key is "Nisn" or "StudentNumber" or "ClassroomName") columns.RelativeColumn(1.6f);
                                else columns.RelativeColumn(1.3f);
                            }
                        });

                        table.Header(header =>
                        {
                            foreach (var key in activeKeys)
                            {
                                header.Cell()
                                    .Background("#77216F")
                                    .Padding(5)
                                    .Text(allColumns[key])
                                    .FontColor(Colors.White)
                                    .SemiBold();
                            }
                        });

                        for (int r = 0; r < request.Rows.Count; r++)
                        {
                            var item = request.Rows[r];
                            var bg = r % 2 == 1 ? "#FAF8FA" : "#FFFFFF";
                            foreach (var key in activeKeys)
                            {
                                table.Cell()
                                    .Background(bg)
                                    .BorderBottom(0.5f)
                                    .BorderColor(Colors.Grey.Lighten2)
                                    .Padding(4)
                                    .Text(FormatPdfValue(key, r + 1, item));
                            }
                        }
                    });

                    content.Item().PaddingTop(24).ShowEntire().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text(" ");
                            left.Item().Text("Guru Mata Pelajaran,");
                            left.Item().PaddingTop(42).Text(!string.IsNullOrWhiteSpace(profile?.TeacherName) ? profile.TeacherName : "_________________________").SemiBold();
                            left.Item().Text(!string.IsNullOrWhiteSpace(profile?.TeacherNip) ? $"NIP. {profile.TeacherNip}" : "NIP. -").FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                        });
                        row.ConstantItem(40);
                        row.RelativeItem().Column(right =>
                        {
                            right.Item().Text($"...................., {tanggalCetak}");
                            right.Item().Text("Kepala Sekolah,");
                            right.Item().PaddingTop(42).Text(!string.IsNullOrWhiteSpace(profile?.PrincipalName) ? profile.PrincipalName : "_________________________").SemiBold();
                            right.Item().Text(!string.IsNullOrWhiteSpace(profile?.PrincipalNip) ? $"NIP. {profile.PrincipalNip}" : "NIP. -").FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                        });
                    });
                });

                page.Footer().AlignRight().Text(x =>
                {
                    x.Span("Halaman ");
                    x.CurrentPageNumber();
                    x.Span(" dari ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf(request.FilePath);
    }

    private static string FormatPdfValue(string key, int rowNumber, ExportRowItem item) => key switch
    {
        "No" => rowNumber.ToString(CultureInfo.InvariantCulture),
        "FullName" => item.FullName,
        "StudentNumber" => item.StudentNumber ?? "-",
        "Nisn" => item.Nisn ?? "-",
        "ClassroomName" => item.ClassroomName ?? "-",
        "DailyAverage" => item.DailyAverage?.ToString("0.##", CultureInfo.CurrentCulture) ?? "-",
        "EarlySummative" => item.EarlySummative?.ToString("0.##", CultureInfo.CurrentCulture) ?? "-",
        "FinalSummative" => item.FinalSummative?.ToString("0.##", CultureInfo.CurrentCulture) ?? "-",
        "FinalScore" => item.FinalScore?.ToString("0.##", CultureInfo.CurrentCulture) ?? "-",
        "Status" => item.Status ?? "-",
        _ => "-"
    };

    public static List<ImportPreviewRow> PreviewImport(
        string filePath,
        string fallbackClassroomName,
        IReadOnlyList<Student> existingStudents,
        IReadOnlyList<LookupItem>? availableClassrooms = null)
    {
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        var rawRecords = ext switch
        {
            ".xlsx" => ReadRawFromExcel(filePath),
            ".pdf" => ReadRawFromPdf(filePath),
            _ => throw new NotSupportedException($"Format '{ext}' tidak didukung. Gunakan file Excel (.xlsx) atau PDF (.pdf).")
        };

        var byNisn = existingStudents
            .Where(s => !string.IsNullOrWhiteSpace(s.Nisn))
            .GroupBy(s => s.Nisn!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var byNis = existingStudents
            .Where(s => !string.IsNullOrWhiteSpace(s.StudentNumber))
            .GroupBy(s => s.StudentNumber!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var byName = existingStudents
            .GroupBy(s => s.FullName.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var previews = new List<ImportPreviewRow>();
        int rowIndex = 1;
        foreach (var raw in rawRecords)
        {
            var cleanName = raw.FullName.Trim();
            if (string.IsNullOrWhiteSpace(cleanName))
            {
                continue;
            }

            Student? matched = null;
            if (!string.IsNullOrWhiteSpace(raw.Nisn) && byNisn.TryGetValue(raw.Nisn.Trim(), out var mNisn))
            {
                matched = mNisn;
            }
            else if (!string.IsNullOrWhiteSpace(raw.StudentNumber) && byNis.TryGetValue(raw.StudentNumber.Trim(), out var mNis))
            {
                matched = mNis;
            }
            else if (byName.TryGetValue(cleanName, out var mName))
            {
                matched = mName;
            }

            var candidateClass = !string.IsNullOrWhiteSpace(raw.ClassroomName)
                ? raw.ClassroomName.Trim()
                : (matched?.ClassroomName ?? fallbackClassroomName);

            var matchedClassItem = availableClassrooms is not null
                ? FindMatchingClassroom(availableClassrooms, candidateClass)
                : null;
            var resolvedClass = matchedClassItem?.Name ?? candidateClass;

            bool validScore = IsScoreRangeValid(raw.DailyAverage)
                && IsScoreRangeValid(raw.EarlySummative)
                && IsScoreRangeValid(raw.FinalSummative);

            string note = !validScore
                ? "Nilai di luar rentang 0–100"
                : matched is not null
                    ? $"Cocok dengan siswa ID #{matched.Id}"
                    : "Akan ditambahkan ke Data Siswa";

            previews.Add(new ImportPreviewRow(
                rowIndex++,
                cleanName,
                NormalizeText(raw.StudentNumber),
                NormalizeText(raw.Nisn),
                resolvedClass,
                raw.DailyAverage,
                raw.EarlySummative,
                raw.FinalSummative,
                matched?.Id,
                !validScore ? "Baris Tidak Valid" : matched is not null ? "Update Siswa Lama" : "Siswa Baru",
                validScore,
                note));
        }

        return previews;
    }

    public static ImportSummary CommitImport(
        IReadOnlyList<ImportPreviewRow> previewRows,
        int? activePeriodId,
        int? fallbackClassroomId,
        int? subjectId,
        bool addNewStudents,
        bool updateExistingStudents,
        bool saveGrades,
        StudentRepository studentRepo,
        AcademicRepository academicRepo,
        GradeRepository gradeRepo)
    {
        int inserted = 0;
        int updated = 0;
        int gradeSaved = 0;
        int skipped = 0;

        int? effectivePeriodId = activePeriodId is > 0
            ? activePeriodId
            : academicRepo.GetActivePeriod()?.Id;

        var dailyBatch = new Dictionary<int, List<(int StudentId, decimal? Score)>>();
        var earlyBatch = new Dictionary<int, List<(int StudentId, decimal? Score)>>();
        var finalBatch = new Dictionary<int, List<(int StudentId, decimal? Score)>>();

        var allCurrentStudents = studentRepo.GetAll(includeArchived: true, academicPeriodId: effectivePeriodId);
        var existingById = allCurrentStudents.ToDictionary(s => s.Id);
        var usedNisns = new HashSet<string>(
            allCurrentStudents.Where(s => !string.IsNullOrWhiteSpace(s.Nisn)).Select(s => s.Nisn!.Trim()),
            StringComparer.OrdinalIgnoreCase);
        var usedNis = new HashSet<string>(
            allCurrentStudents.Where(s => !string.IsNullOrWhiteSpace(s.StudentNumber)).Select(s => s.StudentNumber!.Trim()),
            StringComparer.OrdinalIgnoreCase);

        foreach (var row in previewRows)
        {
            if (!row.IsValid)
            {
                skipped++;
                continue;
            }

            int? targetClassroomId = ResolveOrCreateClassroomId(row.ClassroomName, fallbackClassroomId, academicRepo);
            int studentId;
            int? finalEnrolledClassId = targetClassroomId;

            if (row.MatchedStudentId is int existingId && existingById.TryGetValue(existingId, out var current))
            {
                studentId = existingId;
                int? desiredClassId = (targetClassroomId is > 0 ? targetClassroomId : current.ClassroomId);
                if (desiredClassId is <= 0) desiredClassId = null;
                finalEnrolledClassId = desiredClassId;

                if (updateExistingStudents)
                {
                    var safeNisn = (!string.IsNullOrWhiteSpace(row.Nisn) && !usedNisns.Contains(row.Nisn))
                        ? row.Nisn
                        : current.Nisn;
                    var safeNis = (!string.IsNullOrWhiteSpace(row.StudentNumber) && !usedNis.Contains(row.StudentNumber))
                        ? row.StudentNumber
                        : current.StudentNumber;

                    if (!string.IsNullOrWhiteSpace(safeNisn)) usedNisns.Add(safeNisn);
                    if (!string.IsNullOrWhiteSpace(safeNis)) usedNis.Add(safeNis);

                    var mergedStudent = current with
                    {
                        FullName = row.FullName,
                        StudentNumber = safeNis,
                        Nisn = safeNisn,
                        IsActive = true,
                        ClassroomId = desiredClassId
                    };

                    try
                    {
                        studentRepo.Save(mergedStudent, desiredClassId is > 0 ? effectivePeriodId : null);
                    }
                    catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
                    {
                        // Jika siswa lama sudah memiliki nilai di kelas sebelumnya, pertahankan kelas lamanya
                        finalEnrolledClassId = current.ClassroomId;
                        studentRepo.Save(
                            mergedStudent with { ClassroomId = current.ClassroomId },
                            current.ClassroomId is > 0 ? effectivePeriodId : null);
                    }
                    updated++;
                }
                else if (effectivePeriodId is > 0 && desiredClassId is > 0 && current.ClassroomId != desiredClassId)
                {
                    try
                    {
                        studentRepo.Save(current with { ClassroomId = desiredClassId }, effectivePeriodId);
                    }
                    catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
                    {
                        finalEnrolledClassId = current.ClassroomId;
                    }
                }
            }
            else
            {
                if (!addNewStudents)
                {
                    skipped++;
                    continue;
                }

                int? validClassId = targetClassroomId is > 0 ? targetClassroomId : null;
                finalEnrolledClassId = validClassId;
                var safeNisn = (!string.IsNullOrWhiteSpace(row.Nisn) && !usedNisns.Contains(row.Nisn)) ? row.Nisn : null;
                var safeNis = (!string.IsNullOrWhiteSpace(row.StudentNumber) && !usedNis.Contains(row.StudentNumber)) ? row.StudentNumber : null;

                if (!string.IsNullOrWhiteSpace(safeNisn)) usedNisns.Add(safeNisn);
                if (!string.IsNullOrWhiteSpace(safeNis)) usedNis.Add(safeNis);

                var newStudent = new Student(
                    0,
                    row.FullName,
                    safeNis,
                    safeNisn,
                    true,
                    validClassId,
                    null);
                studentRepo.Save(newStudent, validClassId is > 0 ? effectivePeriodId : null);
                inserted++;

                var created = studentRepo.GetAll(search: safeNisn ?? row.FullName, includeArchived: true, academicPeriodId: effectivePeriodId)
                    .FirstOrDefault(s =>
                        (!string.IsNullOrWhiteSpace(safeNisn) && string.Equals(s.Nisn, safeNisn, StringComparison.OrdinalIgnoreCase))
                        || string.Equals(s.FullName, row.FullName, StringComparison.OrdinalIgnoreCase));

                if (created is null)
                {
                    continue;
                }
                studentId = created.Id;
            }

            if (saveGrades && effectivePeriodId is > 0 && subjectId is > 0 && finalEnrolledClassId is int gradeClassId && gradeClassId > 0)
            {
                if (row.DailyAverage.HasValue)
                {
                    AddToBatch(dailyBatch, gradeClassId, studentId, row.DailyAverage);
                }
                if (row.EarlySummative.HasValue)
                {
                    AddToBatch(earlyBatch, gradeClassId, studentId, row.EarlySummative);
                }
                if (row.FinalSummative.HasValue)
                {
                    AddToBatch(finalBatch, gradeClassId, studentId, row.FinalSummative);
                }
            }
        }

        if (saveGrades && effectivePeriodId is int periodId && periodId > 0 && subjectId is int subjId && subjId > 0)
        {
            foreach (var (cid, items) in dailyBatch)
            {
                gradeRepo.SaveScores(periodId, cid, subjId, GradeComponent.DailyAverage, items);
                gradeSaved += items.Count;
            }
            foreach (var (cid, items) in earlyBatch)
            {
                gradeRepo.SaveScores(periodId, cid, subjId, GradeComponent.EarlySummative, items);
                gradeSaved += items.Count;
            }
            foreach (var (cid, items) in finalBatch)
            {
                gradeRepo.SaveScores(periodId, cid, subjId, GradeComponent.FinalSummative, items);
                gradeSaved += items.Count;
            }
        }

        return new ImportSummary(inserted, updated, gradeSaved, skipped);
    }

    private sealed record RawImportRow(
        string FullName,
        string? StudentNumber,
        string? Nisn,
        string? ClassroomName,
        decimal? DailyAverage,
        decimal? EarlySummative,
        decimal? FinalSummative);

    private static List<RawImportRow> ReadRawFromExcel(string filePath)
    {
        var list = new List<RawImportRow>();
        using var workbook = new XLWorkbook(filePath);
        var sheet = workbook.Worksheets.First();
        var usedRows = sheet.RangeUsed()?.RowsUsed().ToList();
        if (usedRows is null || usedRows.Count < 2)
        {
            return list;
        }

        int headerIndex = 0;
        for (int i = 0; i < Math.Min(usedRows.Count, 12); i++)
        {
            if (usedRows[i].CellsUsed().Any(c => c.GetString().Contains("nama", StringComparison.OrdinalIgnoreCase)))
            {
                headerIndex = i;
                break;
            }
        }

        var headers = usedRows[headerIndex].CellsUsed()
            .ToDictionary(c => c.Address.ColumnNumber, c => c.GetString().Trim());
        var map = DetectColumns(headers);

        foreach (var row in usedRows.Skip(headerIndex + 1))
        {
            var name = map.NameCol > 0 ? row.Cell(map.NameCol).GetString().Trim() : string.Empty;
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            list.Add(new RawImportRow(
                name,
                map.NisCol > 0 ? NormalizeText(row.Cell(map.NisCol).GetString()) : null,
                map.NisnCol > 0 ? NormalizeText(row.Cell(map.NisnCol).GetString()) : null,
                map.ClassCol > 0 ? NormalizeText(row.Cell(map.ClassCol).GetString()) : null,
                map.NhCol > 0 ? ParseScore(row.Cell(map.NhCol).GetString()) : null,
                map.EarlyCol > 0 ? ParseScore(row.Cell(map.EarlyCol).GetString()) : null,
                map.FinalCol > 0 ? ParseScore(row.Cell(map.FinalCol).GetString()) : null));
        }

        return list;
    }

    private static List<RawImportRow> ReadRawFromPdf(string filePath)
    {
        var list = new List<RawImportRow>();
        using var pdf = PdfDocument.Open(filePath);

        foreach (var page in pdf.GetPages())
        {
            var wordLines = page.GetWords()
                .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 4.0) * 4.0)
                .OrderByDescending(g => g.Key);

            foreach (var lineGroup in wordLines)
            {
                var orderedWords = lineGroup.OrderBy(w => w.BoundingBox.Left).ToList();
                var cells = SplitWordsIntoColumns(orderedWords);
                if (cells.Count == 0)
                {
                    continue;
                }

                if (cells.Any(c => c.Contains("Nama Siswa", StringComparison.OrdinalIgnoreCase)
                                || c.Contains("DAFTAR DATA", StringComparison.OrdinalIgnoreCase)
                                || c.Contains("REKAP NILAI", StringComparison.OrdinalIgnoreCase)
                                || c.StartsWith("Tahun Ajaran", StringComparison.OrdinalIgnoreCase)
                                || c.StartsWith("Halaman ", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                int offset = int.TryParse(cells[0], out _) && cells.Count > 1 ? 1 : 0;
                if (cells.Count <= offset)
                {
                    continue;
                }

                var name = cells[offset].Trim();
                if (string.IsNullOrWhiteSpace(name) || name.Equals("Nama", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string? nis = null;
                string? nisn = null;
                string? classroom = null;
                var numericScores = new List<decimal>();

                for (int i = offset + 1; i < cells.Count; i++)
                {
                    var token = cells[i].Trim();
                    if (string.IsNullOrWhiteSpace(token) || token == "-")
                    {
                        continue;
                    }

                    if (token.StartsWith("Kelas", StringComparison.OrdinalIgnoreCase))
                    {
                        classroom = token;
                    }
                    else if (token.All(char.IsDigit) && token.Length >= 8)
                    {
                        nisn ??= token;
                    }
                    else if (token.All(char.IsDigit) && token.Length is >= 4 and < 8 && numericScores.Count == 0 && nis is null)
                    {
                        nis = token;
                    }
                    else if (ParseScore(token) is decimal score)
                    {
                        numericScores.Add(score);
                    }
                }

                list.Add(new RawImportRow(
                    name,
                    nis,
                    nisn,
                    classroom,
                    numericScores.Count > 0 ? numericScores[0] : null,
                    numericScores.Count > 1 ? numericScores[1] : null,
                    numericScores.Count > 2 ? numericScores[2] : null));
            }
        }

        return list;
    }

    private static List<string> SplitWordsIntoColumns(List<UglyToad.PdfPig.Content.Word> words)
    {
        if (words.Count == 0)
        {
            return new List<string>();
        }

        var fullLine = string.Join(" ", words.Select(w => w.Text));
        if (fullLine.Contains('|') || fullLine.Contains('\t'))
        {
            return fullLine.Split(new[] { '|', '\t' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        var columns = new List<string>();
        var current = words[0].Text;
        for (int i = 1; i < words.Count; i++)
        {
            double gap = words[i].BoundingBox.Left - words[i - 1].BoundingBox.Right;
            if (gap > 11.0)
            {
                columns.Add(current.Trim());
                current = words[i].Text;
            }
            else
            {
                current += " " + words[i].Text;
            }
        }
        columns.Add(current.Trim());
        return columns;
    }

    private static (int NameCol, int NisCol, int NisnCol, int ClassCol, int NhCol, int EarlyCol, int FinalCol) DetectColumns(
        Dictionary<int, string> headers)
    {
        int nameCol = 0, nisCol = 0, nisnCol = 0, classCol = 0, nhCol = 0, earlyCol = 0, finalCol = 0;

        foreach (var (col, raw) in headers)
        {
            var h = raw.ToLowerInvariant();
            if (nameCol == 0 && h.Contains("nama")) nameCol = col;
            else if (nisnCol == 0 && h.Contains("nisn")) nisnCol = col;
            else if (nisCol == 0 && (h.Contains("induk") || h == "nis" || h.Contains("no. induk"))) nisCol = col;
            else if (classCol == 0 && (h.Contains("kelas") || h.Contains("rombel"))) classCol = col;
            else if (nhCol == 0 && (h == "nh" || h.Contains("harian") || h.Contains("rata-rata"))) nhCol = col;
            else if (earlyCol == 0 && h.Contains("awal")) earlyCol = col;
            else if (finalCol == 0 && h.Contains("sumatif akhir")) finalCol = col;
        }

        if (nameCol == 0)
        {
            bool hasNo = headers.TryGetValue(1, out var first)
                && (first.Equals("no", StringComparison.OrdinalIgnoreCase) || first.Equals("no.", StringComparison.OrdinalIgnoreCase));
            int offset = hasNo ? 1 : 0;
            return (1 + offset, 2 + offset, 3 + offset, 4 + offset, 0, 0, 0);
        }

        return (nameCol, nisCol, nisnCol, classCol, nhCol, earlyCol, finalCol);
    }

    private static int? ResolveOrCreateClassroomId(
        string? rawName,
        int? fallbackClassroomId,
        AcademicRepository academicRepo)
    {
        var activeClassrooms = academicRepo.GetClassrooms();
        if (!string.IsNullOrWhiteSpace(rawName) && rawName != "-")
        {
            var matched = FindMatchingClassroom(activeClassrooms, rawName);
            if (matched is not null)
            {
                return matched.Id;
            }

            var shortKey = NormalizeClassKey(rawName);
            var cleanLabel = string.IsNullOrWhiteSpace(shortKey) ? rawName.Trim() : shortKey;
            try
            {
                academicRepo.AddClassroom(cleanLabel);
            }
            catch (SqliteException)
            {
            }

            var created = FindMatchingClassroom(academicRepo.GetClassrooms(), rawName);
            if (created is not null)
            {
                return created.Id;
            }
        }

        if (fallbackClassroomId is int fb && fb > 0 && activeClassrooms.Any(c => c.Id == fb))
        {
            return fb;
        }

        return activeClassrooms.FirstOrDefault()?.Id;
    }

    private static LookupItem? FindMatchingClassroom(IReadOnlyList<LookupItem> classrooms, string input)
    {
        var exact = classrooms.FirstOrDefault(c => c.Name.Equals(input.Trim(), StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        var targetKey = NormalizeClassKey(input);
        if (string.IsNullOrWhiteSpace(targetKey))
        {
            return null;
        }

        return classrooms.FirstOrDefault(c =>
            NormalizeClassKey(c.Name).Equals(targetKey, StringComparison.OrdinalIgnoreCase));
    }

    private static string NormalizeClassKey(string s) =>
        s.Replace("kelas", "", StringComparison.OrdinalIgnoreCase)
         .Replace("rombel", "", StringComparison.OrdinalIgnoreCase)
         .Replace(" ", "")
         .Trim();

    private static void AddToBatch(
        Dictionary<int, List<(int StudentId, decimal? Score)>> batch,
        int classroomId,
        int studentId,
        decimal? score)
    {
        if (!batch.TryGetValue(classroomId, out var list))
        {
            list = new List<(int StudentId, decimal? Score)>();
            batch[classroomId] = list;
        }
        list.Add((studentId, score));
    }

    private static decimal? ParseScore(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Trim() == "-")
        {
            return null;
        }

        if (decimal.TryParse(raw.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out var val)
            || decimal.TryParse(raw.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out val))
        {
            return val;
        }
        return null;
    }

    private static bool IsScoreRangeValid(decimal? score) => score is null or (>= 0 and <= 100);

    private static string? NormalizeText(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Trim() == "-" ? null : value.Trim();
}
