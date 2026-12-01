using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using HK92.Desktop.Models;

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
                Top = 1134,
                Bottom = 1134,
                Left = 1417,
                Right = 1417,
                Header = 708,
                Footer = 708,
                Gutter = 0
            });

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
                body.AppendChild(CreateParagraph(cleanTitle, JustificationValues.Center, true, 14, 0, 160));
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

    private static Table CreateSignatureTable(SchoolProfile? school)
    {
        var schoolName = Fallback(school?.SchoolName, "[Nama Sekolah]");
        var principalName = Fallback(school?.PrincipalName, "[Nama Kepala Sekolah]");
        var principalNip = Fallback(school?.PrincipalNip, "-");
        var teacherName = Fallback(school?.TeacherName, "[Nama Guru]");
        var teacherNip = Fallback(school?.TeacherNip, "-");

        var table = new Table(
            new TableProperties(
                new TableWidth { Width = "9072", Type = TableWidthUnitValues.Dxa },
                new TableBorders(
                    new TopBorder { Val = BorderValues.None },
                    new BottomBorder { Val = BorderValues.None },
                    new LeftBorder { Val = BorderValues.None },
                    new RightBorder { Val = BorderValues.None },
                    new InsideHorizontalBorder { Val = BorderValues.None },
                    new InsideVerticalBorder { Val = BorderValues.None })),
            new TableGrid(
                new GridColumn { Width = "4536" },
                new GridColumn { Width = "4536" }));

        var leftCell = new TableCell(
            new TableCellProperties(new TableCellWidth { Width = "4536", Type = TableWidthUnitValues.Dxa }),
            CreateParagraph("Mengetahui,", JustificationValues.Left, false, 11, 0, 20),
            CreateParagraph($"Kepala {schoolName}", JustificationValues.Left, false, 11, 0, 760),
            CreateSignatureNameParagraph(principalName),
            CreateParagraph($"NIP. {principalNip}", JustificationValues.Left, false, 11, 0, 0));

        var rightCell = new TableCell(
            new TableCellProperties(new TableCellWidth { Width = "4536", Type = TableWidthUnitValues.Dxa }),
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
            properties.AppendChild(new Bold());
        }

        return new Run(properties, new Text(text) { Space = SpaceProcessingModeValues.Preserve });
    }

    private static string Fallback(string? value, string defaultValue) =>
        string.IsNullOrWhiteSpace(value) ? defaultValue : value.Trim();
}