using System.Globalization;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using HK92.Desktop.Models;

namespace HK92.Desktop.Services
{
    public sealed class P5ReportExportService
    {
        public void ExportToWord(P5ProjectReportRequest req, string outputPath)
        {
            using var doc = WordprocessingDocument.Create(outputPath, WordprocessingDocumentType.Document);
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document();
            var body = mainPart.Document.AppendChild(new Body());

            var school = string.IsNullOrWhiteSpace(req.SchoolName) ? "SEKOLAH DASAR" : req.SchoolName.ToUpperInvariant();
            body.Append(P5WordHelper.CreateParagraph("LAPORAN KEGIATAN PROJEK PENGUATAN PROFIL PELAJAR PANCASILA (P5)", true, JustificationValues.Center, 28));
            body.Append(P5WordHelper.CreateParagraph(school, true, JustificationValues.Center, 24));
            body.Append(P5WordHelper.CreateParagraph($"Tahun Pelajaran {req.AcademicYear} | Semester {req.Semester}", false, JustificationValues.Center, 22));
            body.Append(P5WordHelper.CreateParagraph(string.Empty, false, JustificationValues.Left, 22));

            body.Append(P5WordHelper.CreateParagraph("I. IDENTITAS PROJEK", true, JustificationValues.Left, 24));
            body.Append(CreateInfoTable(req));
            body.Append(P5WordHelper.CreateParagraph(string.Empty, false, JustificationValues.Left, 22));

            body.Append(P5WordHelper.CreateParagraph("II. DESKRIPSI & PELAKSANAAN KEGIATAN", true, JustificationValues.Left, 24));
            foreach (var line in (req.ActivityNarrative ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
                body.Append(P5WordHelper.CreateParagraph(line, false, JustificationValues.Both, 22));
            body.Append(P5WordHelper.CreateParagraph(string.Empty, false, JustificationValues.Left, 22));

            body.Append(P5WordHelper.CreateParagraph("III. REFLEKSI & TINDAK LANJUT", true, JustificationValues.Left, 24));
            var refl = string.IsNullOrWhiteSpace(req.ReflectionNotes) ? "Kegiatan berjalan baik dan peserta didik antusias." : req.ReflectionNotes;
            foreach (var line in refl.Replace("\r\n", "\n").Split('\n'))
                body.Append(P5WordHelper.CreateParagraph(line, false, JustificationValues.Both, 22));
            body.Append(P5WordHelper.CreateParagraph(string.Empty, false, JustificationValues.Left, 22));

            body.Append(P5WordHelper.CreateParagraph("IV. DOKUMENTASI KEGIATAN", true, JustificationValues.Left, 24));
            AppendPhotos(mainPart, body, req);
            body.Append(P5WordHelper.CreateParagraph(string.Empty, false, JustificationValues.Left, 22));

            body.Append(P5WordHelper.CreateParagraph("V. LEMBAR PENGESAHAN", true, JustificationValues.Left, 24));
            body.Append(CreateSignatureTable(req));
            mainPart.Document.Save();
        }

        private static Table CreateInfoTable(P5ProjectReportRequest req)
        {
            var table = new Table(new TableProperties(
                new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 4 }, new BottomBorder { Val = BorderValues.Single, Size = 4 },
                    new LeftBorder { Val = BorderValues.Single, Size = 4 }, new RightBorder { Val = BorderValues.Single, Size = 4 },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 }, new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 })));

            var rows = new[] { ("Fase / Kelas", $"{req.Phase} / {req.ClassName}"), ("Tema Projek P5", req.Theme), ("Judul Projek", req.ProjectTitle), ("Dimensi P5", req.Dimensions), ("Guru Kelas", req.TeacherName) };
            foreach (var (k, v) in rows)
                table.Append(new TableRow(P5WordHelper.CreateCell(k, true, "1800"), P5WordHelper.CreateCell(v, false, "3200")));
            return table;
        }

        private static Table CreateSignatureTable(P5ProjectReportRequest req)
        {
            var dateStr = req.ReportDate.ToString("dd MMMM yyyy", new CultureInfo("id-ID"));
            var table = new Table(new TableProperties(new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct }));
            table.Append(new TableRow(P5WordHelper.CreateCell("Mengetahui,\nKepala Sekolah", false, "2500", JustificationValues.Center), P5WordHelper.CreateCell($"Makassar, {dateStr}\nGuru Kelas / Fasilitator", false, "2500", JustificationValues.Center)));
            table.Append(new TableRow(P5WordHelper.CreateCell("\n\n\n", false, "2500", JustificationValues.Center), P5WordHelper.CreateCell("\n\n\n", false, "2500", JustificationValues.Center)));
            table.Append(new TableRow(P5WordHelper.CreateCell($"{req.PrincipalName}\nNIP. {req.PrincipalNip}", true, "2500", JustificationValues.Center), P5WordHelper.CreateCell($"{req.TeacherName}\nNIP. {req.TeacherNip}", true, "2500", JustificationValues.Center)));
            return table;
        }

        private static void AppendPhotos(MainDocumentPart mainPart, Body body, P5ProjectReportRequest req)
        {
            var valid = req.Photos.Where(p => !string.IsNullOrWhiteSpace(p.FilePath) && File.Exists(p.FilePath)).ToList();
            if (valid.Count == 0) { body.Append(P5WordHelper.CreateParagraph("(Belum ada foto dokumentasi dilampirkan)", false, JustificationValues.Left, 22)); return; }
            uint id = 1;
            foreach (var p in valid)
            {
                body.Append(P5WordHelper.CreateImageParagraph(mainPart, p.FilePath, id++));
                if (!string.IsNullOrWhiteSpace(p.Caption)) body.Append(P5WordHelper.CreateParagraph($"Gambar {id - 1}: {p.Caption}", false, JustificationValues.Center, 20));
            }
        }
    }
}
