using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using HK92.Desktop.Services;
using HK92.Desktop.Services.LessonExport;

namespace HK92.Desktop.Controls
{
    public class DirectReportInputControl : UserControl
    {
        private static readonly Color ColorAubergine = ColorTranslator.FromHtml("#77216F");
        private static readonly Color ColorAubergineDark = ColorTranslator.FromHtml("#5E1858");
        private static readonly Color ColorUbuntuOrange = ColorTranslator.FromHtml("#E95420");
        private static readonly Color ColorWarmCream = ColorTranslator.FromHtml("#FFF7E8");
        private static readonly Color ColorSoftCream = ColorTranslator.FromHtml("#FFFDF9");
        private static readonly Color ColorBorderMuted = ColorTranslator.FromHtml("#E2D6C5");
        private static readonly Color ColorTextDark = ColorTranslator.FromHtml("#2C2420");
        private static readonly Color ColorBelowKktpBg = ColorTranslator.FromHtml("#FDECEA");
        private static readonly Color ColorPassedKktpBg = ColorTranslator.FromHtml("#EDF7ED");

        private sealed class StudentListItem
        {
            public int StudentId { get; init; }
            public string Nis { get; init; } = string.Empty;
            public string Nisn { get; init; } = string.Empty;
            public string FullName { get; init; } = string.Empty;
            public int GradedSubjectCount { get; init; }
            public int TotalSubjectCount { get; init; }

            public override string ToString()
            {
                string idInfo = !string.IsNullOrWhiteSpace(Nisn) ? Nisn : (!string.IsNullOrWhiteSpace(Nis) ? $"NIS {Nis}" : "-");
                return $"{FullName}  •  {idInfo}  ({GradedSubjectCount}/{TotalSubjectCount})";
            }
        }

        private readonly DirectReportRepository _repository;
        private readonly ReportDescriptionGenerator _descriptionGenerator;
        private readonly OfficialReportExportService _exportService;
        private readonly BindingList<DirectReportRowModel> _subjectRowsBinding = new();

        private List<StudentListItem> _allClassStudents = new();
        private StudentListItem? _selectedStudent;
        private List<LearningObjectiveItem> _activeSubjectObjectives = new();
        private string _activeObjectiveSubject = string.Empty;
        private bool _isUpdatingCells;

        private ComboBox _cmbClassroom = null!;
        private ComboBox _cmbAcademicYear = null!;
        private ComboBox _cmbSemester = null!;
        private NumericUpDown _numKktp = null!;
        private Button _btnRefreshClass = null!;

        private TextBox _txtSearchStudent = null!;
        private ListBox _lstClassStudents = null!;
        private Button _btnPrevStudent = null!;
        private Button _btnNextStudent = null!;
        private Button _btnPickMoreStudents = null!;

        private Label _lblActiveStudentBanner = null!;
        private DataGridView _dgvSubjects = null!;
        private Button _btnGenerateAllDesc = null!;
        private Button _btnPasteScores = null!;
        private Button _btnClearEmptyRows = null!;
        private Button _btnSchoolSignMeta = null!;
        private Button _btnExportSingleReport = null!;
        private Button _btnExportClassReport = null!;

        private TextBox _txtPhase = null!;
        private TextBox _txtCoCurricular = null!;
        private TextBox _txtEx1Name = null!;
        private TextBox _txtEx1Desc = null!;
        private TextBox _txtEx2Name = null!;
        private TextBox _txtEx2Desc = null!;
        private TextBox _txtSickDays = null!;
        private TextBox _txtPermDays = null!;
        private TextBox _txtAbsentDays = null!;
        private TextBox _txtHomeroomNote = null!;

        private Label _lblTpSubjectTitle = null!;
        private CheckedListBox _chkObjectives = null!;
        private TextBox _txtNewObjective = null!;
        private Button _btnAddObjective = null!;
        private Button _btnRemoveObjective = null!;
        private Button _btnSaveObjectives = null!;

        private Button _btnSaveStudentReport = null!;
        private Label _lblStatusInfo = null!;

        public DirectReportInputControl()
            : this(new DirectReportRepository(), new ReportDescriptionGenerator(), new OfficialReportExportService())
        {
        }

        public DirectReportInputControl(
            DirectReportRepository repository,
            ReportDescriptionGenerator descriptionGenerator,
            OfficialReportExportService exportService)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _descriptionGenerator = descriptionGenerator ?? throw new ArgumentNullException(nameof(descriptionGenerator));
            _exportService = exportService ?? throw new ArgumentNullException(nameof(exportService));

            Dock = DockStyle.Fill;
            BackColor = ColorWarmCream;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            InitializeLayout();
            LoadInitialReferenceData();
        }

        private void InitializeLayout()
        {
            var rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(10),
                BackColor = ColorWarmCream
            };
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            rootLayout.Controls.Add(BuildHeaderBanner(), 0, 0);
            rootLayout.Controls.Add(BuildTopFilterBar(), 0, 1);
            rootLayout.Controls.Add(BuildTwoColumnWorkspace(), 0, 2);
            rootLayout.Controls.Add(BuildFooterBar(), 0, 3);

            Controls.Add(rootLayout);
        }

        private Control BuildHeaderBanner()
        {
            var banner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = ColorAubergine,
                Padding = new Padding(14, 7, 14, 7),
                Margin = new Padding(0, 0, 0, 8)
            };

            var lblTitle = new Label
            {
                Text = "INPUT CEPAT NILAI RAPOR PER SISWA (JALAN PINTAS LEGER) & CETAK RAPOR",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10.75f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(14, 7)
            };

            var lblSubtitle = new Label
            {
                Text = "1. Pilih Kelas  •  2. Pilih Nama Siswa  •  3. Isi Nilai Pelajaran (mapel kosong otomatis dihapus)  •  4. Isi Kokurikuler & Ekskul  •  5. Cetak Rapor",
                ForeColor = ColorTranslator.FromHtml("#F5E6F3"),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(14, 30)
            };

            banner.Controls.Add(lblTitle);
            banner.Controls.Add(lblSubtitle);
            return banner;
        }

        private Control BuildTopFilterBar()
        {
            var card = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                BackColor = ColorSoftCream,
                Padding = new Padding(10, 8, 10, 8),
                Margin = new Padding(0, 0, 0, 8)
            };
            card.Paint += DrawCardBorder;

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 5,
                RowCount = 2,
                BackColor = ColorSoftCream
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 26f));

            grid.Controls.Add(CreateBoldCaption("1. Pilih Kelas / Rombel"), 0, 0);
            grid.Controls.Add(CreateBoldCaption("Tahun Ajaran"), 1, 0);
            grid.Controls.Add(CreateBoldCaption("Semester"), 2, 0);
            grid.Controls.Add(CreateBoldCaption("KKTP Default"), 3, 0);
            grid.Controls.Add(new Label { Text = "", AutoSize = true }, 4, 0);

            _cmbClassroom = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDown,
                Margin = new Padding(0, 2, 8, 2)
            };
            _cmbClassroom.SelectedIndexChanged += (_, _) => LoadClassroomStudentList(keepSelection: false);

            _cmbAcademicYear = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDown,
                Margin = new Padding(0, 2, 8, 2)
            };
            _cmbAcademicYear.Items.AddRange(new object[] { "2026/2027", "2025/2026", "2027/2028" });
            _cmbAcademicYear.SelectedIndex = 0;

            _cmbSemester = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 2, 8, 2)
            };
            _cmbSemester.Items.AddRange(new object[] { "Ganjil", "Genap" });
            _cmbSemester.SelectedIndex = 0;
            _cmbSemester.SelectedIndexChanged += (_, _) => LoadClassroomStudentList(keepSelection: true);

            _numKktp = new NumericUpDown
            {
                Dock = DockStyle.Fill,
                Minimum = 0,
                Maximum = 100,
                DecimalPlaces = 0,
                Value = 75,
                Margin = new Padding(0, 2, 8, 2)
            };
            _numKktp.ValueChanged += (_, _) => RecalculateAllSubjectsForSelectedStudent(forceOverwriteManual: false);

            _btnRefreshClass = CreateStyledButton("Muat Daftar Siswa Kelas", ColorAubergine, Color.White);
            _btnRefreshClass.Dock = DockStyle.Fill;
            _btnRefreshClass.Margin = new Padding(0, 1, 0, 1);
            _btnRefreshClass.Click += (_, _) => LoadClassroomStudentList(keepSelection: true);

            grid.Controls.Add(_cmbClassroom, 0, 1);
            grid.Controls.Add(_cmbAcademicYear, 1, 1);
            grid.Controls.Add(_cmbSemester, 2, 1);
            grid.Controls.Add(_numKktp, 3, 1);
            grid.Controls.Add(_btnRefreshClass, 4, 1);

            card.Controls.Add(grid);
            return card;
        }

        private Control BuildTwoColumnWorkspace()
        {
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = ColorWarmCream,
                Margin = new Padding(0)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 73f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            split.Controls.Add(BuildLeftStudentListPanel(), 0, 0);
            split.Controls.Add(BuildCenterSubjectGradePanel(), 1, 0);

            return split;
        }

        private Control BuildLeftStudentListPanel()
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorSoftCream,
                Padding = new Padding(10),
                Margin = new Padding(0, 0, 8, 0)
            };
            card.Paint += DrawCardBorder;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                BackColor = ColorSoftCream
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var lblHeader = new Label
            {
                Text = "2. Pilih Nama Siswa",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = ColorAubergine,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };

            _txtSearchStudent = new TextBox
            {
                Dock = DockStyle.Top,
                PlaceholderText = "Cari nama atau NISN siswa...",
                Margin = new Padding(0, 0, 0, 6)
            };
            _txtSearchStudent.TextChanged += (_, _) => ApplyStudentSearchFilter();

            _lstClassStudents = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ItemHeight = 22,
                IntegralHeight = false,
                Margin = new Padding(0, 0, 0, 6)
            };
            _lstClassStudents.SelectedIndexChanged += (_, _) =>
            {
                if (_lstClassStudents.SelectedItem is StudentListItem chosen)
                {
                    SelectStudentAndLoadSubjects(chosen);
                }
            };

            var navFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 4)
            };

            _btnPrevStudent = CreateStyledButton("< Sebelumnya", Color.SlateGray, Color.White);
            _btnPrevStudent.Click += (_, _) => NavigateStudent(-1);

            _btnNextStudent = CreateStyledButton("Berikutnya >", ColorAubergine, Color.White);
            _btnNextStudent.Click += (_, _) => NavigateStudent(1);

            navFlow.Controls.Add(_btnPrevStudent);
            navFlow.Controls.Add(_btnNextStudent);

            _btnPickMoreStudents = CreateStyledButton("+ Pilih Siswa dari Data Siswa", Color.Teal, Color.White);
            _btnPickMoreStudents.Dock = DockStyle.Top;
            _btnPickMoreStudents.Click += (_, _) => OpenStudentPickerDialog();

            layout.Controls.Add(lblHeader, 0, 0);
            layout.Controls.Add(_txtSearchStudent, 0, 1);
            layout.Controls.Add(_lstClassStudents, 0, 2);
            layout.Controls.Add(navFlow, 0, 3);
            layout.Controls.Add(_btnPickMoreStudents, 0, 4);

            card.Controls.Add(layout);
            return card;
        }

        private Control BuildCenterSubjectGradePanel()
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = ColorSoftCream,
                Padding = new Padding(10)
            };
            card.Paint += DrawCardBorder;

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = ColorSoftCream
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 58f));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 42f));

            _lblActiveStudentBanner = new Label
            {
                Text = "Siswa Terpilih: (Pilih nama siswa di panel kiri)",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = ColorAubergine,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            var toolbarCombined = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            _btnGenerateAllDesc = CreateStyledButton("Susun Ulang Deskripsi", ColorAubergine, Color.White);
            _btnGenerateAllDesc.Click += (_, _) =>
            {
                CommitGridEdits();
                RecalculateAllSubjectsForSelectedStudent(forceOverwriteManual: true);
                SetStatus("Deskripsi capaian seluruh mata pelajaran telah disusun ulang.", false);
            };

            _btnPasteScores = CreateStyledButton("Tempel Nilai Excel (Ctrl+V)", ColorAubergineDark, Color.White);
            _btnPasteScores.Click += (_, _) => PasteScoresFromClipboard();

            _btnClearEmptyRows = CreateStyledButton("Hapus Mapel Kosong", Color.SlateGray, Color.White);
            _btnClearEmptyRows.Click += (_, _) => RemoveUnscoredSubjectRowsFromGrid();

            _btnSchoolSignMeta = CreateStyledButton("Profil Sekolah & TTD Rapor", ColorTranslator.FromHtml("#37474F"), Color.White);
            _btnSchoolSignMeta.Click += (_, _) => OpenSchoolMetadataDialog();

            _btnExportSingleReport = CreateStyledButton("5. Cetak Rapor Siswa Ini (Word/PDF)", ColorUbuntuOrange, Color.White);
            _btnExportSingleReport.Click += (_, _) => ExportReportForSelectedStudent();

            _btnExportClassReport = CreateStyledButton("Cetak Rapor 1 Kelas (Word/PDF)", ColorTranslator.FromHtml("#2E7D32"), Color.White);
            _btnExportClassReport.Click += (_, _) => ExportReportForWholeClass();

            toolbarCombined.Controls.Add(_btnGenerateAllDesc);
            toolbarCombined.Controls.Add(_btnPasteScores);
            toolbarCombined.Controls.Add(_btnClearEmptyRows);
            toolbarCombined.Controls.Add(_btnSchoolSignMeta);
            toolbarCombined.Controls.Add(_btnExportSingleReport);
            toolbarCombined.Controls.Add(_btnExportClassReport);

            _dgvSubjects = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoGenerateColumns = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.CellSelect,
                MultiSelect = true,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                EnableHeadersVisualStyles = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                Margin = new Padding(0, 0, 0, 8)
            };

            _dgvSubjects.ColumnHeadersDefaultCellStyle.BackColor = ColorAubergine;
            _dgvSubjects.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            _dgvSubjects.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _dgvSubjects.ColumnHeadersDefaultCellStyle.Padding = new Padding(6);
            _dgvSubjects.DefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            _dgvSubjects.DefaultCellStyle.ForeColor = ColorTextDark;
            _dgvSubjects.DefaultCellStyle.Padding = new Padding(4);
            _dgvSubjects.DefaultCellStyle.WrapMode = DataGridViewTriState.True;

            ConfigureSubjectColumns();

            _dgvSubjects.DataSource = _subjectRowsBinding;
            _dgvSubjects.CellValueChanged += DgvSubjects_CellValueChanged;
            _dgvSubjects.CellFormatting += DgvSubjects_CellFormatting;
            _dgvSubjects.CurrentCellChanged += (_, _) => LoadObjectivesForFocusedSubjectRow();
            _dgvSubjects.DataError += (_, e) => { e.ThrowException = false; };
            _dgvSubjects.KeyDown += (_, e) =>
            {
                if (e.Control && e.KeyCode == Keys.V)
                {
                    PasteScoresFromClipboard();
                    e.Handled = true;
                }
            };

            layout.Controls.Add(_lblActiveStudentBanner, 0, 0);
            layout.Controls.Add(toolbarCombined, 0, 1);
            layout.Controls.Add(_dgvSubjects, 0, 2);
            layout.Controls.Add(BuildBottomTabsPanel(), 0, 3);

            card.Controls.Add(layout);
            return card;
        }

        private void ConfigureSubjectColumns()
        {
            _dgvSubjects.Columns.Clear();

            _dgvSubjects.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(DirectReportRowModel.No),
                HeaderText = "No",
                Width = 44,
                ReadOnly = true,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
            });

            _dgvSubjects.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = nameof(DirectReportRowModel.SubjectName),
                HeaderText = "Mata Pelajaran",
                Width = 210,
                ReadOnly = true,
                DefaultCellStyle = new DataGridViewCellStyle { Font = new Font("Segoe UI", 9f, FontStyle.Bold) }
            });

            _dgvSubjects.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColFinalScore",
                DataPropertyName = nameof(DirectReportRowModel.FinalScore),
                HeaderText = "Nilai",
                Width = 76,
                ReadOnly = false,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Alignment = DataGridViewContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    Format = "0.##"
                }
            });

            _dgvSubjects.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColPredicate",
                DataPropertyName = nameof(DirectReportRowModel.Predicate),
                HeaderText = "Predikat",
                Width = 76,
                ReadOnly = true,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Alignment = DataGridViewContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold)
                }
            });

            _dgvSubjects.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = "ColCombinedDescription",
                DataPropertyName = nameof(DirectReportRowModel.CombinedReportDescription),
                HeaderText = "Deskripsi Nilai / Capaian Kompetensi Rapor (Otomatis & Dapat Diedit)",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                MinimumWidth = 260,
                ReadOnly = false
            });
        }

        private Control BuildBottomTabsPanel()
        {
            var tabs = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            var tabCoCurr = new TabPage("4. Kokurikuler, Ekskul & Catatan Wali Kelas")
            {
                BackColor = Color.White,
                Padding = new Padding(8)
            };
            tabCoCurr.Controls.Add(BuildCoCurricularAndExtracurricularForm());

            var tabTp = new TabPage("Tujuan Pembelajaran (TP) Bahan Deskripsi")
            {
                BackColor = Color.White,
                Padding = new Padding(8)
            };
            tabTp.Controls.Add(BuildCompactTpDrawer());

            tabs.TabPages.Add(tabCoCurr);
            tabs.TabPages.Add(tabTp);
            return tabs;
        }

        private Control BuildCoCurricularAndExtracurricularForm()
        {
            var scroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.White
            };

            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 4,
                RowCount = 5,
                BackColor = Color.White
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));

            _txtPhase = new TextBox { Dock = DockStyle.Fill, Text = "B", PlaceholderText = "A / B / C" };
            _txtSickDays = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Sakit (hari)" };
            _txtPermDays = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Izin (hari)" };
            _txtAbsentDays = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Alpa (hari)" };

            var absPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
            absPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            absPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            absPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
            absPanel.Controls.Add(_txtSickDays, 0, 0);
            absPanel.Controls.Add(_txtPermDays, 1, 0);
            absPanel.Controls.Add(_txtAbsentDays, 2, 0);

            grid.Controls.Add(CreateBoldCaption("Fase Kurikulum"), 0, 0);
            grid.Controls.Add(_txtPhase, 1, 0);
            grid.Controls.Add(CreateBoldCaption("Sakit / Izin / Alpa"), 2, 0);
            grid.Controls.Add(absPanel, 3, 0);

            _txtCoCurricular = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                Height = 46,
                ScrollBars = ScrollBars.Vertical,
                PlaceholderText = "Isi capaian Kokurikuler / Projek Penguatan Profil Pelajar Pancasila (P5)..."
            };
            grid.Controls.Add(CreateBoldCaption("Nilai Kokurikuler"), 0, 1);
            grid.SetColumnSpan(_txtCoCurricular, 3);
            grid.Controls.Add(_txtCoCurricular, 1, 1);

            _txtEx1Name = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Nama Ekskul 1 (misal: Pramuka)" };
            _txtEx1Desc = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Predikat / keterangan Ekskul 1..." };
            grid.Controls.Add(CreateBoldCaption("Ekstrakurikuler 1"), 0, 2);
            grid.Controls.Add(_txtEx1Name, 1, 2);
            grid.Controls.Add(CreateBoldCaption("Ket. Ekskul 1"), 2, 2);
            grid.Controls.Add(_txtEx1Desc, 3, 2);

            _txtEx2Name = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Nama Ekskul 2 (opsional)" };
            _txtEx2Desc = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Predikat / keterangan Ekskul 2..." };
            grid.Controls.Add(CreateBoldCaption("Ekstrakurikuler 2"), 0, 3);
            grid.Controls.Add(_txtEx2Name, 1, 3);
            grid.Controls.Add(CreateBoldCaption("Ket. Ekskul 2"), 2, 3);
            grid.Controls.Add(_txtEx2Desc, 3, 3);

            _txtHomeroomNote = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                Height = 42,
                ScrollBars = ScrollBars.Vertical,
                PlaceholderText = "Catatan motivasi dari Wali Kelas untuk siswa..."
            };
            grid.Controls.Add(CreateBoldCaption("Catatan Wali Kelas"), 0, 4);
            grid.SetColumnSpan(_txtHomeroomNote, 3);
            grid.Controls.Add(_txtHomeroomNote, 1, 4);

            scroll.Controls.Add(grid);
            return scroll;
        }

        private Control BuildCompactTpDrawer()
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.White
            };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64f));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _lblTpSubjectTitle = new Label
            {
                Text = "Tujuan Pembelajaran (TP) Mapel Terpilih:",
                Font = new Font("Segoe UI", 8.75f, FontStyle.Bold),
                ForeColor = ColorAubergine,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            };
            grid.SetColumnSpan(_lblTpSubjectTitle, 2);

            _chkObjectives = new CheckedListBox
            {
                Dock = DockStyle.Fill,
                CheckOnClick = true,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = ColorSoftCream,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular)
            };
            _chkObjectives.ItemCheck += (_, _) =>
            {
                BeginInvoke(new Action(() =>
                {
                    SyncObjectivesSelectionFromUi();
                    RecalculateFocusedSubjectRow(forceOverwriteManual: false);
                }));
            };

            var rightCtrl = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(8, 0, 0, 0)
            };
            rightCtrl.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rightCtrl.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _txtNewObjective = new TextBox
            {
                Dock = DockStyle.Top,
                PlaceholderText = "Tulis TP baru untuk mapel ini...",
                Margin = new Padding(0, 0, 0, 6)
            };
            _txtNewObjective.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    AddObjectiveFromInput();
                }
            };

            var btns = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true
            };

            _btnAddObjective = CreateStyledButton("+ TP", ColorAubergine, Color.White);
            _btnAddObjective.Click += (_, _) => AddObjectiveFromInput();

            _btnRemoveObjective = CreateStyledButton("Hapus TP", Color.SlateGray, Color.White);
            _btnRemoveObjective.Click += (_, _) => RemoveSelectedObjective();

            _btnSaveObjectives = CreateStyledButton("Simpan TP", ColorUbuntuOrange, Color.White);
            _btnSaveObjectives.Click += (_, _) => SaveObjectivesToDb();

            btns.Controls.Add(_btnAddObjective);
            btns.Controls.Add(_btnRemoveObjective);
            btns.Controls.Add(_btnSaveObjectives);

            rightCtrl.Controls.Add(_txtNewObjective, 0, 0);
            rightCtrl.Controls.Add(btns, 0, 1);

            grid.Controls.Add(_lblTpSubjectTitle, 0, 0);
            grid.Controls.Add(_chkObjectives, 0, 1);
            grid.Controls.Add(rightCtrl, 1, 1);

            return grid;
        }

        private Control BuildFooterBar()
        {
            var footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                BackColor = ColorSoftCream,
                Padding = new Padding(10, 6, 10, 6),
                Margin = new Padding(0, 8, 0, 0)
            };
            footer.Paint += DrawCardBorder;

            _lblStatusInfo = new Label
            {
                Text = "Siap. Mapel yang tidak diisi nilainya akan dihapus otomatis saat disimpan atau dicetak.",
                ForeColor = ColorTextDark,
                Font = new Font("Segoe UI", 8.75f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(12, 13)
            };

            _btnSaveStudentReport = CreateStyledButton("Simpan Nilai & Data Rapor Siswa Ini", ColorUbuntuOrange, Color.White);
            _btnSaveStudentReport.Size = new Size(260, 32);
            _btnSaveStudentReport.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnSaveStudentReport.Location = new Point(footer.Width - 272, 7);
            _btnSaveStudentReport.Click += (_, _) => SaveSelectedStudentAllSubjects(silent: false);

            footer.Controls.Add(_lblStatusInfo);
            footer.Controls.Add(_btnSaveStudentReport);
            return footer;
        }

        private void CommitGridEdits()
        {
            if (_dgvSubjects.IsCurrentCellInEditMode)
            {
                _dgvSubjects.EndEdit();
            }
            if (_dgvSubjects.CurrentRow != null)
            {
                CurrencyManager? cm = BindingContext?[_dgvSubjects.DataSource] as CurrencyManager;
                cm?.EndCurrentEdit();
            }
        }

        private void LoadInitialReferenceData()
        {
            try
            {
                var (activeYear, activeSem, activeKktp) = _repository.GetActivePeriodAndKktp();
                if (!string.IsNullOrWhiteSpace(activeYear))
                    _cmbAcademicYear.Text = activeYear;

                int semIdx = _cmbSemester.FindStringExact(activeSem);
                _cmbSemester.SelectedIndex = semIdx >= 0 ? semIdx : 0;
                _numKktp.Value = Math.Clamp(activeKktp, 0, 100);

                var classes = _repository.GetAvailableClassrooms();
                _cmbClassroom.Items.Clear();
                _cmbClassroom.Items.AddRange(classes.ToArray());
                if (_cmbClassroom.Items.Count > 0)
                    _cmbClassroom.SelectedIndex = 0;

                LoadClassroomStudentList(keepSelection: false);
            }
            catch (Exception ex)
            {
                SetStatus($"Gagal memuat data awal: {ex.Message}", true);
            }
        }

        private void LoadClassroomStudentList(bool keepSelection)
        {
            string cls = _cmbClassroom.Text.Trim();
            string year = _cmbAcademicYear.Text.Trim();
            string sem = _cmbSemester.Text.Trim();

            if (string.IsNullOrEmpty(cls))
                return;

            try
            {
                string? previousName = keepSelection ? _selectedStudent?.FullName : null;
                var configuredSubjects = _repository.GetConfiguredSubjectNames();
                var rawStudents = _repository.GetStudentsInClassroom(cls, year, sem);

                _allClassStudents = rawStudents
                    .Select(s => new StudentListItem
                    {
                        StudentId = s.StudentId,
                        Nis = s.Nis,
                        Nisn = s.Nisn,
                        FullName = s.FullName,
                        GradedSubjectCount = s.GradedSubjectCount,
                        TotalSubjectCount = configuredSubjects.Count
                    })
                    .ToList();

                ApplyStudentSearchFilter(previousName);
                SetStatus($"Kelas {cls}: dimuat {_allClassStudents.Count} siswa dengan {configuredSubjects.Count} mata pelajaran.", false);
            }
            catch (Exception ex)
            {
                SetStatus($"Gagal memuat daftar siswa kelas {cls}: {ex.Message}", true);
            }
        }

        private void ApplyStudentSearchFilter(string? preferredStudentName = null)
        {
            string filter = _txtSearchStudent.Text.Trim();
            var filtered = string.IsNullOrWhiteSpace(filter)
                ? _allClassStudents
                : _allClassStudents
                    .Where(s => s.FullName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                                s.Nisn.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                                s.Nis.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    .ToList();

            _lstClassStudents.BeginUpdate();
            _lstClassStudents.Items.Clear();
            foreach (var st in filtered)
            {
                _lstClassStudents.Items.Add(st);
            }
            _lstClassStudents.EndUpdate();

            if (_lstClassStudents.Items.Count > 0)
            {
                int idx = 0;
                if (!string.IsNullOrWhiteSpace(preferredStudentName))
                {
                    for (int i = 0; i < _lstClassStudents.Items.Count; i++)
                    {
                        if (_lstClassStudents.Items[i] is StudentListItem item &&
                            string.Equals(item.FullName, preferredStudentName, StringComparison.OrdinalIgnoreCase))
                        {
                            idx = i;
                            break;
                        }
                    }
                }
                _lstClassStudents.SelectedIndex = idx;
            }
            else
            {
                _selectedStudent = null;
                _subjectRowsBinding.Clear();
                _lblActiveStudentBanner.Text = $"Belum ada siswa di Kelas {_cmbClassroom.Text}. Klik '+ Pilih Siswa dari Data Siswa' di kiri bawah.";
            }
        }

        private void NavigateStudent(int delta)
        {
            if (_lstClassStudents.Items.Count == 0)
                return;

            SaveSelectedStudentAllSubjects(silent: true);
            int next = Math.Clamp(_lstClassStudents.SelectedIndex + delta, 0, _lstClassStudents.Items.Count - 1);
            _lstClassStudents.SelectedIndex = next;
        }

        private void SelectStudentAndLoadSubjects(StudentListItem student)
        {
            _selectedStudent = student;
            string cls = _cmbClassroom.Text.Trim();
            string year = _cmbAcademicYear.Text.Trim();
            string sem = _cmbSemester.Text.Trim();

            string nisInfo = string.IsNullOrWhiteSpace(student.Nis) ? "-" : student.Nis;
            string nisnInfo = string.IsNullOrWhiteSpace(student.Nisn) ? "-" : student.Nisn;
            _lblActiveStudentBanner.Text = $"3. Input Nilai: {student.FullName}   |   NIS: {nisInfo}   |   NISN: {nisnInfo}   |   Kelas {cls}";

            var rows = _repository.LoadStudentAllSubjects(
                cls,
                year,
                sem,
                student.StudentId,
                student.Nis,
                student.Nisn,
                student.FullName);

            _isUpdatingCells = true;
            _subjectRowsBinding.Clear();
            foreach (var r in rows)
            {
                _subjectRowsBinding.Add(r);
            }
            _isUpdatingCells = false;

            RecalculateAllSubjectsForSelectedStudent(forceOverwriteManual: false);

            var summary = _repository.LoadHomeroomSummary(cls, year, sem, student.StudentId, student.FullName);
            _txtPhase.Text = string.IsNullOrWhiteSpace(summary.Phase) ? "B" : summary.Phase;
            _txtCoCurricular.Text = summary.CoCurricularNote;
            _txtEx1Name.Text = summary.Extracurricular1Name;
            _txtEx1Desc.Text = summary.Extracurricular1Desc;
            _txtEx2Name.Text = summary.Extracurricular2Name;
            _txtEx2Desc.Text = summary.Extracurricular2Desc;
            _txtSickDays.Text = summary.SickDays?.ToString() ?? string.Empty;
            _txtPermDays.Text = summary.PermissionDays?.ToString() ?? string.Empty;
            _txtAbsentDays.Text = summary.AbsentDays?.ToString() ?? string.Empty;
            _txtHomeroomNote.Text = summary.HomeroomNote;

            if (_dgvSubjects.Rows.Count > 0)
            {
                _dgvSubjects.CurrentCell = _dgvSubjects.Rows[0].Cells["ColFinalScore"];
                LoadObjectivesForFocusedSubjectRow();
            }
        }

        private void RemoveUnscoredSubjectRowsFromGrid()
        {
            CommitGridEdits();
            var scoredOnly = _subjectRowsBinding
                .Where(r => r.FinalScore.HasValue)
                .ToList();

            int removed = _subjectRowsBinding.Count - scoredOnly.Count;
            _isUpdatingCells = true;
            _subjectRowsBinding.Clear();
            int no = 1;
            foreach (var r in scoredOnly)
            {
                r.No = no++;
                _subjectRowsBinding.Add(r);
            }
            _isUpdatingCells = false;
            SetStatus($"{removed} mata pelajaran yang tidak diisi nilainya telah dihapus dari tampilan.", false);
        }

        private void LoadObjectivesForFocusedSubjectRow()
        {
            if (_subjectRowsBinding.Count == 0)
                return;

            int idx = _dgvSubjects.CurrentCell?.RowIndex ?? 0;
            if (idx < 0 || idx >= _subjectRowsBinding.Count)
                idx = 0;

            string subj = _subjectRowsBinding[idx].SubjectName;
            if (string.IsNullOrWhiteSpace(subj))
                return;

            _activeObjectiveSubject = subj;
            _lblTpSubjectTitle.Text = $"Tujuan Pembelajaran (TP) — {subj}:";
            _activeSubjectObjectives = _repository.LoadObjectives(_cmbClassroom.Text.Trim(), subj, _cmbSemester.Text.Trim());

            _chkObjectives.Items.Clear();
            foreach (var obj in _activeSubjectObjectives)
            {
                string label = string.IsNullOrWhiteSpace(obj.Code)
                    ? obj.Description
                    : $"[{obj.Code}] {obj.Description}";
                _chkObjectives.Items.Add(label, obj.IsSelected);
            }
        }

        private void SyncObjectivesSelectionFromUi()
        {
            for (int i = 0; i < _activeSubjectObjectives.Count && i < _chkObjectives.Items.Count; i++)
            {
                _activeSubjectObjectives[i].IsSelected = _chkObjectives.GetItemChecked(i);
            }
        }

        private void AddObjectiveFromInput()
        {
            string text = _txtNewObjective.Text.Trim();
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(_activeObjectiveSubject))
                return;

            int nextNum = _activeSubjectObjectives.Count + 1;
            _activeSubjectObjectives.Add(new LearningObjectiveItem
            {
                ClassroomName = _cmbClassroom.Text.Trim(),
                SubjectName = _activeObjectiveSubject,
                Semester = _cmbSemester.Text.Trim(),
                Code = $"TP.{nextNum}",
                Description = text,
                IsSelected = true
            });

            _txtNewObjective.Clear();
            _chkObjectives.Items.Clear();
            foreach (var obj in _activeSubjectObjectives)
            {
                _chkObjectives.Items.Add($"[{obj.Code}] {obj.Description}", obj.IsSelected);
            }
            RecalculateFocusedSubjectRow(forceOverwriteManual: false);
        }

        private void RemoveSelectedObjective()
        {
            int idx = _chkObjectives.SelectedIndex;
            if (idx < 0 || idx >= _activeSubjectObjectives.Count)
                return;

            _activeSubjectObjectives.RemoveAt(idx);
            _chkObjectives.Items.Clear();
            foreach (var obj in _activeSubjectObjectives)
            {
                _chkObjectives.Items.Add($"[{obj.Code}] {obj.Description}", obj.IsSelected);
            }
            RecalculateFocusedSubjectRow(forceOverwriteManual: false);
        }

        private void SaveObjectivesToDb()
        {
            if (string.IsNullOrEmpty(_activeObjectiveSubject))
                return;

            try
            {
                SyncObjectivesSelectionFromUi();
                _repository.SaveObjectives(
                    _cmbClassroom.Text.Trim(),
                    _activeObjectiveSubject,
                    _cmbSemester.Text.Trim(),
                    _activeSubjectObjectives);
                SetStatus($"Tujuan Pembelajaran (TP) untuk mapel '{_activeObjectiveSubject}' berhasil disimpan.", false);
            }
            catch (Exception ex)
            {
                SetStatus($"Gagal menyimpan TP: {ex.Message}", true);
            }
        }

        private void RecalculateFocusedSubjectRow(bool forceOverwriteManual)
        {
            int idx = _dgvSubjects.CurrentCell?.RowIndex ?? -1;
            if (idx < 0 || idx >= _subjectRowsBinding.Count)
                return;

            _isUpdatingCells = true;
            try
            {
                _descriptionGenerator.ApplyAutoEvaluation(
                    _subjectRowsBinding[idx],
                    _activeSubjectObjectives,
                    _numKktp.Value,
                    forceOverwriteManual);
                _dgvSubjects.InvalidateRow(idx);
            }
            finally
            {
                _isUpdatingCells = false;
            }
        }

        private void RecalculateAllSubjectsForSelectedStudent(bool forceOverwriteManual)
        {
            if (_subjectRowsBinding.Count == 0)
                return;

            string cls = _cmbClassroom.Text.Trim();
            string sem = _cmbSemester.Text.Trim();

            _isUpdatingCells = true;
            try
            {
                foreach (var row in _subjectRowsBinding)
                {
                    var tps = string.Equals(row.SubjectName, _activeObjectiveSubject, StringComparison.OrdinalIgnoreCase)
                        ? _activeSubjectObjectives
                        : _repository.LoadObjectives(cls, row.SubjectName, sem);

                    _descriptionGenerator.ApplyAutoEvaluation(row, tps, _numKktp.Value, forceOverwriteManual);
                }
                _dgvSubjects.Refresh();
            }
            finally
            {
                _isUpdatingCells = false;
            }
        }

        private void DgvSubjects_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
        {
            if (_isUpdatingCells || e.RowIndex < 0 || e.RowIndex >= _subjectRowsBinding.Count)
                return;

            var row = _subjectRowsBinding[e.RowIndex];
            string colName = _dgvSubjects.Columns[e.ColumnIndex].Name;

            if (colName == "ColFinalScore")
            {
                _isUpdatingCells = true;
                try
                {
                    var tps = _repository.LoadObjectives(_cmbClassroom.Text.Trim(), row.SubjectName, _cmbSemester.Text.Trim());
                    _descriptionGenerator.ApplyAutoEvaluation(row, tps, _numKktp.Value, forceOverwriteManual: false);
                    _dgvSubjects.InvalidateRow(e.RowIndex);
                }
                finally
                {
                    _isUpdatingCells = false;
                }
            }
            else if (colName == "ColCombinedDescription")
            {
                row.IsDescriptionManuallyEdited = !string.IsNullOrWhiteSpace(row.CombinedReportDescription);
            }
        }

        private void DgvSubjects_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _subjectRowsBinding.Count)
                return;

            var row = _subjectRowsBinding[e.RowIndex];
            string colName = _dgvSubjects.Columns[e.ColumnIndex].Name;

            if (colName == "ColFinalScore" || colName == "ColPredicate")
            {
                if (!row.FinalScore.HasValue)
                {
                    e.CellStyle!.BackColor = Color.White;
                    e.CellStyle.ForeColor = ColorTextDark;
                }
                else if (row.FinalScore.Value < _numKktp.Value)
                {
                    e.CellStyle!.BackColor = ColorBelowKktpBg;
                    e.CellStyle.ForeColor = Color.DarkRed;
                }
                else
                {
                    e.CellStyle!.BackColor = ColorPassedKktpBg;
                    e.CellStyle.ForeColor = Color.DarkGreen;
                }
            }
        }

        private void PasteScoresFromClipboard()
        {
            if (_subjectRowsBinding.Count == 0)
                return;

            CommitGridEdits();
            string clipText = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(clipText))
            {
                SetStatus("Clipboard kosong. Salin kolom nilai dari Excel terlebih dahulu.", true);
                return;
            }

            int startRow = _dgvSubjects.CurrentCell?.RowIndex ?? 0;
            var lines = clipText
                .Replace("\r\n", "\n")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries);

            _isUpdatingCells = true;
            int pastedCount = 0;
            try
            {
                for (int i = 0; i < lines.Length && (startRow + i) < _subjectRowsBinding.Count; i++)
                {
                    string firstCell = lines[i].Split('\t')[0].Trim().Replace(',', '.');
                    if (decimal.TryParse(firstCell, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal val))
                    {
                        var row = _subjectRowsBinding[startRow + i];
                        row.FinalScore = Math.Clamp(val, 0m, 100m);
                        var tps = _repository.LoadObjectives(_cmbClassroom.Text.Trim(), row.SubjectName, _cmbSemester.Text.Trim());
                        _descriptionGenerator.ApplyAutoEvaluation(row, tps, _numKktp.Value, forceOverwriteManual: false);
                        pastedCount++;
                    }
                }
                _dgvSubjects.Refresh();
                SetStatus($"Berhasil menempel {pastedCount} nilai mata pelajaran dari Excel.", false);
            }
            finally
            {
                _isUpdatingCells = false;
            }
        }

        private StudentHomeroomSummary ReadHomeroomSummaryFromUi(StudentListItem student)
        {
            return new StudentHomeroomSummary
            {
                StudentLocalId = student.StudentId,
                StudentName = student.FullName,
                Nis = student.Nis,
                Nisn = student.Nisn,
                Phase = string.IsNullOrWhiteSpace(_txtPhase.Text) ? "B" : _txtPhase.Text.Trim(),
                CoCurricularNote = _txtCoCurricular.Text.Trim(),
                Extracurricular1Name = _txtEx1Name.Text.Trim(),
                Extracurricular1Desc = _txtEx1Desc.Text.Trim(),
                Extracurricular2Name = _txtEx2Name.Text.Trim(),
                Extracurricular2Desc = _txtEx2Desc.Text.Trim(),
                SickDays = int.TryParse(_txtSickDays.Text.Trim(), out int s) ? s : null,
                PermissionDays = int.TryParse(_txtPermDays.Text.Trim(), out int p) ? p : null,
                AbsentDays = int.TryParse(_txtAbsentDays.Text.Trim(), out int a) ? a : null,
                HomeroomNote = _txtHomeroomNote.Text.Trim()
            };
        }

        private void SaveSelectedStudentAllSubjects(bool silent)
        {
            if (_selectedStudent == null)
            {
                if (!silent)
                    SetStatus("Pilih siswa terlebih dahulu di panel kiri.", true);
                return;
            }

            CommitGridEdits();
            RecalculateAllSubjectsForSelectedStudent(forceOverwriteManual: false);

            try
            {
                string cls = _cmbClassroom.Text.Trim();
                string year = _cmbAcademicYear.Text.Trim();
                string sem = _cmbSemester.Text.Trim();

                if (!string.IsNullOrEmpty(_activeObjectiveSubject))
                {
                    SyncObjectivesSelectionFromUi();
                    _repository.SaveObjectives(cls, _activeObjectiveSubject, sem, _activeSubjectObjectives);
                }

                int count = _repository.SaveStudentAllSubjects(
                    cls,
                    year,
                    sem,
                    _selectedStudent.StudentId,
                    _selectedStudent.Nis,
                    _selectedStudent.Nisn,
                    _selectedStudent.FullName,
                    _subjectRowsBinding,
                    createBackupFirst: !silent);

                var summary = ReadHomeroomSummaryFromUi(_selectedStudent);
                _repository.SaveHomeroomSummary(cls, year, sem, summary);

                if (!silent)
                {
                    LoadClassroomStudentList(keepSelection: true);
                    SetStatus($"Tersimpan! {count} mapel bernilai + Kokurikuler & Ekskul milik '{_selectedStudent.FullName}' siap dicetak.", false);
                }
            }
            catch (Exception ex)
            {
                SetStatus($"Gagal menyimpan data rapor: {ex.Message}", true);
                if (!silent)
                {
                    MessageBox.Show(this, $"Gagal menyimpan nilai rapor ke database:\n{ex.Message}", "Error Simpan", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private OfficialStudentReportPackage BuildLivePackageForSelectedStudent()
        {
            CommitGridEdits();
            RecalculateAllSubjectsForSelectedStudent(forceOverwriteManual: false);

            var student = _selectedStudent!;
            string cls = _cmbClassroom.Text.Trim();
            string year = _cmbAcademicYear.Text.Trim();
            string sem = _cmbSemester.Text.Trim();

            var schoolMeta = _repository.LoadSchoolMetadata();
            var summary = ReadHomeroomSummaryFromUi(student);

            schoolMeta.ClassroomName = cls;
            schoolMeta.AcademicYear = year;
            schoolMeta.SemesterNumber = sem.Equals("Genap", StringComparison.OrdinalIgnoreCase) ? "2" : "1";
            schoolMeta.Phase = summary.Phase;

            var mandatory = new List<OfficialReportSubjectLine>();
            var elective = new List<OfficialReportSubjectLine>();
            int wNo = 1;
            int pNo = 1;

            foreach (var row in _subjectRowsBinding)
            {
                if (!row.FinalScore.HasValue)
                    continue;

                var line = new OfficialReportSubjectLine
                {
                    SubjectName = row.SubjectName,
                    Category = row.SubjectCategory,
                    FinalScore = row.FinalScore,
                    CompetencyDescription = row.CombinedReportDescription
                };

                if (row.SubjectCategory == ReportSubjectCategory.Pilihan)
                {
                    line.OrderNo = pNo++;
                    elective.Add(line);
                }
                else
                {
                    line.OrderNo = wNo++;
                    mandatory.Add(line);
                }
            }

            return new OfficialStudentReportPackage
            {
                Metadata = schoolMeta,
                StudentName = student.FullName,
                Nis = student.Nis,
                Nisn = student.Nisn,
                MandatorySubjects = mandatory,
                ElectiveSubjects = elective,
                CoCurricularNote = summary.CoCurricularNote,
                Extracurriculars = new List<OfficialReportExtracurricularLine>
                {
                    new() { No = 1, ActivityName = summary.Extracurricular1Name, Description = summary.Extracurricular1Desc },
                    new() { No = 2, ActivityName = summary.Extracurricular2Name, Description = summary.Extracurricular2Desc }
                },
                SickDays = summary.SickDays,
                PermissionDays = summary.PermissionDays,
                AbsentDays = summary.AbsentDays,
                HomeroomNote = summary.HomeroomNote
            };
        }

        private void OpenStudentPickerDialog()
        {
            var allMaster = _repository.GetAllMasterStudents();
            if (allMaster.Count == 0)
            {
                SetStatus("Data Siswa di database masih kosong. Silakan tambahkan siswa di menu Data Siswa terlebih dahulu.", true);
                return;
            }

            using var dlg = new Form
            {
                Text = $"Pilih Siswa dari Menu Data Siswa — Kelas {_cmbClassroom.Text}",
                Size = new Size(640, 520),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = ColorWarmCream,
                Font = new Font("Segoe UI", 9.5f)
            };

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12)
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var lblInfo = new Label
            {
                Text = "Centang siswa yang ingin ditambahkan ke daftar kelas ini:",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = ColorAubergine,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            var txtSearch = new TextBox
            {
                Dock = DockStyle.Top,
                PlaceholderText = "Cari nama siswa, NISN, atau kelas...",
                Margin = new Padding(0, 0, 0, 6)
            };

            var chkList = new CheckedListBox
            {
                Dock = DockStyle.Fill,
                CheckOnClick = true,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            var displayed = new List<(int StudentId, string Nis, string Nisn, string FullName, string EnrolledClassroom)>();

            void Populate(string filter)
            {
                chkList.Items.Clear();
                displayed.Clear();
                foreach (var st in allMaster)
                {
                    if (!string.IsNullOrWhiteSpace(filter) &&
                        !st.FullName.Contains(filter, StringComparison.OrdinalIgnoreCase) &&
                        !st.Nisn.Contains(filter, StringComparison.OrdinalIgnoreCase) &&
                        !st.EnrolledClassroom.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    displayed.Add(st);
                    string clsTag = string.IsNullOrWhiteSpace(st.EnrolledClassroom) ? "Belum ada kelas" : $"Kelas {st.EnrolledClassroom}";
                    string nisnTag = string.IsNullOrWhiteSpace(st.Nisn) ? "-" : st.Nisn;
                    bool exists = _allClassStudents.Any(x => string.Equals(x.FullName, st.FullName, StringComparison.OrdinalIgnoreCase));
                    chkList.Items.Add($"{st.FullName}  |  NISN: {nisnTag}  |  ({clsTag})", exists);
                }
            }

            txtSearch.TextChanged += (_, _) => Populate(txtSearch.Text.Trim());
            Populate(string.Empty);

            var btnRow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Margin = new Padding(0, 8, 0, 0)
            };

            var btnApply = CreateStyledButton("Tambahkan ke Kelas Ini", ColorUbuntuOrange, Color.White);
            btnApply.Click += (_, _) =>
            {
                int totalSubjects = _repository.GetConfiguredSubjectNames().Count;
                string? lastAdded = null;
                for (int i = 0; i < chkList.Items.Count; i++)
                {
                    if (!chkList.GetItemChecked(i))
                        continue;

                    var st = displayed[i];
                    if (_allClassStudents.Any(x => string.Equals(x.FullName, st.FullName, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    _allClassStudents.Add(new StudentListItem
                    {
                        StudentId = st.StudentId,
                        Nis = st.Nis,
                        Nisn = st.Nisn,
                        FullName = st.FullName,
                        GradedSubjectCount = 0,
                        TotalSubjectCount = totalSubjects
                    });
                    lastAdded = st.FullName;
                }

                _allClassStudents = _allClassStudents.OrderBy(s => s.FullName, StringComparer.OrdinalIgnoreCase).ToList();
                ApplyStudentSearchFilter(lastAdded);
                dlg.Close();
            };

            btnRow.Controls.Add(btnApply);
            layout.Controls.Add(lblInfo, 0, 0);
            layout.Controls.Add(txtSearch, 0, 1);
            layout.Controls.Add(chkList, 0, 2);
            layout.Controls.Add(btnRow, 0, 3);

            dlg.Controls.Add(layout);
            dlg.ShowDialog(this);
        }

        private void OpenSchoolMetadataDialog()
        {
            var meta = _repository.LoadSchoolMetadata();

            using var dlg = new Form
            {
                Text = "Profil Sekolah & Tanda Tangan Rapor Resmi",
                Size = new Size(560, 440),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = ColorWarmCream,
                Font = new Font("Segoe UI", 9.5f)
            };

            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 9,
                Padding = new Padding(16)
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36f));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64f));

            var txtSchoolName = new TextBox { Dock = DockStyle.Fill, Text = meta.SchoolName };
            var txtSchoolAddr = new TextBox { Dock = DockStyle.Fill, Text = meta.SchoolAddress };
            var txtPhase = new TextBox { Dock = DockStyle.Fill, Text = meta.Phase };
            var txtIssueDate = new TextBox { Dock = DockStyle.Fill, Text = meta.IssuePlaceAndDate };
            var txtHrName = new TextBox { Dock = DockStyle.Fill, Text = meta.HomeroomTeacherName };
            var txtHrNip = new TextBox { Dock = DockStyle.Fill, Text = meta.HomeroomTeacherNip };
            var txtPrName = new TextBox { Dock = DockStyle.Fill, Text = meta.PrincipalName };
            var txtPrNip = new TextBox { Dock = DockStyle.Fill, Text = meta.PrincipalNip };

            void AddRow(int r, string label, Control ctrl)
            {
                panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                panel.Controls.Add(new Label { Text = label, AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold), Margin = new Padding(0, 6, 8, 6) }, 0, r);
                ctrl.Margin = new Padding(0, 3, 0, 6);
                panel.Controls.Add(ctrl, 1, r);
            }

            AddRow(0, "Nama Sekolah", txtSchoolName);
            AddRow(1, "Alamat Sekolah", txtSchoolAddr);
            AddRow(2, "Fase Default", txtPhase);
            AddRow(3, "Tempat & Tanggal Rapor", txtIssueDate);
            AddRow(4, "Nama Wali Kelas", txtHrName);
            AddRow(5, "NIP Wali Kelas", txtHrNip);
            AddRow(6, "Nama Kepala Sekolah", txtPrName);
            AddRow(7, "NIP Kepala Sekolah", txtPrNip);

            var btnSave = CreateStyledButton("Simpan Profil & Tanda Tangan", ColorUbuntuOrange, Color.White);
            btnSave.Click += (_, _) =>
            {
                meta.SchoolName = txtSchoolName.Text.Trim();
                meta.SchoolAddress = txtSchoolAddr.Text.Trim();
                meta.Phase = txtPhase.Text.Trim();
                meta.IssuePlaceAndDate = txtIssueDate.Text.Trim();
                meta.HomeroomTeacherName = txtHrName.Text.Trim();
                meta.HomeroomTeacherNip = txtHrNip.Text.Trim();
                meta.PrincipalName = txtPrName.Text.Trim();
                meta.PrincipalNip = txtPrNip.Text.Trim();

                _repository.SaveSchoolMetadata(meta);
                dlg.DialogResult = DialogResult.OK;
                dlg.Close();
            };

            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(btnSave, 1, 8);

            dlg.Controls.Add(panel);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                SetStatus("Profil Sekolah & Tanda Tangan Rapor berhasil diperbarui.", false);
            }
        }

        private void ExportReportForSelectedStudent()
        {
            if (_selectedStudent == null)
            {
                SetStatus("Pilih siswa terlebih dahulu di panel kiri.", true);
                return;
            }

            var livePkg = BuildLivePackageForSelectedStudent();
            SaveSelectedStudentAllSubjects(silent: true);

            string safeName = SanitizeFileName($"Rapor_{_selectedStudent.FullName}");
            ExecuteExportDialog(safeName, new List<OfficialStudentReportPackage> { livePkg });
        }

        private void ExportReportForWholeClass()
        {
            if (_allClassStudents.Count == 0)
            {
                SetStatus("Daftar siswa pada kelas ini masih kosong.", true);
                return;
            }

            OfficialStudentReportPackage? currentLivePkg = _selectedStudent != null
                ? BuildLivePackageForSelectedStudent()
                : null;

            SaveSelectedStudentAllSubjects(silent: true);

            string cls = _cmbClassroom.Text.Trim();
            string year = _cmbAcademicYear.Text.Trim();
            string sem = _cmbSemester.Text.Trim();

            var packages = new List<OfficialStudentReportPackage>();
            foreach (var st in _allClassStudents)
            {
                if (currentLivePkg != null &&
                    string.Equals(st.FullName, currentLivePkg.StudentName, StringComparison.OrdinalIgnoreCase))
                {
                    packages.Add(currentLivePkg);
                }
                else
                {
                    packages.Add(_repository.BuildStudentReportPackage(
                        cls,
                        year,
                        sem,
                        st.FullName,
                        st.Nis,
                        st.Nisn));
                }
            }

            string safeName = SanitizeFileName($"Rapor_Lengkap_Kelas_{cls}_Sem_{sem}");
            ExecuteExportDialog(safeName, packages);
        }

        private void ExecuteExportDialog(string defaultFileName, List<OfficialStudentReportPackage> packages)
        {
            using var sfd = new SaveFileDialog
            {
                Title = "Simpan Laporan Hasil Belajar (Rapor Resmi)",
                FileName = defaultFileName,
                Filter = "Dokumen PDF (*.pdf)|*.pdf|Dokumen Word (*.docx)|*.docx",
                DefaultExt = "pdf",
                AddExtension = true
            };

            if (sfd.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                string ext = Path.GetExtension(sfd.FileName).ToLowerInvariant();
                if (ext == ".docx")
                {
                    _exportService.ExportToWord(sfd.FileName, packages);
                }
                else
                {
                    _exportService.ExportToPdf(sfd.FileName, packages);
                }

                SetStatus($"Rapor berhasil diekspor ke: {sfd.FileName}", false);

                var openConfirm = MessageBox.Show(
                    this,
                    $"Dokumen Laporan Hasil Belajar berhasil dibuat:\n{sfd.FileName}\n\nApakah Anda ingin membuka file hasil cetak sekarang?",
                    "Ekspor Rapor Berhasil",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information);

                if (openConfirm == DialogResult.Yes)
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = sfd.FileName,
                        UseShellExecute = true
                    });
                }
            }
            catch (Exception ex)
            {
                SetStatus($"Gagal mengekspor dokumen rapor: {ex.Message}", true);
                MessageBox.Show(this, $"Terjadi kesalahan saat membuat dokumen rapor:\n{ex.Message}", "Error Ekspor", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string SanitizeFileName(string raw)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                raw = raw.Replace(c, '_');
            }
            return raw.Replace(' ', '_');
        }

        private void SetStatus(string message, bool isError)
        {
            _lblStatusInfo.Text = message;
            _lblStatusInfo.ForeColor = isError ? Color.DarkRed : ColorTextDark;
        }

        private static Label CreateBoldCaption(string text)
        {
            return new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = ColorTextDark,
                AutoSize = true,
                Margin = new Padding(0, 0, 6, 2)
            };
        }

        private static Button CreateStyledButton(string text, Color backColor, Color foreColor)
        {
            var btn = new Button
            {
                Text = text,
                BackColor = backColor,
                ForeColor = foreColor,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 4, 10, 4),
                Margin = new Padding(0, 0, 6, 4)
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private static void DrawCardBorder(object? sender, PaintEventArgs e)
        {
            if (sender is Control ctrl)
            {
                using var pen = new Pen(ColorBorderMuted, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, ctrl.Width - 1, ctrl.Height - 1);
            }
        }
    }
}