using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace HK92.Desktop.Services
{
    internal static class P5WordHelper
    {
        public static Paragraph CreateParagraph(string text, bool bold, JustificationValues align, int fontSizeHalfPoints)
        {
            var runProps = new RunProperties(
                new RunFonts { Ascii = "Times New Roman", HighAnsi = "Times New Roman" },
                new FontSize { Val = fontSizeHalfPoints.ToString(CultureInfo.InvariantCulture) }
            );
            if (bold) runProps.Append(new Bold());

            var pProps = new ParagraphProperties(new Justification { Val = align });
            return new Paragraph(pProps, new Run(runProps, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
        }

        public static TableCell CreateCell(string text, bool bold, string widthPct, JustificationValues? align = null)
        {
            var cell = new TableCell(new TableCellProperties(new TableCellWidth { Width = widthPct, Type = TableWidthUnitValues.Pct }));
            foreach (var line in text.Split('\n'))
            {
                cell.Append(CreateParagraph(line, bold, align ?? JustificationValues.Left, 22));
            }
            return cell;
        }

        public static Paragraph CreateImageParagraph(MainDocumentPart mainPart, string filePath, uint docPrId)
        {
            var ext = System.IO.Path.GetExtension(filePath).ToLowerInvariant();
            var partType = ext == ".png" ? ImagePartType.Png : ImagePartType.Jpeg;
            var imagePart = mainPart.AddImagePart(partType);
            using (var stream = System.IO.File.OpenRead(filePath))
            {
                imagePart.FeedData(stream);
            }

            var relId = mainPart.GetIdOfPart(imagePart);
            const long w = 4200000L;
            const long h = 2800000L;

            var pic = new PIC.Picture(
                new PIC.NonVisualPictureProperties(
                    new PIC.NonVisualDrawingProperties { Id = 0U, Name = "FotoP5" },
                    new PIC.NonVisualPictureDrawingProperties()),
                new PIC.BlipFill(new A.Blip { Embed = relId }, new A.Stretch(new A.FillRectangle())),
                new PIC.ShapeProperties(
                    new A.Transform2D(new A.Offset { X = 0L, Y = 0L }, new A.Extents { Cx = w, Cy = h }),
                    new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }));

            var graphicData = new A.GraphicData(pic) { Uri = "http://openxmlformats.org" };
            var inline = new DW.Inline(
                new DW.Extent { Cx = w, Cy = h },
                new DW.EffectExtent(),
                new DW.DocProperties { Id = docPrId, Name = "FotoP5" },
                new DW.NonVisualGraphicFrameDrawingProperties(new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(graphicData));

            return new Paragraph(
                new ParagraphProperties(new Justification { Val = JustificationValues.Center }),
                new Run(new Drawing(inline)));
        }
    }
}
