using System.Drawing;
using System.IO;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using HK92.Desktop.Models;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using WColor = DocumentFormat.OpenXml.Wordprocessing.Color;

namespace HK92.Desktop.Data;

public sealed partial class ReportExportService
{
    public void ExportStudentReportCardsToWord(
        AcademicPeriod period,
        LookupItem classroom,
        int? onlyStudentId,
        SchoolHeaderConfig headerConfig,
        DateTime printDate,
        string filePath)
    {
        var profile = academic.GetSchoolProfile();
        var cards = BuildStudentReportCards(period.Id, classroom.Id, onlyStudentId);

        using var wordDoc = WordprocessingDocument.Create(filePath, WordprocessingDocumentType.Document);
        var mainPart = wordDoc.AddMainDocumentPart();
        mainPart.Document = new Document(new Body());
        var body = mainPart.Document.Body!;

        // Pengaturan Margin Halaman A4 (1.5 cm)
        body.Append(new SectionProperties(
            new PageSize { Width = 11906U, Height = 16838U },
            new PageMargin
            {
                Top = 850,
                Bottom = 850,
                Left = 900,
                Right = 900
            }));

        string? dinasRelId = AddLogoImagePart(mainPart, headerConfig.DinasLogoPath);
        string? schoolRelId = AddLogoImagePart(mainPart, headerConfig.SchoolLogoPath);
        var dinasSize = CalculateLogoEmus(headerConfig.DinasLogoPath, maxPx: 62);
        var schoolSize = CalculateLogoEmus(headerConfig.SchoolLogoPath, maxPx: 62);

        uint drawingId = 1;

        for (int index = 0; index < cards.Count; index++)
        {
            var card = cards[index];

            // 1. KOP SEKOLAH (Logo Dinas | Identitas Sekolah | Logo Sekolah)
            body.Append(CreateWordKopTable(
                headerConfig,
                dinasRelId,
                dinasSize,
                schoolRelId,
                schoolSize,
                ref drawingId));

            // 2. JUDUL RAPOR
            body.Append(CreateWordParagraph(
                "LAPORAN HASIL BELAJAR PESERTA DIDIK (RAPOR)",
                fontSizeHalfPoints: 24,
                bold: true,
                align: JustificationValues.Center,
                spaceBefore: 140,
                spaceAfter: 20));

            body.Append(CreateWordParagraph(
                $"Tahun Ajaran {period.AcademicYear} — Semester {period.Semester}",
                fontSizeHalfPoints: 19,
                bold: false,
                align: JustificationValues.Center,
                spaceBefore: 0,
                spaceAfter: 160));

            // 3. IDENTITAS PESERTA DIDIK
            body.Append(CreateWordIdentityTable(card, classroom, period, headerConfig));
            body.Append(CreateWordParagraph("", 12, false, JustificationValues.Left, 0, 80));

            // 4. TABEL NILAI MATA PELAJARAN
            body.Append(CreateWordGradesTable(card));

            // 5. RINGKASAN PERINGKAT & CATATAN WALI KELAS
            body.Append(CreateWordParagraph(
                $"Jumlah Nilai: {card.TotalScore:0.0}   |   Rata-Rata Nilai: {card.AverageScore:0.00}   |   Peringkat Kelas: {card.Rank} dari {card.TotalStudents} siswa",
                fontSizeHalfPoints: 19,
                bold: true,
                align: JustificationValues.Left,
                spaceBefore: 120,
                spaceAfter: 120));

            body.Append(CreateWordNotesBox());

            // 6. BLOK TANDA TANGAN (Orang Tua, Wali Kelas, Kepala Sekolah)
            body.Append(CreateWordParagraph("", 12, false, JustificationValues.Left, 0, 120));
            body.Append(CreateWordSignatureTable(profile, printDate));

            // Page break jika mencetak lebih dari 1 siswa
            if (index < cards.Count - 1)
            {
                body.Append(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
            }
        }

        mainPart.Document.Save();
    }

    private static Table CreateWordKopTable(
        SchoolHeaderConfig header,
        string? dinasRelId,
        (long Cx, long Cy) dinasSize,
        string? schoolRelId,
        (long Cx, long Cy) schoolSize,
        ref uint drawingId)
    {
        var table = new Table(new TableProperties(
            new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
            new TableBorders(
                new TopBorder { Val = BorderValues.None },
                new LeftBorder { Val = BorderValues.None },
                new RightBorder { Val = BorderValues.None },
                new InsideHorizontalBorder { Val = BorderValues.None },
                new InsideVerticalBorder { Val = BorderValues.None },
                new BottomBorder { Val = BorderValues.Double, Size = 12, Color = "000000" })));

        var tr = new TableRow();

        // Sel Kiri: Logo Dinas Pendidikan
        var leftCell = new TableCell(new TableCellProperties(
            new TableCellWidth { Width = "750", Type = TableWidthUnitValues.Pct },
            new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }));
        if (dinasRelId is not null)
        {
            leftCell.Append(new Paragraph(
                new ParagraphProperties(new Justification { Val = JustificationValues.Left }),
                new Run(CreateInlineDrawing(dinasRelId, dinasSize.Cx, dinasSize.Cy, drawingId++, "LogoDinas"))));
        }
        else
        {
            leftCell.Append(new Paragraph());
        }

        // Sel Tengah: Nama Dinas, Nama Sekolah, Alamat Sekolah
        var centerCell = new TableCell(new TableCellProperties(
            new TableCellWidth { Width = "3500", Type = TableWidthUnitValues.Pct },
            new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }));

        if (!string.IsNullOrWhiteSpace(header.DinasTitle))
        {
            centerCell.Append(CreateWordParagraph(
                header.DinasTitle.Trim().ToUpperInvariant(),
                fontSizeHalfPoints: 21,
                bold: true,
                align: JustificationValues.Center,
                spaceBefore: 0,
                spaceAfter: 20));
        }

        centerCell.Append(CreateWordParagraph(
            DisplayOrDefault(header.SchoolName, "NAMA SEKOLAH BELUM DIATUR").ToUpperInvariant(),
            fontSizeHalfPoints: 27,
            bold: true,
            align: JustificationValues.Center,
            spaceBefore: 0,
            spaceAfter: 20));

        if (!string.IsNullOrWhiteSpace(header.SchoolAddress))
        {
            centerCell.Append(CreateWordParagraph(
                header.SchoolAddress.Trim(),
                fontSizeHalfPoints: 18,
                bold: false,
                align: JustificationValues.Center,
                spaceBefore: 0,
                spaceAfter: 60));
        }

        // Sel Kanan: Logo Sekolah
        var rightCell = new TableCell(new TableCellProperties(
            new TableCellWidth { Width = "750", Type = TableWidthUnitValues.Pct },
            new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }));
        if (schoolRelId is not null)
        {
            rightCell.Append(new Paragraph(
                new ParagraphProperties(new Justification { Val = JustificationValues.Right }),
                new Run(CreateInlineDrawing(schoolRelId, schoolSize.Cx, schoolSize.Cy, drawingId++, "LogoSekolah"))));
        }
        else
        {
            rightCell.Append(new Paragraph());
        }

        tr.Append(leftCell, centerCell, rightCell);
        table.Append(tr);
        return table;
    }

    private static Table CreateWordIdentityTable(
        StudentReportCardData card,
        LookupItem classroom,
        AcademicPeriod period,
        SchoolHeaderConfig header)
    {
        var table = new Table(new TableProperties(
            new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
            new TableBorders(
                new TopBorder { Val = BorderValues.None },
                new BottomBorder { Val = BorderValues.None },
                new LeftBorder { Val = BorderValues.None },
                new RightBorder { Val = BorderValues.None },
                new InsideHorizontalBorder { Val = BorderValues.None },
                new InsideVerticalBorder { Val = BorderValues.None })));

        table.Append(CreateBorderlessRow(
            $"Nama Peserta Didik : {card.FullName}",
            $"Sekolah      : {DisplayOrDefault(header.SchoolName, "-")}",
            boldLeft: true));
        table.Append(CreateBorderlessRow(
            $"NIS / NISN         : {card.Nisn}",
            $"Tahun Ajaran : {period.AcademicYear}",
            boldLeft: false));
        table.Append(CreateBorderlessRow(
            $"Kelas              : {classroom.Name}",
            $"Semester     : {period.Semester}",
            boldLeft: false));

        return table;
    }

    private static Table CreateWordGradesTable(StudentReportCardData card)
    {
        var table = new Table(new TableProperties(
            new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
            new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 6, Color = "444444" },
                new BottomBorder { Val = BorderValues.Single, Size = 6, Color = "444444" },
                new LeftBorder { Val = BorderValues.Single, Size = 6, Color = "444444" },
                new RightBorder { Val = BorderValues.Single, Size = 6, Color = "444444" },
                new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = "888888" },
                new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = "888888" })));

        string[] headers = ["No", "Mata Pelajaran", "Harian", "Sum. Awal", "Sum. Akhir", "Nilai Akhir", "KKTP", "Pred.", "Capaian"];
        int[] widthsPct = [320, 1780, 420, 440, 440, 460, 340, 320, 480];

        var headerRow = new TableRow();
        for (int i = 0; i < headers.Length; i++)
        {
            var align = i == 1 ? JustificationValues.Left : JustificationValues.Center;
            headerRow.Append(CreateStyledCell(
                headers[i],
                widthsPct[i],
                bold: true,
                align: align,
                fillHex: "E5E7EB",
                textColorHex: "111827"));
        }
        table.Append(headerRow);

        foreach (var res in card.Results)
        {
            bool isBelow = res.FinalScore.HasValue && res.FinalScore.Value < res.PassingScore;
            string scoreColor = isBelow ? "B91C1C" : "111827";

            var row = new TableRow();
            row.Append(CreateStyledCell(res.No.ToString(), widthsPct[0], false, JustificationValues.Center));
            row.Append(CreateStyledCell(res.SubjectName, widthsPct[1], false, JustificationValues.Left));
            row.Append(CreateStyledCell(FormatScore(res.DailyAverage), widthsPct[2], false, JustificationValues.Center));
            row.Append(CreateStyledCell(FormatScore(res.EarlySummative), widthsPct[3], false, JustificationValues.Center));
            row.Append(CreateStyledCell(FormatScore(res.FinalSummative), widthsPct[4], false, JustificationValues.Center));
            row.Append(CreateStyledCell(FormatScore(res.FinalScore), widthsPct[5], true, JustificationValues.Center, textColorHex: scoreColor));
            row.Append(CreateStyledCell($"{res.PassingScore:0}", widthsPct[6], false, JustificationValues.Center));
            row.Append(CreateStyledCell(res.Predicate, widthsPct[7], true, JustificationValues.Center, textColorHex: scoreColor));
            row.Append(CreateStyledCell(res.Status, widthsPct[8], false, JustificationValues.Center, textColorHex: scoreColor));
            table.Append(row);
        }

        return table;
    }

    private static Table CreateWordNotesBox()
    {
        var table = new Table(new TableProperties(
            new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
            new TableBorders(
                new TopBorder { Val = BorderValues.Single, Size = 4, Color = "888888" },
                new BottomBorder { Val = BorderValues.Single, Size = 4, Color = "888888" },
                new LeftBorder { Val = BorderValues.Single, Size = 4, Color = "888888" },
                new RightBorder { Val = BorderValues.Single, Size = 4, Color = "888888" })));

        var cell = new TableCell(
            new TableCellProperties(
                new TableCellWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                new TableCellMargin(
                    new TopMargin { Width = "100", Type = TableWidthUnitValues.Dxa },
                    new BottomMargin { Width = "360", Type = TableWidthUnitValues.Dxa },
                    new LeftMargin { Width = "140", Type = TableWidthUnitValues.Dxa },
                    new RightMargin { Width = "140", Type = TableWidthUnitValues.Dxa })),
            CreateWordParagraph("Catatan Wali Kelas:", 18, bold: true, JustificationValues.Left, 0, 0));

        table.Append(new TableRow(cell));
        return table;
    }

    private static Table CreateWordSignatureTable(SchoolProfile profile, DateTime printDate)
    {
        var table = new Table(new TableProperties(
            new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
            new TableBorders(
                new TopBorder { Val = BorderValues.None },
                new BottomBorder { Val = BorderValues.None },
                new LeftBorder { Val = BorderValues.None },
                new RightBorder { Val = BorderValues.None },
                new InsideHorizontalBorder { Val = BorderValues.None },
                new InsideVerticalBorder { Val = BorderValues.None })));

        // Baris 1: Orang Tua (Kiri) & Wali Kelas (Kanan)
        var row1 = new TableRow();
        var leftCell = new TableCell(
            new TableCellProperties(new TableCellWidth { Width = "2500", Type = TableWidthUnitValues.Pct }),
            CreateWordParagraph("Mengetahui,", 19, false, JustificationValues.Left, 0, 10),
            CreateWordParagraph("Orang Tua / Wali Peserta Didik", 19, false, JustificationValues.Left, 0, 520),
            CreateWordParagraph("________________________", 19, false, JustificationValues.Left, 0, 0));

        var rightCell = new TableCell(
            new TableCellProperties(new TableCellWidth { Width = "2500", Type = TableWidthUnitValues.Pct }),
            CreateWordParagraph($"Dicetak pada {printDate.ToString("dd MMMM yyyy", IdCulture)}", 19, false, JustificationValues.Left, 0, 10),
            CreateWordParagraph("Wali Kelas / Guru", 19, false, JustificationValues.Left, 0, 520),
            CreateWordParagraph(DisplayOrDefault(profile.TeacherName, "________________________"), 19, true, JustificationValues.Left, 0, 10),
            CreateWordParagraph($"NIP. {DisplayOrDash(profile.TeacherNip)}", 18, false, JustificationValues.Left, 0, 0));

        row1.Append(leftCell, rightCell);
        table.Append(row1);

        // Baris 2: Kepala Sekolah di tengah bawah
        var row2 = new TableRow();
        var ksCell = new TableCell(
            new TableCellProperties(
                new TableCellWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                new GridSpan { Val = 2 }),
            CreateWordParagraph("Mengetahui,", 19, false, JustificationValues.Center, 180, 10),
            CreateWordParagraph("Kepala Sekolah", 19, false, JustificationValues.Center, 0, 520),
            CreateWordParagraph(DisplayOrDefault(profile.PrincipalName, "________________________"), 19, true, JustificationValues.Center, 0, 10),
            CreateWordParagraph($"NIP. {DisplayOrDash(profile.PrincipalNip)}", 18, false, JustificationValues.Center, 0, 0));

        row2.Append(ksCell);
        table.Append(row2);

        return table;
    }

    private static TableRow CreateBorderlessRow(string leftText, string rightText, bool boldLeft)
    {
        var row = new TableRow();
        row.Append(
            new TableCell(
                new TableCellProperties(new TableCellWidth { Width = "2700", Type = TableWidthUnitValues.Pct }),
                CreateWordParagraph(leftText, 19, boldLeft, JustificationValues.Left, 0, 30)),
            new TableCell(
                new TableCellProperties(new TableCellWidth { Width = "2300", Type = TableWidthUnitValues.Pct }),
                CreateWordParagraph(rightText, 19, false, JustificationValues.Left, 0, 30)));
        return row;
    }

    private static TableCell CreateStyledCell(
        string text,
        int widthPct,
        bool bold,
        JustificationValues align,
        string? fillHex = null,
        string textColorHex = "111827")
    {
        var props = new TableCellProperties(
            new TableCellWidth { Width = widthPct.ToString(), Type = TableWidthUnitValues.Pct },
            new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center },
            new TableCellMargin(
                new TopMargin { Width = "65", Type = TableWidthUnitValues.Dxa },
                new BottomMargin { Width = "65", Type = TableWidthUnitValues.Dxa },
                new LeftMargin { Width = "80", Type = TableWidthUnitValues.Dxa },
                new RightMargin { Width = "80", Type = TableWidthUnitValues.Dxa }));

        if (!string.IsNullOrWhiteSpace(fillHex))
        {
            props.Append(new Shading { Val = ShadingPatternValues.Clear, Color = "auto", Fill = fillHex });
        }

        return new TableCell(
            props,
            CreateWordParagraph(text, 18, bold, align, 0, 0, textColorHex));
    }

    private static Paragraph CreateWordParagraph(
        string text,
        int fontSizeHalfPoints,
        bool bold,
        JustificationValues align,
        int spaceBefore,
        int spaceAfter,
        string colorHex = "111827")
    {
        var runProps = new RunProperties(
            new RunFonts { Ascii = "Arial", HighAnsi = "Arial" },
            new FontSize { Val = fontSizeHalfPoints.ToString() },
            new WColor { Val = colorHex });

        if (bold)
        {
            runProps.Append(new Bold());
        }

        return new Paragraph(
            new ParagraphProperties(
                new Justification { Val = align },
                new SpacingBetweenLines
                {
                    Before = spaceBefore.ToString(),
                    After = spaceAfter.ToString()
                }),
            new Run(runProps, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
    }

    private static string? AddLogoImagePart(MainDocumentPart mainPart, string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return null;
        }

        string contentType = Path.GetExtension(imagePath).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".bmp" => "image/bmp",
            ".gif" => "image/gif",
            _ => "image/png"
        };

        var imagePart = mainPart.AddImagePart(contentType);
        using var stream = File.OpenRead(imagePath);
        imagePart.FeedData(stream);
        return mainPart.GetIdOfPart(imagePart);
    }

    private static (long Cx, long Cy) CalculateLogoEmus(string? imagePath, int maxPx)
    {
        const long emusPerPixel = 9525L;
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return (maxPx * emusPerPixel, maxPx * emusPerPixel);
        }

        try
        {
            using var fs = File.OpenRead(imagePath);
            using var img = Image.FromStream(fs);
            double ratio = Math.Min((double)maxPx / img.Width, (double)maxPx / img.Height);
            long cx = Math.Max(1L, (long)Math.Round(img.Width * ratio * emusPerPixel));
            long cy = Math.Max(1L, (long)Math.Round(img.Height * ratio * emusPerPixel));
            return (cx, cy);
        }
        catch
        {
            return (maxPx * emusPerPixel, maxPx * emusPerPixel);
        }
    }

    private static Drawing CreateInlineDrawing(
        string relationshipId,
        long widthEmus,
        long heightEmus,
        uint docPrId,
        string name)
    {
        return new Drawing(
            new DW.Inline(
                new DW.Extent { Cx = widthEmus, Cy = heightEmus },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = docPrId, Name = name },
                new DW.NonVisualGraphicFrameDrawingProperties(
                    new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(
                    new A.GraphicData(
                        new PIC.Picture(
                            new PIC.NonVisualPictureProperties(
                                new PIC.NonVisualDrawingProperties { Id = 0U, Name = name },
                                new PIC.NonVisualPictureDrawingProperties()),
                            new PIC.BlipFill(
                                new A.Blip { Embed = relationshipId },
                                new A.Stretch(new A.FillRectangle())),
                            new PIC.ShapeProperties(
                                new A.Transform2D(
                                    new A.Offset { X = 0L, Y = 0L },
                                    new A.Extents { Cx = widthEmus, Cy = heightEmus }),
                                new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }))
                    )
                    { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" })
            )
            {
                DistanceFromTop = 0U,
                DistanceFromBottom = 0U,
                DistanceFromLeft = 0U,
                DistanceFromRight = 0U
            });
    }
}