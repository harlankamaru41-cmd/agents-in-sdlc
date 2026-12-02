using System.Drawing;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using HK92.Desktop.Models;
using HK92.Desktop.Services.LessonExport;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace HK92.Desktop.Services;

public sealed class LessonPlanExportService
{
    public void ExportToDocx(string filePath, LessonPlanRecord plan, SchoolProfile? school = null)
    {
        using var document = WordprocessingDocument.Create(filePath, WordprocessingDocumentType.Document);
        var mainPart = document.AddMainDocumentPart();
        mainPart.Document = new Document();
        var body = mainPart.Document.AppendChild(new Body());

        var sectionProps = new SectionProperties(
            new PageSize { Width = 11906U, Height = 16838U }, // A4
            new PageMargin
            {
                Top = 960,
                Bottom = 1020,
                Left = 1247,
                Right = 1247,
                Header = 600,
                Footer = 600,
                Gutter = 0
            });

        // 1. KOP SEKOLAH & LOGO (Diambil dari pengaturan khusus Modul Ajar / Profil Sekolah)
        var headerSettings = LessonHeaderStorage.Load(school);
        body.AppendChild(CreateSchoolHeaderTable(mainPart, headerSettings, school));
        body.AppendChild(CreateParagraph(string.Empty, JustificationValues.Left, false, 11, 0, 100));

        var lines = plan.ContentMarkdown
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n');

        var hasApprovalSection = false;

        foreach (var rawLine in lines)
        {
            var trimmed = rawLine.Trim();

            if (IsApprovalHeading(trimmed))
            {
                hasApprovalSection = true;
                var cleanHeading = trimmed.Trim('#', '*', ' ');
                body.AppendChild(CreateParagraph(cleanHeading, JustificationValues.Left, true, 12, 220, 120));
                body.AppendChild(CreateSignatureTable(school));
                break;
            }

            if (trimmed.Length == 0)
            {
                body.AppendChild(CreateParagraph(string.Empty, JustificationValues.Left, false, 11, 0, 60));
                continue;
            }

            if (IsDividerLine(trimmed))
            {
                continue;
            }

            if (trimmed.StartsWith("MODUL AJAR", StringComparison.OrdinalIgnoreCase))
            {
                var cleanTitle = trimmed.Trim('#', '*', ' ');
                body.AppendChild(CreateParagraph(cleanTitle, JustificationValues.Center, true, 14, 40, 160));
                continue;
            }

            if (IsMajorSectionHeading(trimmed))
            {
                var cleanHeading = trimmed.Trim('#', '*', ' ');
                body.AppendChild(CreateParagraph(cleanHeading, JustificationValues.Left, true, 12, 180, 80));
                continue;
            }

            if (IsSubSectionHeading(trimmed))
            {
                var cleanSubHeading = trimmed.Trim('#', '*', ' ');
                body.AppendChild(CreateParagraph(cleanSubHeading, JustificationValues.Left, true, 11, 120, 40));
                continue;
            }

            var normalizedLine = trimmed.StartsWith("### ", StringComparison.Ordinal)
                ? trimmed[4..]
                : trimmed.StartsWith("## ", StringComparison.Ordinal)
                    ? trimmed[3..]
                    : trimmed.StartsWith("# ", StringComparison.Ordinal)
                        ? trimmed[2..]
                        : rawLine.TrimEnd();

            body.AppendChild(CreateFormattedParagraph(normalizedLine, 11, 0, 60));
        }

        if (!hasApprovalSection && school is not null)
        {
            body.AppendChild(CreateParagraph("IV. LEMBAR PENGESAHAN", JustificationValues.Left, true, 12, 220, 120));
            body.AppendChild(CreateSignatureTable(school));
        }

        body.AppendChild(sectionProps);
        mainPart.Document.Save();
    }

    private static Table CreateSchoolHeaderTable(
        MainDocumentPart mainPart,
        LessonHeaderSettings header,
        SchoolProfile? fallbackSchool)
    {
        var leftRelId = AddLogoImagePart(mainPart, header.LeftLogoPath);
        var rightRelId = AddLogoImagePart(mainPart, header.RightLogoPath);
        var leftSize = CalculateLogoEmus(header.LeftLogoPath, maxPx: 64);
        var rightSize = CalculateLogoEmus(header.RightLogoPath, maxPx: 64);

        var schoolName = Fallback(header.SchoolName, Fallback(fallbackSchool?.SchoolName, "NAMA SEKOLAH BELUM DIATUR"));
        var schoolAddress = Fallback(header.SchoolAddress, Fallback(fallbackSchool?.Address, string.Empty));

        var table = new Table(
            new TableProperties(
                new TableWidth { Width = "9412", Type = TableWidthUnitValues.Dxa },
                new TableBorders(
                    new TopBorder { Val = BorderValues.None },
                    new LeftBorder { Val = BorderValues.None },
                    new RightBorder { Val = BorderValues.None },
                    new InsideHorizontalBorder { Val = BorderValues.None },
                    new InsideVerticalBorder { Val = BorderValues.None },
                    new BottomBorder { Val = BorderValues.Double, Size = 12, Color = "000000" })),
            new TableGrid(
                new GridColumn { Width = "1300" },
                new GridColumn { Width = "6812" },
                new GridColumn { Width = "1300" }));

        var leftCell = new TableCell(new TableCellProperties(
            new TableCellWidth { Width = "1300", Type = TableWidthUnitValues.Dxa },
            new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }));
        if (leftRelId is not null)
        {
            leftCell.Append(new Paragraph(
                new ParagraphProperties(new Justification { Val = JustificationValues.Left }),
                new Run(CreateInlineDrawing(leftRelId, leftSize.Cx, leftSize.Cy, 1U, "LogoKiri"))));
        }
        else
        {
            leftCell.Append(new Paragraph());
        }

        var centerCell = new TableCell(new TableCellProperties(
            new TableCellWidth { Width = "6812", Type = TableWidthUnitValues.Dxa },
            new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }));

        if (!string.IsNullOrWhiteSpace(header.DinasTitle))
        {
            centerCell.Append(CreateKopParagraph(header.DinasTitle.Trim().ToUpperInvariant(), bold: true, fontSizePt: 11, spaceAfterTwips: 20));
        }

        centerCell.Append(CreateKopParagraph(schoolName.ToUpperInvariant(), bold: true, fontSizePt: 14, spaceAfterTwips: 20));

        if (!string.IsNullOrWhiteSpace(schoolAddress))
        {
            centerCell.Append(CreateKopParagraph(schoolAddress, bold: false, fontSizePt: 9, spaceAfterTwips: 80));
        }

        var rightCell = new TableCell(new TableCellProperties(
            new TableCellWidth { Width = "1300", Type = TableWidthUnitValues.Dxa },
            new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }));
        if (rightRelId is not null)
        {
            rightCell.Append(new Paragraph(
                new ParagraphProperties(new Justification { Val = JustificationValues.Right }),
                new Run(CreateInlineDrawing(rightRelId, rightSize.Cx, rightSize.Cy, 2U, "LogoKanan"))));
        }
        else
        {
            rightCell.Append(new Paragraph());
        }

        table.Append(new TableRow(leftCell, centerCell, rightCell));
        return table;
    }

    private static Paragraph CreateKopParagraph(string text, bool bold, int fontSizePt, int spaceAfterTwips)
    {
        var halfPoints = (fontSizePt * 2).ToString();
        var runProps = new RunProperties(
            new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Calibri" },
            new FontSize { Val = halfPoints },
            new FontSizeComplexScript { Val = halfPoints });
        if (bold)
        {
            runProps.Append(new Bold());
        }

        return new Paragraph(
            new ParagraphProperties(
                new Justification { Val = JustificationValues.Center },
                new SpacingBetweenLines { Before = "0", After = spaceAfterTwips.ToString() }),
            new Run(runProps, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
    }

    private static string? AddLogoImagePart(MainDocumentPart mainPart, string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            return null;
        }

        var contentType = Path.GetExtension(imagePath).ToLowerInvariant() switch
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
            var ratio = Math.Min((double)maxPx / img.Width, (double)maxPx / img.Height);
            var cx = Math.Max(1L, (long)Math.Round(img.Width * ratio * emusPerPixel));
            var cy = Math.Max(1L, (long)Math.Round(img.Height * ratio * emusPerPixel));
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

    private static Table CreateSignatureTable(SchoolProfile? school)
    {
        var schoolName = Fallback(school?.SchoolName, "[Nama Sekolah]");
        var principalName = Fallback(school?.PrincipalName, "[Nama Kepala Sekolah]");
        var principalNip = Fallback(school?.PrincipalNip, "-");
        var teacherName = Fallback(school?.TeacherName, "[Nama Guru]");
        var teacherNip = Fallback(school?.TeacherNip, "-");

        var table = new Table(
            new TableProperties(
                new TableWidth { Width = "9412", Type = TableWidthUnitValues.Dxa },
                new TableBorders(
                    new TopBorder { Val = BorderValues.None },
                    new BottomBorder { Val = BorderValues.None },
                    new LeftBorder { Val = BorderValues.None },
                    new RightBorder { Val = BorderValues.None },
                    new InsideHorizontalBorder { Val = BorderValues.None },
                    new InsideVerticalBorder { Val = BorderValues.None })),
            new TableGrid(
                new GridColumn { Width = "4706" },
                new GridColumn { Width = "4706" }));

        var leftCell = new TableCell(
            new TableCellProperties(new TableCellWidth { Width = "4706", Type = TableWidthUnitValues.Dxa }),
            CreateParagraph("Mengetahui,", JustificationValues.Left, false, 11, 0, 20),
            CreateParagraph($"Kepala {schoolName}", JustificationValues.Left, false, 11, 0, 760),
            CreateSignatureNameParagraph(principalName),
            CreateParagraph($"NIP. {principalNip}", JustificationValues.Left, false, 11, 0, 0));

        var rightCell = new TableCell(
            new TableCellProperties(new TableCellWidth { Width = "4706", Type = TableWidthUnitValues.Dxa }),
            CreateParagraph("......................., ....................... 20....", JustificationValues.Left, false, 11, 0, 20),
            CreateParagraph("Guru Kelas / Mata Pelajaran", JustificationValues.Left, false, 11, 0, 760),
            CreateSignatureNameParagraph(teacherName),
            CreateParagraph($"NIP. {teacherNip}", JustificationValues.Left, false, 11, 0, 0));

        var row = new TableRow(
            new TableRowProperties(new CantSplit()),
            leftCell,
            rightCell);

        table.AppendChild(row);
        return table;
    }

    private static Paragraph CreateSignatureNameParagraph(string name)
    {
        var paragraph = new Paragraph(
            new ParagraphProperties(
                new Justification { Val = JustificationValues.Left },
                new SpacingBetweenLines
                {
                    Before = "0",
                    After = "20",
                    Line = "240",
                    LineRule = LineSpacingRuleValues.Auto
                }));

        var properties = new RunProperties(
            new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Calibri" },
            new FontSize { Val = "22" },
            new FontSizeComplexScript { Val = "22" },
            new Bold(),
            new Underline { Val = UnderlineValues.Single });

        paragraph.AppendChild(new Run(properties, new Text(name) { Space = SpaceProcessingModeValues.Preserve }));
        return paragraph;
    }

    private static bool IsApprovalHeading(string line)
    {
        var clean = line.Trim('#', '*', ' ');
        return clean.Contains("LEMBAR PENGESAHAN", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDividerLine(string line) =>
        line.Length >= 4 && line.All(ch => ch is '=' or '-' or '_');

    private static bool IsMajorSectionHeading(string line)
    {
        var clean = line.Trim('#', '*', ' ');
        return clean.StartsWith("I. ", StringComparison.Ordinal)
            || clean.StartsWith("II. ", StringComparison.Ordinal)
            || clean.StartsWith("III. ", StringComparison.Ordinal)
            || clean.StartsWith("IV. ", StringComparison.Ordinal)
            || clean.StartsWith("V. ", StringComparison.Ordinal);
    }

    private static bool IsSubSectionHeading(string line)
    {
        var clean = line.Trim('#', '*', ' ');
        return clean.Length >= 4
            && char.IsUpper(clean[0])
            && clean[1] == '.'
            && clean[2] == ' ';
    }

    private static Paragraph CreateParagraph(
        string text,
        JustificationValues alignment,
        bool bold,
        int fontSizePt,
        int spaceBeforeTwips,
        int spaceAfterTwips)
    {
        var paragraph = new Paragraph(
            new ParagraphProperties(
                new Justification { Val = alignment },
                new SpacingBetweenLines
                {
                    Before = spaceBeforeTwips.ToString(),
                    After = spaceAfterTwips.ToString(),
                    Line = "276",
                    LineRule = LineSpacingRuleValues.Auto
                }));

        if (text.Length > 0)
        {
            paragraph.AppendChild(CreateRun(text, bold, fontSizePt));
        }

        return paragraph;
    }

    private static Paragraph CreateFormattedParagraph(
        string text,
        int fontSizePt,
        int spaceBeforeTwips,
        int spaceAfterTwips)
    {
        var paragraph = new Paragraph(
            new ParagraphProperties(
                new Justification { Val = JustificationValues.Left },
                new SpacingBetweenLines
                {
                    Before = spaceBeforeTwips.ToString(),
                    After = spaceAfterTwips.ToString(),
                    Line = "276",
                    LineRule = LineSpacingRuleValues.Auto
                }));

        var segments = text.Split("**", StringSplitOptions.None);
        for (var i = 0; i < segments.Length; i++)
        {
            if (segments[i].Length == 0)
            {
                continue;
            }

            var isBold = i % 2 == 1;
            paragraph.AppendChild(CreateRun(segments[i], isBold, fontSizePt));
        }

        return paragraph;
    }

    private static Run CreateRun(string text, bool bold, int fontSizePt)
    {
        var halfPoints = (fontSizePt * 2).ToString();
        var properties = new RunProperties(
            new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Calibri" },
            new FontSize { Val = halfPoints },
            new FontSizeComplexScript { Val = halfPoints });

        if (bold)
        {
            properties.Append(new Bold());
        }

        return new Run(properties, new Text(text) { Space = SpaceProcessingModeValues.Preserve });
    }

    private static string Fallback(string? value, string defaultValue) =>
        string.IsNullOrWhiteSpace(value) ? defaultValue : value.Trim();
}