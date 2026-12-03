using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using HK92.Desktop.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

using QColor = QuestPDF.Infrastructure.Color;
using QDocument = QuestPDF.Fluent.Document;
using WDocument = DocumentFormat.OpenXml.Wordprocessing.Document;
using WParagraph = DocumentFormat.OpenXml.Wordprocessing.Paragraph;
using WRun = DocumentFormat.OpenXml.Wordprocessing.Run;
using WTable = DocumentFormat.OpenXml.Wordprocessing.Table;
using WTableCell = DocumentFormat.OpenXml.Wordprocessing.TableCell;
using WTableRow = DocumentFormat.OpenXml.Wordprocessing.TableRow;

namespace HK92.Desktop.Services.LessonExport
{
    public class OfficialReportExportService
    {
        private const string BorderHex = "4A4A4A";
        private const string HeaderFillHex = "F2F2F2";

        public void ExportToPdf(string filePath, IReadOnlyList<OfficialStudentReportPackage> packages)
        {
            if (packages == null || packages.Count == 0)
                throw new InvalidOperationException("Tidak ada data siswa yang dapat diekspor ke PDF.");

            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.UseSystemFonts = true;

            QDocument.Create(container =>
            {
                foreach (var pkg in packages)
                {
                    string kelasLabel = FormatClassroomLabel(pkg.Metadata.ClassroomName);
                    string footerLeft = $"{kelasLabel.ToUpperInvariant()}  |  {pkg.StudentName.ToUpperInvariant()}  |  {pkg.Nis}";

                    // =========================================================
                    // HALAMAN 1: IDENTITAS + NILAI MAPEL + KOKURIKULER + EKSKUL + KETIDAKHADIRAN
                    // =========================================================
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.MarginTop(26);
                        page.MarginBottom(24);
                        page.MarginLeft(34);
                        page.MarginRight(34);
                        page.PageColor(Colors.White);
                        page.DefaultTextStyle(x => x.FontFamily("Lato").FontSize(9.5f).FontColor(Colors.Black));

                        page.Content().Column(col =>
                        {
                            col.Item().AlignCenter().PaddingBottom(10)
                                .Text("LAPORAN HASIL BELAJAR")
                                .FontSize(12.5f).Bold();

                            col.Item().PaddingBottom(10).Element(c => ComposePdfIdentityBlock(c, pkg, kelasLabel));

                            // Tabel Nilai Akademik (Wajib & Pilihan)
                            col.Item().PaddingBottom(8).Table(table =>
                            {
                                table.ColumnsDefinition(cols =>
                                {
                                    cols.ConstantColumn(28);
                                    cols.ConstantColumn(155);
                                    cols.ConstantColumn(60);
                                    cols.RelativeColumn();
                                });

                                void HeaderCell(IContainer c, string text) =>
                                    c.Border(0.75f).BorderColor(BorderHex).Background(HeaderFillHex)
                                     .PaddingVertical(5).PaddingHorizontal(5).AlignCenter().AlignMiddle()
                                     .Text(text).Bold().FontSize(9.5f);

                                table.Header(header =>
                                {
                                    HeaderCell(header.Cell(), "No");
                                    HeaderCell(header.Cell(), "Mata Pelajaran");
                                    HeaderCell(header.Cell(), "Nilai Akhir");
                                    HeaderCell(header.Cell(), "Capaian Kompetensi");
                                });

                                // Sub-header Mata Pelajaran Wajib
                                table.Cell().ColumnSpan(4).Border(0.75f).BorderColor(BorderHex).Background("#FAFAFA")
                                    .PaddingVertical(4).PaddingHorizontal(6)
                                    .Text("Mata Pelajaran Wajib").Bold().FontSize(9.5f);

                                if (pkg.MandatorySubjects.Count == 0)
                                {
                                    AddPdfSubjectRow(table, 1, "-", null, "-");
                                }
                                else
                                {
                                    int noWajib = 1;
                                    foreach (var subj in pkg.MandatorySubjects)
                                    {
                                        AddPdfSubjectRow(table, noWajib++, subj.SubjectName, subj.FinalScore, subj.CompetencyDescription);
                                    }
                                }

                                // Sub-header Mata Pelajaran Pilihan (tampil jika ada)
                                if (pkg.ElectiveSubjects.Count > 0)
                                {
                                    table.Cell().ColumnSpan(4).Border(0.75f).BorderColor(BorderHex).Background("#FAFAFA")
                                        .PaddingVertical(4).PaddingHorizontal(6)
                                        .Text("Mata Pelajaran Pilihan").Bold().FontSize(9.5f);

                                    int noPilihan = 1;
                                    foreach (var subj in pkg.ElectiveSubjects)
                                    {
                                        AddPdfSubjectRow(table, noPilihan++, subj.SubjectName, subj.FinalScore, subj.CompetencyDescription);
                                    }
                                }
                            });

                            // Tabel Kokurikuler
                            col.Item().PaddingBottom(8).Table(table =>
                            {
                                table.ColumnsDefinition(cols => cols.RelativeColumn());
                                table.Cell().Border(0.75f).BorderColor(BorderHex).Background(HeaderFillHex)
                                    .PaddingVertical(4).PaddingHorizontal(6)
                                    .Text("Kokurikuler").Bold().FontSize(9.5f);

                                table.Cell().Border(0.75f).BorderColor(BorderHex).MinHeight(42)
                                    .PaddingVertical(5).PaddingHorizontal(6)
                                    .Text(string.IsNullOrWhiteSpace(pkg.CoCurricularNote) ? "-" : pkg.CoCurricularNote)
                                    .FontSize(9f).LineHeight(1.25f);
                            });

                            // Tabel Ekstrakurikuler (2 baris sesuai contoh)
                            col.Item().PaddingBottom(8).Table(table =>
                            {
                                table.ColumnsDefinition(cols =>
                                {
                                    cols.ConstantColumn(28);
                                    cols.ConstantColumn(185);
                                    cols.RelativeColumn();
                                });

                                table.Cell().Border(0.75f).BorderColor(BorderHex).Background(HeaderFillHex)
                                    .PaddingVertical(4).AlignCenter().Text("No").Bold();
                                table.Cell().Border(0.75f).BorderColor(BorderHex).Background(HeaderFillHex)
                                    .PaddingVertical(4).PaddingHorizontal(6).Text("Ekstrakurikuler").Bold();
                                table.Cell().Border(0.75f).BorderColor(BorderHex).Background(HeaderFillHex)
                                    .PaddingVertical(4).PaddingHorizontal(6).Text("Keterangan").Bold();

                                var eksList = pkg.Extracurriculars.Count > 0
                                    ? pkg.Extracurriculars
                                    : new List<OfficialReportExtracurricularLine>
                                    {
                                        new() { No = 1 },
                                        new() { No = 2 }
                                    };

                                int idx = 1;
                                foreach (var ex in eksList)
                                {
                                    table.Cell().Border(0.75f).BorderColor(BorderHex).PaddingVertical(4).AlignCenter().Text(idx.ToString());
                                    table.Cell().Border(0.75f).BorderColor(BorderHex).PaddingVertical(4).PaddingHorizontal(6).Text(ex.ActivityName ?? "");
                                    table.Cell().Border(0.75f).BorderColor(BorderHex).PaddingVertical(4).PaddingHorizontal(6).Text(ex.Description ?? "");
                                    idx++;
                                }
                            });

                            // Tabel Ketidakhadiran (lebar setengah halaman di kiri)
                            col.Item().Width(245).Table(table =>
                            {
                                table.ColumnsDefinition(cols =>
                                {
                                    cols.ConstantColumn(125);
                                    cols.RelativeColumn();
                                });

                                table.Cell().ColumnSpan(2).Border(0.75f).BorderColor(BorderHex).Background(HeaderFillHex)
                                    .PaddingVertical(4).PaddingHorizontal(6)
                                    .Text("Ketidakhadiran").Bold();

                                AddPdfAttendanceRow(table, "Sakit", pkg.SickDays);
                                AddPdfAttendanceRow(table, "Izin", pkg.PermissionDays);
                                AddPdfAttendanceRow(table, "Tanpa Keterangan", pkg.AbsentDays);
                            });
                        });

                        page.Footer().PaddingTop(4).Row(row =>
                        {
                            row.RelativeItem().Text(footerLeft).FontSize(8.5f);
                            row.ConstantItem(90).AlignRight().Text("Halaman : 1").FontSize(8.5f);
                        });
                    });

                    // =========================================================
                    // HALAMAN 2: IDENTITAS + CATATAN WALI KELAS + TANGGAPAN ORANG TUA + TTD RATA TENGAH
                    // =========================================================
                    container.Page(page =>
                    {
                        page.Size(PageSizes.A4);
                        page.MarginTop(26);
                        page.MarginBottom(24);
                        page.MarginLeft(34);
                        page.MarginRight(34);
                        page.PageColor(Colors.White);
                        page.DefaultTextStyle(x => x.FontFamily("Lato").FontSize(9.5f).FontColor(Colors.Black));

                        page.Content().Column(col =>
                        {
                            col.Item().PaddingBottom(14).Element(c => ComposePdfIdentityBlock(c, pkg, kelasLabel));

                            // Kotak Catatan Wali Kelas
                            col.Item().PaddingBottom(12).Table(table =>
                            {
                                table.ColumnsDefinition(cols => cols.RelativeColumn());
                                table.Cell().Border(0.75f).BorderColor(BorderHex).Background(HeaderFillHex)
                                    .PaddingVertical(5).PaddingHorizontal(6)
                                    .Text("Catatan Wali Kelas").Bold();

                                table.Cell().Border(0.75f).BorderColor(BorderHex).MinHeight(64)
                                    .PaddingVertical(6).PaddingHorizontal(8)
                                    .Text(string.IsNullOrWhiteSpace(pkg.HomeroomNote) ? "-" : pkg.HomeroomNote)
                                    .FontSize(9.5f).LineHeight(1.3f);
                            });

                            // Kotak Tanggapan Orang Tua/Wali Murid
                            col.Item().PaddingBottom(26).Table(table =>
                            {
                                table.ColumnsDefinition(cols => cols.RelativeColumn());
                                table.Cell().Border(0.75f).BorderColor(BorderHex).Background(HeaderFillHex)
                                    .PaddingVertical(5).PaddingHorizontal(6)
                                    .Text("Tanggapan Orang Tua/Wali Murid").Bold();

                                table.Cell().Border(0.75f).BorderColor(BorderHex).MinHeight(68)
                                    .Padding(6).Text("");
                            });

                            // Tanda Tangan Baris 1: Kiri = Orang Tua Murid (rata tengah), Kanan = Tempat/Tanggal & Wali Kelas (rata tengah)
                            col.Item().PaddingBottom(24).Row(row =>
                            {
                                row.RelativeItem().Column(leftSig =>
                                {
                                    leftSig.Item().AlignCenter().Text(" ").FontSize(9.5f);
                                    leftSig.Item().AlignCenter().Text("Orang Tua Murid").FontSize(9.5f);
                                    leftSig.Item().Height(54);
                                    leftSig.Item().AlignCenter().Text("..........................................").FontSize(9.5f);
                                });

                                row.ConstantItem(30);

                                row.RelativeItem().Column(rightSig =>
                                {
                                    rightSig.Item().AlignCenter().Text(pkg.Metadata.IssuePlaceAndDate).FontSize(9.5f);
                                    rightSig.Item().AlignCenter().Text("Wali Kelas").FontSize(9.5f);
                                    rightSig.Item().Height(54);
                                    rightSig.Item().AlignCenter().Text(pkg.Metadata.HomeroomTeacherName).Bold().Underline().FontSize(9.5f);
                                    rightSig.Item().AlignCenter().Text(FormatNipLine(pkg.Metadata.HomeroomTeacherNip)).FontSize(9f);
                                });
                            });

                            // Tanda Tangan Baris 2 (Tengah Halaman & Rata Tengah): Kepala Sekolah
                            col.Item().AlignCenter().Width(260).Column(centerSig =>
                            {
                                centerSig.Item().AlignCenter().Text("Mengetahui,").FontSize(9.5f);
                                centerSig.Item().AlignCenter().Text("Kepala Sekolah").FontSize(9.5f);
                                centerSig.Item().Height(54);
                                centerSig.Item().AlignCenter().Text(pkg.Metadata.PrincipalName).Bold().Underline().FontSize(9.5f);
                                centerSig.Item().AlignCenter().Text(FormatNipLine(pkg.Metadata.PrincipalNip)).FontSize(9f);
                            });
                        });

                        page.Footer().PaddingTop(4).Row(row =>
                        {
                            row.RelativeItem().Text(footerLeft).FontSize(8.5f);
                            row.ConstantItem(90).AlignRight().Text("Halaman : 2").FontSize(8.5f);
                        });
                    });
                }
            }).GeneratePdf(filePath);
        }

        private static void ComposePdfIdentityBlock(IContainer container, OfficialStudentReportPackage pkg, string kelasLabel)
        {
            container.Row(row =>
            {
                row.RelativeItem(1.35f).Table(left =>
                {
                    left.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(74);
                        c.ConstantColumn(10);
                        c.RelativeColumn();
                    });

                    AddPdfMetaLine(left, "Nama Murid", pkg.StudentName.ToUpperInvariant(), boldValue: true);
                    AddPdfMetaLine(left, "NIS/NISN", $"{pkg.Nis}/{pkg.Nisn}".Trim('/'));
                    AddPdfMetaLine(left, "Sekolah", pkg.Metadata.SchoolName.ToUpperInvariant());
                    AddPdfMetaLine(left, "Alamat", pkg.Metadata.SchoolAddress.ToUpperInvariant());
                });

                row.ConstantItem(14);

                row.RelativeItem(0.95f).Table(right =>
                {
                    right.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(84);
                        c.ConstantColumn(10);
                        c.RelativeColumn();
                    });

                    AddPdfMetaLine(right, "Kelas", kelasLabel.ToUpperInvariant());
                    AddPdfMetaLine(right, "Fase", pkg.Metadata.Phase.ToUpperInvariant());
                    AddPdfMetaLine(right, "Semester", pkg.Metadata.SemesterNumber);
                    AddPdfMetaLine(right, "Tahun Ajaran", pkg.Metadata.AcademicYear);
                });
            });
        }

        private static void AddPdfMetaLine(TableDescriptor table, string label, string value, bool boldValue = false)
        {
            table.Cell().PaddingVertical(1.5f).Text(label).FontSize(9.5f);
            table.Cell().PaddingVertical(1.5f).Text(":").FontSize(9.5f);
            var valText = table.Cell().PaddingVertical(1.5f).Text(value ?? "-").FontSize(9.5f);
            if (boldValue) valText.Bold();
        }

        private static void AddPdfSubjectRow(TableDescriptor table, int no, string subjectName, decimal? score, string description)
        {
            string scoreStr = score.HasValue
                ? score.Value.ToString("0.##", CultureInfo.InvariantCulture)
                : "-";

            table.Cell().Border(0.75f).BorderColor(BorderHex)
                .PaddingVertical(5).PaddingHorizontal(4).AlignCenter().AlignMiddle()
                .Text(no.ToString()).FontSize(9.5f);

            table.Cell().Border(0.75f).BorderColor(BorderHex)
                .PaddingVertical(5).PaddingHorizontal(6).AlignMiddle()
                .Text(subjectName).FontSize(9.5f);

            table.Cell().Border(0.75f).BorderColor(BorderHex)
                .PaddingVertical(5).PaddingHorizontal(4).AlignCenter().AlignMiddle()
                .Text(scoreStr).Bold().FontSize(9.5f);

            table.Cell().Border(0.75f).BorderColor(BorderHex)
                .PaddingVertical(5).PaddingHorizontal(6).AlignMiddle()
                .Text(string.IsNullOrWhiteSpace(description) ? "-" : description)
                .FontSize(9f).LineHeight(1.22f);
        }

        private static void AddPdfAttendanceRow(TableDescriptor table, string label, int? days)
        {
            string val = days.HasValue && days.Value > 0 ? $": {days.Value} hari" : ":  hari";
            table.Cell().Border(0.75f).BorderColor(BorderHex).PaddingVertical(3.5f).PaddingHorizontal(6).Text(label);
            table.Cell().Border(0.75f).BorderColor(BorderHex).PaddingVertical(3.5f).PaddingHorizontal(6).Text(val);
        }

        // =====================================================================
        // EKSPOR WORD (.DOCX) — STRUKTUR 2 HALAMAN IDENTIK DENGAN PDF
        // =====================================================================

        public void ExportToWord(string filePath, IReadOnlyList<OfficialStudentReportPackage> packages)
        {
            if (packages == null || packages.Count == 0)
                throw new InvalidOperationException("Tidak ada data siswa yang dapat diekspor ke Word.");

            using var wordDoc = WordprocessingDocument.Create(filePath, WordprocessingDocumentType.Document);
            var mainPart = wordDoc.AddMainDocumentPart();
            mainPart.Document = new WDocument(new Body());
            var body = mainPart.Document.Body!;

            var secProps = new SectionProperties(
                new DocumentFormat.OpenXml.Wordprocessing.PageSize { Width = 11906, Height = 16838 }, // A4
                new PageMargin { Top = 720, Bottom = 720, Left = 860, Right = 860 }
            );

            for (int i = 0; i < packages.Count; i++)
            {
                var pkg = packages[i];
                string kelasLabel = FormatClassroomLabel(pkg.Metadata.ClassroomName);
                string footerLeft = $"{kelasLabel.ToUpperInvariant()}  |  {pkg.StudentName.ToUpperInvariant()}  |  {pkg.Nis}";

                // --- HALAMAN 1 ---
                body.AppendChild(CreateWordParagraph("LAPORAN HASIL BELAJAR", bold: true, fontSizeHalfPts: 25, align: JustificationValues.Center, spaceAfter: 140));
                body.AppendChild(CreateWordIdentityGrid(pkg, kelasLabel));
                body.AppendChild(CreateWordParagraph("", spaceAfter: 80));
                body.AppendChild(CreateWordGradesTable(pkg));
                body.AppendChild(CreateWordParagraph("", spaceAfter: 80));
                body.AppendChild(CreateWordSingleBoxTable("Kokurikuler", pkg.CoCurricularNote, minHeightTwips: 700));
                body.AppendChild(CreateWordParagraph("", spaceAfter: 80));
                body.AppendChild(CreateWordExtracurricularTable(pkg));
                body.AppendChild(CreateWordParagraph("", spaceAfter: 80));
                body.AppendChild(CreateWordAttendanceTable(pkg));
                body.AppendChild(CreateWordFooterLine(footerLeft, "Halaman : 1"));

                // Page break menuju Halaman 2
                body.AppendChild(new WParagraph(new WRun(new Break { Type = BreakValues.Page })));

                // --- HALAMAN 2 ---
                body.AppendChild(CreateWordIdentityGrid(pkg, kelasLabel));
                body.AppendChild(CreateWordParagraph("", spaceAfter: 120));
                body.AppendChild(CreateWordSingleBoxTable("Catatan Wali Kelas", pkg.HomeroomNote, minHeightTwips: 1000));
                body.AppendChild(CreateWordParagraph("", spaceAfter: 120));
                body.AppendChild(CreateWordSingleBoxTable("Tanggapan Orang Tua/Wali Murid", "", minHeightTwips: 1100));
                body.AppendChild(CreateWordParagraph("", spaceAfter: 240));
                body.AppendChild(CreateWordSignatureBlock(pkg));
                body.AppendChild(CreateWordFooterLine(footerLeft, "Halaman : 2"));

                if (i < packages.Count - 1)
                {
                    body.AppendChild(new WParagraph(new WRun(new Break { Type = BreakValues.Page })));
                }
            }

            body.AppendChild(secProps);
            mainPart.Document.Save();
        }

        private static WTable CreateWordIdentityGrid(OfficialStudentReportPackage pkg, string kelasLabel)
        {
            var table = new WTable(new TableProperties(
                new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                new TableBorders(
                    new TopBorder { Val = BorderValues.None },
                    new BottomBorder { Val = BorderValues.None },
                    new LeftBorder { Val = BorderValues.None },
                    new RightBorder { Val = BorderValues.None },
                    new InsideHorizontalBorder { Val = BorderValues.None },
                    new InsideVerticalBorder { Val = BorderValues.None }
                )
            ));

            void AddPair(string l1, string v1, string l2, string v2, bool boldV1 = false)
            {
                var tr = new WTableRow();
                tr.Append(
                    CreateWordCell(l1, 750, noBorder: true),
                    CreateWordCell(":", 120, noBorder: true),
                    CreateWordCell(v1, 2030, bold: boldV1, noBorder: true),
                    CreateWordCell(l2, 850, noBorder: true),
                    CreateWordCell(":", 120, noBorder: true),
                    CreateWordCell(v2, 1130, noBorder: true)
                );
                table.Append(tr);
            }

            AddPair("Nama Murid", pkg.StudentName.ToUpperInvariant(), "Kelas", kelasLabel.ToUpperInvariant(), boldV1: true);
            AddPair("NIS/NISN", $"{pkg.Nis}/{pkg.Nisn}".Trim('/'), "Fase", pkg.Metadata.Phase.ToUpperInvariant());
            AddPair("Sekolah", pkg.Metadata.SchoolName.ToUpperInvariant(), "Semester", pkg.Metadata.SemesterNumber);
            AddPair("Alamat", pkg.Metadata.SchoolAddress.ToUpperInvariant(), "Tahun Ajaran", pkg.Metadata.AcademicYear);

            return table;
        }

        private static WTable CreateWordGradesTable(OfficialStudentReportPackage pkg)
        {
            var table = new WTable(CreateSolidBordersProperties());

            var hdr = new WTableRow();
            hdr.Append(
                CreateWordCell("No", 350, bold: true, shaded: true, align: JustificationValues.Center),
                CreateWordCell("Mata Pelajaran", 1350, bold: true, shaded: true, align: JustificationValues.Center),
                CreateWordCell("Nilai Akhir", 550, bold: true, shaded: true, align: JustificationValues.Center),
                CreateWordCell("Capaian Kompetensi", 2750, bold: true, shaded: true, align: JustificationValues.Center)
            );
            table.Append(hdr);

            var wajibTitle = new WTableRow();
            wajibTitle.Append(CreateWordSpanCell("Mata Pelajaran Wajib", 4, 5000, bold: true, shaded: true));
            table.Append(wajibTitle);

            if (pkg.MandatorySubjects.Count == 0)
            {
                var emptyRow = new WTableRow();
                emptyRow.Append(
                    CreateWordCell("1", 350, align: JustificationValues.Center),
                    CreateWordCell("-", 1350),
                    CreateWordCell("-", 550, bold: true, align: JustificationValues.Center),
                    CreateWordCell("-", 2750)
                );
                table.Append(emptyRow);
            }
            else
            {
                int no = 1;
                foreach (var s in pkg.MandatorySubjects)
                {
                    string sc = s.FinalScore.HasValue ? s.FinalScore.Value.ToString("0.##", CultureInfo.InvariantCulture) : "-";
                    var tr = new WTableRow();
                    tr.Append(
                        CreateWordCell((no++).ToString(), 350, align: JustificationValues.Center),
                        CreateWordCell(s.SubjectName, 1350),
                        CreateWordCell(sc, 550, bold: true, align: JustificationValues.Center),
                        CreateWordCell(s.CompetencyDescription, 2750)
                    );
                    table.Append(tr);
                }
            }

            if (pkg.ElectiveSubjects.Count > 0)
            {
                var pilTitle = new WTableRow();
                pilTitle.Append(CreateWordSpanCell("Mata Pelajaran Pilihan", 4, 5000, bold: true, shaded: true));
                table.Append(pilTitle);

                int pNo = 1;
                foreach (var s in pkg.ElectiveSubjects)
                {
                    string sc = s.FinalScore.HasValue ? s.FinalScore.Value.ToString("0.##", CultureInfo.InvariantCulture) : "-";
                    var tr = new WTableRow();
                    tr.Append(
                        CreateWordCell((pNo++).ToString(), 350, align: JustificationValues.Center),
                        CreateWordCell(s.SubjectName, 1350),
                        CreateWordCell(sc, 550, bold: true, align: JustificationValues.Center),
                        CreateWordCell(s.CompetencyDescription, 2750)
                    );
                    table.Append(tr);
                }
            }

            return table;
        }

        private static WTable CreateWordSingleBoxTable(string title, string content, int minHeightTwips)
        {
            var table = new WTable(CreateSolidBordersProperties());

            var r1 = new WTableRow();
            r1.Append(CreateWordCell(title, 5000, bold: true, shaded: true));
            table.Append(r1);

            var r2 = new WTableRow(new TableRowProperties(new TableRowHeight { Val = (uint)minHeightTwips, HeightType = HeightRuleValues.AtLeast }));
            r2.Append(CreateWordCell(string.IsNullOrWhiteSpace(content) ? " " : content, 5000));
            table.Append(r2);

            return table;
        }

        private static WTable CreateWordExtracurricularTable(OfficialStudentReportPackage pkg)
        {
            var table = new WTable(CreateSolidBordersProperties());

            var hdr = new WTableRow();
            hdr.Append(
                CreateWordCell("No", 350, bold: true, shaded: true, align: JustificationValues.Center),
                CreateWordCell("Ekstrakurikuler", 1700, bold: true, shaded: true),
                CreateWordCell("Keterangan", 2950, bold: true, shaded: true)
            );
            table.Append(hdr);

            var list = pkg.Extracurriculars.Count > 0
                ? pkg.Extracurriculars
                : new List<OfficialReportExtracurricularLine> { new() { No = 1 }, new() { No = 2 } };

            int i = 1;
            foreach (var ex in list)
            {
                var tr = new WTableRow();
                tr.Append(
                    CreateWordCell((i++).ToString(), 350, align: JustificationValues.Center),
                    CreateWordCell(ex.ActivityName, 1700),
                    CreateWordCell(ex.Description, 2950)
                );
                table.Append(tr);
            }

            return table;
        }

        private static WTable CreateWordAttendanceTable(OfficialStudentReportPackage pkg)
        {
            var table = new WTable(new TableProperties(
                new TableWidth { Width = "2300", Type = TableWidthUnitValues.Pct },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new BottomBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new LeftBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new RightBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new InsideVerticalBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex }
                )
            ));

            var hdr = new WTableRow();
            hdr.Append(CreateWordSpanCell("Ketidakhadiran", 2, 2300, bold: true, shaded: true));
            table.Append(hdr);

            void AddRow(string lbl, int? val)
            {
                string d = val.HasValue && val.Value > 0 ? $": {val.Value} hari" : ":  hari";
                var tr = new WTableRow();
                tr.Append(CreateWordCell(lbl, 1250), CreateWordCell(d, 1050));
                table.Append(tr);
            }

            AddRow("Sakit", pkg.SickDays);
            AddRow("Izin", pkg.PermissionDays);
            AddRow("Tanpa Keterangan", pkg.AbsentDays);

            return table;
        }

        private static WTable CreateWordSignatureBlock(OfficialStudentReportPackage pkg)
        {
            var table = new WTable(new TableProperties(
                new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                new TableBorders(
                    new TopBorder { Val = BorderValues.None },
                    new BottomBorder { Val = BorderValues.None },
                    new LeftBorder { Val = BorderValues.None },
                    new RightBorder { Val = BorderValues.None },
                    new InsideHorizontalBorder { Val = BorderValues.None },
                    new InsideVerticalBorder { Val = BorderValues.None }
                )
            ));

            var rTop = new WTableRow();
            rTop.Append(
                CreateWordCell(
                    " \nOrang Tua Murid\n\n\n\n..........................................",
                    2500,
                    align: JustificationValues.Center,
                    noBorder: true),
                CreateWordCell(
                    $"{pkg.Metadata.IssuePlaceAndDate}\nWali Kelas\n\n\n\n{pkg.Metadata.HomeroomTeacherName}\n{FormatNipLine(pkg.Metadata.HomeroomTeacherNip)}",
                    2500,
                    align: JustificationValues.Center,
                    noBorder: true)
            );
            table.Append(rTop);

            var rBottom = new WTableRow();
            rBottom.Append(CreateWordSpanCell(
                $"\nMengetahui,\nKepala Sekolah\n\n\n\n{pkg.Metadata.PrincipalName}\n{FormatNipLine(pkg.Metadata.PrincipalNip)}",
                2,
                5000,
                align: JustificationValues.Center,
                noBorder: true));
            table.Append(rBottom);

            return table;
        }

        private static WTable CreateWordFooterLine(string leftText, string rightText)
        {
            var table = new WTable(new TableProperties(
                new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                new TableBorders(
                    new TopBorder { Val = BorderValues.None },
                    new BottomBorder { Val = BorderValues.None },
                    new LeftBorder { Val = BorderValues.None },
                    new RightBorder { Val = BorderValues.None },
                    new InsideHorizontalBorder { Val = BorderValues.None },
                    new InsideVerticalBorder { Val = BorderValues.None }
                )
            ));
            var tr = new WTableRow();
            tr.Append(
                CreateWordCell(leftText, 3800, fontSizeHalfPts: 17, noBorder: true),
                CreateWordCell(rightText, 1200, fontSizeHalfPts: 17, align: JustificationValues.Right, noBorder: true)
            );
            table.Append(tr);
            return table;
        }

        private static TableProperties CreateSolidBordersProperties()
        {
            return new TableProperties(
                new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct },
                new TableBorders(
                    new TopBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new BottomBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new LeftBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new RightBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new InsideHorizontalBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex },
                    new InsideVerticalBorder { Val = BorderValues.Single, Size = 6, Color = BorderHex }
                )
            );
        }

        private static WTableCell CreateWordCell(
            string text,
            int widthPct,
            bool bold = false,
            bool shaded = false,
            JustificationValues? align = null,
            int fontSizeHalfPts = 19,
            bool noBorder = false)
        {
            var props = new TableCellProperties(
                new TableCellWidth { Width = widthPct.ToString(), Type = TableWidthUnitValues.Pct },
                new TableCellMargin(
                    new TopMargin { Width = "55", Type = TableWidthUnitValues.Dxa },
                    new BottomMargin { Width = "55", Type = TableWidthUnitValues.Dxa },
                    new LeftMargin { Width = "85", Type = TableWidthUnitValues.Dxa },
                    new RightMargin { Width = "85", Type = TableWidthUnitValues.Dxa }
                )
            );

            if (shaded)
                props.Append(new Shading { Val = ShadingPatternValues.Clear, Fill = HeaderFillHex });

            if (noBorder)
            {
                props.Append(new TableCellBorders(
                    new TopBorder { Val = BorderValues.None },
                    new BottomBorder { Val = BorderValues.None },
                    new LeftBorder { Val = BorderValues.None },
                    new RightBorder { Val = BorderValues.None }
                ));
            }

            var cell = new WTableCell(props);
            var lines = (text ?? string.Empty).Split('\n');
            foreach (string line in lines)
            {
                cell.Append(CreateWordParagraph(
                    line,
                    bold: bold,
                    fontSizeHalfPts: fontSizeHalfPts,
                    align: align ?? JustificationValues.Left,
                    spaceAfter: 20));
            }
            return cell;
        }

        private static WTableCell CreateWordSpanCell(
            string text,
            int gridSpan,
            int widthPct,
            bool bold = false,
            bool shaded = false,
            JustificationValues? align = null,
            bool noBorder = false)
        {
            var cell = CreateWordCell(text, widthPct, bold: bold, shaded: shaded, align: align, noBorder: noBorder);
            cell.TableCellProperties!.Append(new GridSpan { Val = gridSpan });
            return cell;
        }

        private static WParagraph CreateWordParagraph(
            string text,
            bool bold = false,
            int fontSizeHalfPts = 19,
            JustificationValues? align = null,
            int spaceAfter = 40)
        {
            var runProps = new RunProperties(
                new RunFonts { Ascii = "Arial", HighAnsi = "Arial" },
                new FontSize { Val = fontSizeHalfPts.ToString() }
            );
            if (bold)
                runProps.Append(new Bold());

            var pProps = new ParagraphProperties(
                new Justification { Val = align ?? JustificationValues.Left },
                new SpacingBetweenLines { Before = "0", After = spaceAfter.ToString() }
            );

            return new WParagraph(
                pProps,
                new WRun(runProps, new Text(text ?? string.Empty) { Space = SpaceProcessingModeValues.Preserve }));
        }

        private static string FormatClassroomLabel(string rawClass)
        {
            string trimmed = rawClass?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(trimmed)) return "KELAS -";
            return trimmed.StartsWith("kelas", StringComparison.OrdinalIgnoreCase)
                ? trimmed
                : $"KELAS {trimmed}";
        }

        private static string FormatNipLine(string nip)
        {
            string clean = nip?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(clean)) return "NIP. -";
            return clean.StartsWith("NIP", StringComparison.OrdinalIgnoreCase)
                ? clean
                : $"NIP. {clean}";
        }
    }
}