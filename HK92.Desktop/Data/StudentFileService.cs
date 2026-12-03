using System.Text.RegularExpressions;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;

namespace HK92.Desktop.Data;

internal static class StudentFileService
{
    private static readonly string[] DefaultSdClassrooms =
    [
        "Kelas 1",
        "Kelas 2",
        "Kelas 3",
        "Kelas 4",
        "Kelas 5",
        "Kelas 6"
    ];

    static StudentFileService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    // 1. EKSPOR KE EXCEL (.xlsx) + SHEET REFERENSI KELAS 1–6
    public static void ExportToExcel(
        string filePath,
        IEnumerable<Student> students,
        IReadOnlyList<LookupItem> classrooms)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Data Siswa");

        sheet.Cell(1, 1).Value = "Nama Siswa";
        sheet.Cell(1, 2).Value = "Nomor Induk";
        sheet.Cell(1, 3).Value = "NISN";
        sheet.Cell(1, 4).Value = "Kelas";

        var headerRange = sheet.Range(1, 1, 1, 4);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.LightGray;

        int row = 2;
        foreach (var s in students)
        {
            sheet.Cell(row, 1).Value = s.FullName;
            sheet.Cell(row, 2).Value = s.StudentNumber ?? string.Empty;
            sheet.Cell(row, 3).Value = s.Nisn ?? string.Empty;
            sheet.Cell(row, 4).Value = s.ClassroomName ?? string.Empty;
            row++;
        }

        var classOptions = DefaultSdClassrooms
            .Concat(classrooms.Select(c => c.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var refSheet = workbook.Worksheets.Add("Daftar Kelas");
        refSheet.Cell(1, 1).Value = "Daftar Kelas SD";
        refSheet.Cell(1, 1).Style.Font.Bold = true;

        for (int i = 0; i < classOptions.Count; i++)
        {
            refSheet.Cell(i + 2, 1).Value = classOptions[i];
        }
        refSheet.Columns().AdjustToContents();

        var validation = sheet.Range("D2:D500").CreateDataValidation();
        validation.List(refSheet.Range(2, 1, classOptions.Count + 1, 1), true);
        validation.ShowErrorMessage = false;

        sheet.Columns().AdjustToContents();
        if (sheet.Column(1).Width < 25) sheet.Column(1).Width = 25;
        if (sheet.Column(2).Width < 16) sheet.Column(2).Width = 16;
        if (sheet.Column(3).Width < 16) sheet.Column(3).Width = 16;
        if (sheet.Column(4).Width < 18) sheet.Column(4).Width = 18;

        workbook.SaveAs(filePath);
    }

    // 2. EKSPOR KE PDF (.pdf)
    public static void ExportToPdf(string filePath, IReadOnlyList<Student> students)
    {
        QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(2, Unit.Centimetre);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Text("Daftar Data Siswa").SemiBold().FontSize(16);

                page.Content().PaddingVertical(10).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(30);
                        columns.RelativeColumn(3);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                        columns.RelativeColumn(2);
                    });

                    table.Header(header =>
                    {
                        header.Cell().BorderBottom(1).Padding(4).Text("No").Bold();
                        header.Cell().BorderBottom(1).Padding(4).Text("Nama Siswa").Bold();
                        header.Cell().BorderBottom(1).Padding(4).Text("Nomor Induk").Bold();
                        header.Cell().BorderBottom(1).Padding(4).Text("NISN").Bold();
                        header.Cell().BorderBottom(1).Padding(4).Text("Kelas").Bold();
                    });

                    for (int i = 0; i < students.Count; i++)
                    {
                        var s = students[i];
                        table.Cell().BorderBottom(0.5f).Padding(4).Text($"{i + 1}");
                        table.Cell().BorderBottom(0.5f).Padding(4).Text(s.FullName);
                        table.Cell().BorderBottom(0.5f).Padding(4).Text(s.StudentNumber ?? "-");
                        table.Cell().BorderBottom(0.5f).Padding(4).Text(s.Nisn ?? "-");
                        table.Cell().BorderBottom(0.5f).Padding(4).Text(s.ClassroomName ?? "-");
                    }
                });
            });
        }).GeneratePdf(filePath);
    }

    // 3. IMPOR DARI FILE (.xlsx, .docx, .pdf)
    public static List<Student> ImportFromFile(string filePath, AcademicRepository academic)
    {
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext switch
        {
            ".xlsx" => ImportFromExcel(filePath, academic),
            ".docx" => ImportFromWord(filePath, academic),
            ".pdf" => ImportFromPdf(filePath, academic),
            _ => throw new NotSupportedException($"Format file '{ext}' belum didukung.")
        };
    }

    private static List<Student> ImportFromExcel(string filePath, AcademicRepository academic)
    {
        var result = new List<Student>();
        using var workbook = new XLWorkbook(filePath);
        var worksheet = workbook.Worksheets.First();
        var usedRows = worksheet.RangeUsed()?.RowsUsed().ToList();
        if (usedRows is null || usedRows.Count < 2)
        {
            return result;
        }

        // Cari baris header yang mengandung kata "Nama" (jika ada kop sekolah di baris 1-5)
        int headerRowIdx = 0;
        for (int i = 0; i < Math.Min(usedRows.Count, 10); i++)
        {
            var texts = usedRows[i].CellsUsed().Select(c => c.GetString().Trim()).ToList();
            if (texts.Any(t => t.Contains("nama", StringComparison.OrdinalIgnoreCase)))
            {
                headerRowIdx = i;
                break;
            }
        }

        var headerCells = usedRows[headerRowIdx].CellsUsed()
            .ToDictionary(c => c.Address.ColumnNumber, c => c.GetString().Trim());
        var map = DetectColumnMap(headerCells);

        foreach (var row in usedRows.Skip(headerRowIdx + 1))
        {
            var rawName = row.Cell(map.NameCol).GetString().Trim();
            if (IsNonStudentLine(rawName))
            {
                continue;
            }

            var nis = map.NisCol > 0 ? Normalize(row.Cell(map.NisCol).GetString()) : null;
            var nisn = map.NisnCol > 0 ? Normalize(row.Cell(map.NisnCol).GetString()) : null;
            var className = map.ClassCol > 0 ? row.Cell(map.ClassCol).GetString().Trim() : string.Empty;

            if (TryParseCombinedLine(rawName, out var parsedName, out var parsedNisn, out var parsedClass))
            {
                rawName = parsedName;
                nisn ??= parsedNisn;
                if (string.IsNullOrWhiteSpace(className)) className = parsedClass;
            }

            result.Add(CreateStudent(rawName, nis, nisn, className, academic));
        }

        return result;
    }

    private static List<Student> ImportFromWord(string filePath, AcademicRepository academic)
    {
        var result = new List<Student>();
        using var doc = WordprocessingDocument.Open(filePath, false);
        var table = doc.MainDocumentPart?.Document?.Body?.Elements<Table>().FirstOrDefault()
            ?? throw new InvalidOperationException("Tidak ditemukan tabel data siswa di dalam file Word.");

        var rows = table.Elements<TableRow>().ToList();
        if (rows.Count < 2)
        {
            return result;
        }

        var firstRowCells = rows[0].Elements<TableCell>().Select(c => c.InnerText.Trim()).ToList();
        var headerDict = firstRowCells
            .Select((text, index) => (Index: index + 1, Text: text))
            .ToDictionary(x => x.Index, x => x.Text);
        var map = DetectColumnMap(headerDict);

        foreach (var row in rows.Skip(1))
        {
            var cells = row.Elements<TableCell>().Select(c => c.InnerText.Trim()).ToList();
            if (cells.Count < map.NameCol)
            {
                continue;
            }

            var rawName = cells[map.NameCol - 1];
            if (IsNonStudentLine(rawName))
            {
                continue;
            }

            var nis = map.NisCol > 0 && cells.Count >= map.NisCol ? Normalize(cells[map.NisCol - 1]) : null;
            var nisn = map.NisnCol > 0 && cells.Count >= map.NisnCol ? Normalize(cells[map.NisnCol - 1]) : null;
            var className = map.ClassCol > 0 && cells.Count >= map.ClassCol ? cells[map.ClassCol - 1] : string.Empty;

            if (TryParseCombinedLine(rawName, out var parsedName, out var parsedNisn, out var parsedClass))
            {
                rawName = parsedName;
                nisn ??= parsedNisn;
                if (string.IsNullOrWhiteSpace(className)) className = parsedClass;
            }

            result.Add(CreateStudent(rawName, nis, nisn, className, academic));
        }

        return result;
    }

    private static List<Student> ImportFromPdf(string filePath, AcademicRepository academic)
    {
        var result = new List<Student>();
        using var pdf = PdfDocument.Open(filePath);

        foreach (var page in pdf.GetPages())
        {
            var lines = page.GetWords()
                .GroupBy(w => Math.Round(w.BoundingBox.Bottom / 4.0) * 4.0)
                .OrderByDescending(g => g.Key);

            foreach (var line in lines)
            {
                var orderedWords = line.OrderBy(w => w.BoundingBox.Left).ToList();
                var lineText = string.Join(" ", orderedWords.Select(w => w.Text)).Trim();
                if (IsNonStudentLine(lineText))
                {
                    continue;
                }

                // 1. Format Dapodik / Emis tergabung: "1 Safitri 3163113327 P - Islam Kelas 4 Aktif"
                if (TryParseCombinedLine(lineText, out var cName, out var cNisn, out var cClass))
                {
                    result.Add(CreateStudent(cName, null, cNisn, cClass, academic));
                    continue;
                }

                // 2. Format pemisah tab / pipa / spasi lebar antar kolom PDF
                var parts = lineText.Contains('|') || lineText.Contains('\t')
                    ? lineText.Split(['|', '\t'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    : SplitByLargeColumnGap(orderedWords);

                if (parts.Length < 1)
                {
                    continue;
                }

                int offset = int.TryParse(parts[0], out _) && parts.Length > 1 ? 1 : 0;
                var fullName = parts[offset].Trim();
                if (IsNonStudentLine(fullName))
                {
                    continue;
                }

                var nis = parts.Length > offset + 1 ? Normalize(parts[offset + 1]) : null;
                var nisn = parts.Length > offset + 2 ? Normalize(parts[offset + 2]) : null;
                var className = parts.Length > offset + 3 ? parts[offset + 3].Trim() : string.Empty;

                result.Add(CreateStudent(fullName, nis, nisn, className, academic));
            }
        }

        return result;
    }

    private static string[] SplitByLargeColumnGap(List<UglyToad.PdfPig.Content.Word> words)
    {
        if (words.Count == 0)
            return [];

        var cols = new List<string>();
        var current = new List<string> { words[0].Text };

        for (int i = 1; i < words.Count; i++)
        {
            double gap = words[i].BoundingBox.Left - words[i - 1].BoundingBox.Right;
            if (gap > 14.0)
            {
                cols.Add(string.Join(" ", current));
                current.Clear();
            }
            current.Add(words[i].Text);
        }

        if (current.Count > 0)
            cols.Add(string.Join(" ", current));

        return [.. cols];
    }

    private static bool TryParseCombinedLine(
        string text,
        out string fullName,
        out string? nisn,
        out string classroom)
    {
        fullName = string.Empty;
        nisn = null;
        classroom = string.Empty;

        // Pola: [No opsional] [Nama Lengkap] [NISN 8-12 digit] [L/P] ... [Kelas 1-6] [Aktif opsional]
        var match = Regex.Match(
            text.Trim(),
            @"^(?:\d+[\.\)]?\s+)?(?<name>[A-Za-zÀ-ÿ\s\.\-\']{2,}?)\s+(?<nisn>\d{8,12})\s+[LP]\b.*?\b(?:Kelas\s*)?(?<cls>[1-6])\b",
            RegexOptions.IgnoreCase);

        if (!match.Success)
            return false;

        fullName = Regex.Replace(match.Groups["name"].Value.Trim(), @"\s+", " ");
        nisn = match.Groups["nisn"].Value.Trim();
        classroom = $"Kelas {match.Groups["cls"].Value}";
        return !IsNonStudentLine(fullName);
    }

    private static bool IsNonStudentLine(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return true;

        var t = text.Trim();
        if (t.Length < 2 || double.TryParse(t, out _))
            return true;

        if (t.Equals("Nama", StringComparison.OrdinalIgnoreCase) ||
            t.Equals("Nama Siswa", StringComparison.OrdinalIgnoreCase) ||
            t.Equals("Nama Lengkap", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("No ", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("No.", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("Total:", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("Jumlah", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("SD NEGERI", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("SDN ", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("DAFTAR ", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("DATA SISWA", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("LAPORAN ", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("TAHUN AJARAN", StringComparison.OrdinalIgnoreCase) ||
            t.StartsWith("SEMESTER", StringComparison.OrdinalIgnoreCase) ||
            t.Contains("Kepala Sekolah", StringComparison.OrdinalIgnoreCase) ||
            t.Contains("Wali Kelas", StringComparison.OrdinalIgnoreCase) ||
            t.Contains("NIP.", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Baris tanggal kota seperti "TOLI-TOLI, 16 November 2026"
        if (Regex.IsMatch(t, @"^[A-Z\s\-]+,\s*\d{1,2}\s+[A-Za-z]+\s+\d{4}$"))
            return true;

        return false;
    }

    private static (int NameCol, int NisCol, int NisnCol, int ClassCol) DetectColumnMap(
        Dictionary<int, string> headers)
    {
        int nameCol = 0, nisCol = 0, nisnCol = 0, classCol = 0;

        foreach (var (col, rawHeader) in headers)
        {
            var h = rawHeader.ToLowerInvariant();
            if (nameCol == 0 && h.Contains("nama"))
            {
                nameCol = col;
            }
            else if (nisnCol == 0 && h.Contains("nisn"))
            {
                nisnCol = col;
            }
            else if (nisCol == 0 && (h.Contains("induk") || h == "nis" || h.Contains("no. induk")))
            {
                nisCol = col;
            }
            else if (classCol == 0 && (h.Contains("kelas") || h.Contains("rombel")))
            {
                classCol = col;
            }
        }

        if (nameCol == 0)
        {
            bool hasRowNumberCol = headers.TryGetValue(1, out var first)
                && (first.Equals("no", StringComparison.OrdinalIgnoreCase)
                    || first.Equals("no.", StringComparison.OrdinalIgnoreCase));

            int offset = hasRowNumberCol ? 1 : 0;
            return (1 + offset, 2 + offset, 3 + offset, 4 + offset);
        }

        return (nameCol, nisCol, nisnCol, classCol);
    }

    private static Student CreateStudent(
        string fullName,
        string? studentNumber,
        string? nisn,
        string className,
        AcademicRepository academic)
    {
        var matchedClass = ResolveOrCreateClassroom(className, academic);

        return new Student(0, string.Empty, null, null, true) with
        {
            FullName = fullName,
            StudentNumber = studentNumber,
            Nisn = nisn,
            ClassroomId = matchedClass?.Id,
            ClassroomName = matchedClass?.Name
        };
    }

    private static LookupItem? ResolveOrCreateClassroom(string rawClassName, AcademicRepository academic)
    {
        var clean = rawClassName.Trim();
        if (string.IsNullOrWhiteSpace(clean)
            || clean == "-"
            || clean.Equals("Belum ditempatkan", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (int.TryParse(clean, out int grade) && grade is >= 1 and <= 6)
        {
            clean = $"Kelas {grade}";
        }

        var classrooms = academic.GetClassrooms();
        var existing = FindMatchingClassroom(classrooms, clean);
        if (existing is not null)
        {
            return existing;
        }

        try
        {
            academic.AddClassroom(clean);
        }
        catch (SqliteException)
        {
            // Abaikan jika kelas sudah dibuat
        }

        return FindMatchingClassroom(academic.GetClassrooms(), clean);
    }

    private static LookupItem? FindMatchingClassroom(IReadOnlyList<LookupItem> classrooms, string input)
    {
        static string NormalizeClassKey(string s) =>
            s.Replace("kelas", "", StringComparison.OrdinalIgnoreCase)
             .Replace(" ", "")
             .Trim();

        var inputKey = NormalizeClassKey(input);

        return classrooms.FirstOrDefault(c =>
            c.Name.Equals(input, StringComparison.OrdinalIgnoreCase)
            || NormalizeClassKey(c.Name).Equals(inputKey, StringComparison.OrdinalIgnoreCase));
    }

    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var clean = value.Trim().TrimStart('\'').Trim();
        return string.IsNullOrWhiteSpace(clean) || clean == "-" ? null : clean;
    }
}