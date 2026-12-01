using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;

namespace HK92.Desktop.Controls;

public sealed class PrintExportControl : UserControl
{
    private static readonly Color Aubergine = Color.FromArgb(119, 33, 111);
    private static readonly Color Orange = Color.FromArgb(233, 84, 32);
    private static readonly Color CanvasColor = Color.FromArgb(247, 246, 244);
    private static readonly Color TextColor = Color.FromArgb(51, 51, 51);
    private static readonly Color MutedTextColor = Color.FromArgb(112, 107, 103);
    private static readonly Color BorderGray = Color.FromArgb(215, 210, 206);

    private readonly StudentRepository _students;
    private readonly AcademicRepository _academic;
    private readonly GradeRepository _grades;
    private readonly ReportExportService _exportService;

    private int _activeTabIndex;
    private readonly List<Button> _tabButtons = [];

    // Kontrol Kolom Kiri (Pengaturan Cetak & Pratinjau)
    private readonly ComboBox _cmbClassroom = new();
    private readonly Label _lblSubject = new();
    private readonly ComboBox _cmbSubject = new();
    private readonly Label _lblStudent = new();
    private readonly ComboBox _cmbStudent = new();
    private readonly DateTimePicker _dtpPrintDate = new();
    private readonly RadioButton _rbWord = new();
    private readonly RadioButton _rbPdf = new();
    private readonly RadioButton _rbExcel = new();
    private readonly CheckBox _chkAutoOpen = new();
    private readonly Button _btnExport = new();
    private readonly Label _lblStatus = new();

    private readonly Label _lblPreviewTitle = new();
    private readonly Label _lblPreviewSummary = new();
    private readonly DataGridView _gridPreview = new();

    // Kontrol Kolom Kanan (Kop Sekolah)
    private readonly PictureBox _picDinasLogo = new();
    private readonly PictureBox _picSchoolLogo = new();
    private readonly TextBox _txtDinasTitle = new();
    private readonly TextBox _txtSchoolName = new();
    private readonly TextBox _txtSchoolAddress = new();

    private readonly PictureBox _picKopPreviewDinas = new();
    private readonly PictureBox _picKopPreviewSchool = new();
    private readonly Label _lblKopPreviewDinas = new();
    private readonly Label _lblKopPreviewSchool = new();
    private readonly Label _lblKopPreviewAddress = new();

    private string? _dinasLogoPath;
    private string? _schoolLogoPath;
    private bool _isLoadingFilters;

    private sealed class KopSavedConfig
    {
        public string? DinasTitle { get; set; }
        public string? SchoolName { get; set; }
        public string? SchoolAddress { get; set; }
        public string? DinasLogoPath { get; set; }
        public string? SchoolLogoPath { get; set; }
    }

    public PrintExportControl(
        StudentRepository students,
        AcademicRepository academic,
        GradeRepository grades)
    {
        _students = students;
        _academic = academic;
        _grades = grades;
        _exportService = new ReportExportService(academic, grades);

        Dock = DockStyle.Fill;
        BackColor = CanvasColor;

        InitializeLayout();
        LoadKopSettings();
        LoadFilters();
        GridStyleHelper.ApplyToAllGrids(this);
        ApplyPreviewGridStyling();
    }

    private void InitializeLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = CanvasColor,
            Margin = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 1. Baris Tab Jenis Dokumen
        var tabBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = CanvasColor,
            Margin = Padding.Empty,
            Padding = new Padding(0, 0, 0, 6)
        };

        string[] tabs =
        [
            "Rapor Sekolah (Word / PDF)",
            "Daftar Nilai Mapel",
            "Leger Nilai Kelas",
            "Daftar Siswa Remedial"
        ];

        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            var btn = new Button
            {
                Text = tabs[i],
                Height = 36,
                AutoSize = true,
                Padding = new Padding(12, 0, 12, 0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 6, 0),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += (_, _) => SelectTab(index);
            _tabButtons.Add(btn);
            tabBar.Controls.Add(btn);
        }

        root.Controls.Add(tabBar, 0, 0);

        // 2. Area Utama 2 Kolom:
        // Kolom Kiri (100% sisa lebar): Pengaturan Cetak + Pratinjau Nilai
        // Kolom Kanan (368px tetap): Kop Sekolah
        var mainColumns = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = CanvasColor,
            Margin = Padding.Empty
        };
        mainColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        mainColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 368));
        mainColumns.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        mainColumns.Controls.Add(CreateLeftColumn(), 0, 0);
        mainColumns.Controls.Add(CreateRightKopColumn(), 1, 0);

        root.Controls.Add(mainColumns, 0, 1);
        Controls.Add(root);

        UpdateTabAppearance();
    }

    // =========================================================================
    // KOLOM KIRI: PENGATURAN DOKUMEN + PRATINJAU DATA NILAI
    // =========================================================================
    private Control CreateLeftColumn()
    {
        var leftLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = CanvasColor,
            Margin = new Padding(0, 0, 12, 0)
        };
        leftLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 236));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // 1. Kartu Pengaturan Cetak
        var settingsCard = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(14),
            Margin = new Padding(0, 0, 0, 10)
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 4,
            Margin = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Baris 0: Kelas & Peserta Didik/Mapel
        var pClass = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 8, 0), Margin = Padding.Empty };
        pClass.Controls.Add(CreateFieldLabel("Kelas", 0, 0));
        _cmbClassroom.Location = new Point(0, 21);
        _cmbClassroom.Width = 180;
        _cmbClassroom.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _cmbClassroom.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbClassroom.Font = new Font("Segoe UI", 9.5F);
        _cmbClassroom.DisplayMember = "Name";
        _cmbClassroom.ValueMember = "Id";
        _cmbClassroom.SelectedIndexChanged += (_, _) =>
        {
            if (_isLoadingFilters) return;
            LoadStudentFilter();
            RefreshPreview();
        };
        pClass.Controls.Add(_cmbClassroom);

        var pTarget = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 0, 2, 0), Margin = Padding.Empty };
        _lblSubject.Text = "Mata Pelajaran";
        _lblSubject.Location = new Point(6, 0);
        _lblSubject.AutoSize = true;
        _lblSubject.ForeColor = TextColor;
        _lblSubject.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

        _cmbSubject.Location = new Point(6, 21);
        _cmbSubject.Width = 240;
        _cmbSubject.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _cmbSubject.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbSubject.Font = new Font("Segoe UI", 9.5F);
        _cmbSubject.DisplayMember = "Name";
        _cmbSubject.ValueMember = "Id";
        _cmbSubject.SelectedIndexChanged += (_, _) =>
        {
            if (!_isLoadingFilters) RefreshPreview();
        };

        _lblStudent.Text = "Peserta Didik";
        _lblStudent.Location = new Point(6, 0);
        _lblStudent.AutoSize = true;
        _lblStudent.ForeColor = TextColor;
        _lblStudent.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

        _cmbStudent.Location = new Point(6, 21);
        _cmbStudent.Width = 240;
        _cmbStudent.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _cmbStudent.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbStudent.Font = new Font("Segoe UI", 9.5F);
        _cmbStudent.DisplayMember = "Name";
        _cmbStudent.ValueMember = "Id";
        _cmbStudent.SelectedIndexChanged += (_, _) =>
        {
            if (!_isLoadingFilters) RefreshPreview();
        };

        pTarget.Controls.Add(_lblSubject);
        pTarget.Controls.Add(_cmbSubject);
        pTarget.Controls.Add(_lblStudent);
        pTarget.Controls.Add(_cmbStudent);

        grid.Controls.Add(pClass, 0, 0);
        grid.Controls.Add(pTarget, 1, 0);

        // Baris 1: Tanggal Tanda Tangan & Format Dokumen
        var pDate = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 2, 8, 0), Margin = Padding.Empty };
        pDate.Controls.Add(CreateFieldLabel("Tanggal Tanda Tangan", 0, 2));
        _dtpPrintDate.Location = new Point(0, 23);
        _dtpPrintDate.Width = 180;
        _dtpPrintDate.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _dtpPrintDate.Format = DateTimePickerFormat.Short;
        _dtpPrintDate.Font = new Font("Segoe UI", 9.5F);
        _dtpPrintDate.Value = DateTime.Today;
        pDate.Controls.Add(_dtpPrintDate);

        var pFormat = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 2, 0, 0), Margin = Padding.Empty };
        pFormat.Controls.Add(CreateFieldLabel("Format Dokumen", 6, 2));
        var formatFlow = new FlowLayoutPanel
        {
            Location = new Point(4, 23),
            Size = new Size(310, 28),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty
        };
        _rbWord.Text = "Word (.docx)";
        _rbWord.AutoSize = true;
        _rbWord.Font = new Font("Segoe UI", 8.8F);
        _rbWord.Checked = true;
        _rbWord.Margin = new Padding(0, 2, 6, 0);

        _rbPdf.Text = "PDF (.pdf)";
        _rbPdf.AutoSize = true;
        _rbPdf.Font = new Font("Segoe UI", 8.8F);
        _rbPdf.Margin = new Padding(0, 2, 6, 0);

        _rbExcel.Text = "Excel (.xlsx)";
        _rbExcel.AutoSize = true;
        _rbExcel.Font = new Font("Segoe UI", 8.8F);
        _rbExcel.Margin = new Padding(0, 2, 0, 0);

        formatFlow.Controls.Add(_rbWord);
        formatFlow.Controls.Add(_rbPdf);
        formatFlow.Controls.Add(_rbExcel);
        pFormat.Controls.Add(formatFlow);

        grid.Controls.Add(pDate, 0, 1);
        grid.Controls.Add(pFormat, 1, 1);

        // Baris 2: Checkbox buka otomatis
        _chkAutoOpen.Text = "Buka file otomatis setelah selesai disimpan";
        _chkAutoOpen.AutoSize = true;
        _chkAutoOpen.Checked = true;
        _chkAutoOpen.ForeColor = MutedTextColor;
        _chkAutoOpen.Font = new Font("Segoe UI", 8.8F);
        _chkAutoOpen.Margin = new Padding(0, 4, 0, 0);
        grid.SetColumnSpan(_chkAutoOpen, 2);
        grid.Controls.Add(_chkAutoOpen, 0, 2);

        // Baris 3: Tombol Simpan & Cetak + Status
        var actionFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0, 4, 0, 0)
        };
        _btnExport.Text = "Simpan && Cetak Dokumen";
        _btnExport.Size = new Size(210, 36);
        _btnExport.BackColor = Aubergine;
        _btnExport.ForeColor = Color.White;
        _btnExport.FlatStyle = FlatStyle.Flat;
        _btnExport.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _btnExport.Cursor = Cursors.Hand;
        _btnExport.FlatAppearance.BorderSize = 0;
        _btnExport.Click += OnExportClicked;

        _lblStatus.Text = string.Empty;
        _lblStatus.AutoSize = true;
        _lblStatus.ForeColor = MutedTextColor;
        _lblStatus.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);
        _lblStatus.Margin = new Padding(10, 9, 0, 0);

        actionFlow.Controls.Add(_btnExport);
        actionFlow.Controls.Add(_lblStatus);
        grid.SetColumnSpan(actionFlow, 2);
        grid.Controls.Add(actionFlow, 0, 3);

        settingsCard.Controls.Add(grid);
        leftLayout.Controls.Add(settingsCard, 0, 0);

        // 2. Kartu Pratinjau Data Nilai
        var previewCard = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(14),
            Margin = Padding.Empty
        };
        previewCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        previewCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        previewCard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var previewHeader = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        _lblPreviewTitle.Text = "Pratinjau Data Rapor";
        _lblPreviewTitle.Location = new Point(0, 0);
        _lblPreviewTitle.AutoSize = true;
        _lblPreviewTitle.UseMnemonic = false;
        _lblPreviewTitle.ForeColor = TextColor;
        _lblPreviewTitle.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);

        _lblPreviewSummary.Text = "Memuat data...";
        _lblPreviewSummary.Location = new Point(0, 22);
        _lblPreviewSummary.AutoSize = true;
        _lblPreviewSummary.UseMnemonic = false;
        _lblPreviewSummary.ForeColor = Aubergine;
        _lblPreviewSummary.Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);

        previewHeader.Controls.Add(_lblPreviewTitle);
        previewHeader.Controls.Add(_lblPreviewSummary);
        previewCard.Controls.Add(previewHeader, 0, 0);

        _gridPreview.Dock = DockStyle.Fill;
        _gridPreview.ReadOnly = true;
        _gridPreview.AllowUserToAddRows = false;
        _gridPreview.AllowUserToDeleteRows = false;
        _gridPreview.AllowUserToResizeRows = false;
        _gridPreview.RowHeadersVisible = false;
        _gridPreview.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _gridPreview.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        previewCard.Controls.Add(_gridPreview, 0, 1);

        leftLayout.Controls.Add(previewCard, 0, 1);
        return leftLayout;
    }

    // =========================================================================
    // KOLOM KANAN: KOP SEKOLAH (LOGO DINAS, LOGO SEKOLAH, NAMA & ALAMAT)
    // =========================================================================
    private Control CreateRightKopColumn()
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(14),
            Margin = Padding.Empty,
            AutoScroll = true
        };

        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 1,
            RowCount = 10,
            AutoSize = true,
            Margin = Padding.Empty
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        int r = 0;
        stack.Controls.Add(new Label
        {
            Text = "Kop Sekolah",
            AutoSize = true,
            UseMnemonic = false,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 2)
        }, 0, r++);

        stack.Controls.Add(new Label
        {
            Text = "Atur logo dan identitas kop yang akan dicetak pada Rapor & Laporan.",
            Dock = DockStyle.Top,
            Height = 32,
            UseMnemonic = false,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 8.3F),
            Margin = new Padding(0, 0, 0, 8)
        }, 0, r++);

        // Kotak Logo Dinas Pendidikan & Logo Sekolah berdampingan secara responsif
        var logoGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 1,
            Height = 148,
            Margin = new Padding(0, 0, 0, 8)
        };
        logoGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        logoGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        logoGrid.Controls.Add(CreateLogoPickerBox(
            "Logo Dinas Pendidikan",
            _picDinasLogo,
            () => BrowseLogo(isDinas: true),
            () => ClearLogo(isDinas: true),
            rightMargin: 4), 0, 0);

        logoGrid.Controls.Add(CreateLogoPickerBox(
            "Logo Sekolah",
            _picSchoolLogo,
            () => BrowseLogo(isDinas: false),
            () => ClearLogo(isDinas: false),
            rightMargin: 0), 1, 0);

        stack.Controls.Add(logoGrid, 0, r++);

        // Nama Instansi / Dinas
        stack.Controls.Add(CreateFieldLabel("Nama Instansi / Dinas", 0, 0), 0, r++);
        _txtDinasTitle.Dock = DockStyle.Top;
        _txtDinasTitle.Font = new Font("Segoe UI", 9.2F);
        _txtDinasTitle.Margin = new Padding(0, 2, 0, 8);
        _txtDinasTitle.TextChanged += (_, _) => OnKopFieldChanged();
        stack.Controls.Add(_txtDinasTitle, 0, r++);

        // Nama Sekolah
        stack.Controls.Add(CreateFieldLabel("Nama Sekolah", 0, 0), 0, r++);
        _txtSchoolName.Dock = DockStyle.Top;
        _txtSchoolName.Font = new Font("Segoe UI", 9.2F);
        _txtSchoolName.Margin = new Padding(0, 2, 0, 8);
        _txtSchoolName.TextChanged += (_, _) => OnKopFieldChanged();
        stack.Controls.Add(_txtSchoolName, 0, r++);

        // Alamat Sekolah
        stack.Controls.Add(CreateFieldLabel("Alamat Sekolah", 0, 0), 0, r++);
        _txtSchoolAddress.Dock = DockStyle.Top;
        _txtSchoolAddress.Height = 48;
        _txtSchoolAddress.Multiline = true;
        _txtSchoolAddress.Font = new Font("Segoe UI", 9.2F);
        _txtSchoolAddress.Margin = new Padding(0, 2, 0, 10);
        _txtSchoolAddress.TextChanged += (_, _) => OnKopFieldChanged();
        stack.Controls.Add(_txtSchoolAddress, 0, r++);

        // Pratinjau Mini Kop Surat
        stack.Controls.Add(CreateFieldLabel("Pratinjau Kop Dokumen", 0, 0), 0, r++);
        var kopPreviewOuter = new Panel
        {
            Dock = DockStyle.Top,
            Height = 92,
            BackColor = Color.FromArgb(250, 250, 250),
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(6),
            Margin = new Padding(0, 3, 0, 0)
        };

        var kopGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 70,
            ColumnCount = 3,
            RowCount = 1,
            Margin = Padding.Empty
        };
        kopGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        kopGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        kopGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));

        _picKopPreviewDinas.Dock = DockStyle.Fill;
        _picKopPreviewDinas.SizeMode = PictureBoxSizeMode.Zoom;

        _picKopPreviewSchool.Dock = DockStyle.Fill;
        _picKopPreviewSchool.SizeMode = PictureBoxSizeMode.Zoom;

        var kopTextStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty
        };
        kopTextStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        kopTextStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 16));
        kopTextStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        kopTextStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblKopPreviewDinas.Dock = DockStyle.Fill;
        _lblKopPreviewDinas.UseMnemonic = false;
        _lblKopPreviewDinas.TextAlign = ContentAlignment.MiddleCenter;
        _lblKopPreviewDinas.Font = new Font("Arial", 7F, FontStyle.Bold);
        _lblKopPreviewDinas.ForeColor = TextColor;

        _lblKopPreviewSchool.Dock = DockStyle.Fill;
        _lblKopPreviewSchool.UseMnemonic = false;
        _lblKopPreviewSchool.TextAlign = ContentAlignment.MiddleCenter;
        _lblKopPreviewSchool.Font = new Font("Arial", 8.5F, FontStyle.Bold);
        _lblKopPreviewSchool.ForeColor = Color.Black;

        _lblKopPreviewAddress.Dock = DockStyle.Fill;
        _lblKopPreviewAddress.UseMnemonic = false;
        _lblKopPreviewAddress.TextAlign = ContentAlignment.TopCenter;
        _lblKopPreviewAddress.Font = new Font("Arial", 6.8F);
        _lblKopPreviewAddress.ForeColor = MutedTextColor;

        kopTextStack.Controls.Add(_lblKopPreviewDinas, 0, 0);
        kopTextStack.Controls.Add(_lblKopPreviewSchool, 0, 1);
        kopTextStack.Controls.Add(_lblKopPreviewAddress, 0, 2);

        kopGrid.Controls.Add(_picKopPreviewDinas, 0, 0);
        kopGrid.Controls.Add(kopTextStack, 1, 0);
        kopGrid.Controls.Add(_picKopPreviewSchool, 2, 0);

        var doubleLine = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 3,
            BackColor = Color.Black
        };

        kopPreviewOuter.Controls.Add(kopGrid);
        kopPreviewOuter.Controls.Add(doubleLine);
        stack.Controls.Add(kopPreviewOuter, 0, r++);

        card.Controls.Add(stack);
        return card;
    }

    private static TableLayoutPanel CreateLogoPickerBox(
        string title,
        PictureBox pictureBox,
        Action onBrowse,
        Action onClear,
        int rightMargin)
    {
        var box = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
            BackColor = Color.FromArgb(250, 249, 248),
            Padding = new Padding(4),
            Margin = new Padding(0, 0, rightMargin, 0)
        };
        box.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        box.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        box.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        box.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        var lbl = new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            UseMnemonic = false,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
            ForeColor = TextColor,
            Margin = Padding.Empty
        };

        pictureBox.Dock = DockStyle.Fill;
        pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
        pictureBox.BackColor = Color.White;
        pictureBox.Margin = new Padding(18, 2, 18, 2);

        var btnRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        btnRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

        var btnBrowse = new Button
        {
            Text = "Import",
            Dock = DockStyle.Fill,
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 7.8F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 2, 0)
        };
        btnBrowse.FlatAppearance.BorderSize = 0;
        btnBrowse.Click += (_, _) => onBrowse();

        var btnClear = new Button
        {
            Text = "Hapus",
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(230, 226, 223),
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 7.8F),
            Cursor = Cursors.Hand,
            Margin = new Padding(2, 0, 0, 0)
        };
        btnClear.FlatAppearance.BorderSize = 0;
        btnClear.Click += (_, _) => onClear();

        btnRow.Controls.Add(btnBrowse, 0, 0);
        btnRow.Controls.Add(btnClear, 1, 0);

        box.Controls.Add(lbl, 0, 0);
        box.Controls.Add(pictureBox, 0, 1);
        box.Controls.Add(btnRow, 0, 2);
        return box;
    }

    private static Label CreateFieldLabel(string text, int x, int y) => new()
    {
        Text = text,
        Location = new Point(x, y),
        AutoSize = true,
        UseMnemonic = false,
        ForeColor = TextColor,
        Font = new Font("Segoe UI", 8.8F, FontStyle.Bold)
    };

    // =========================================================================
    // STYLING TABEL PRATINJAU AGAR HEADER & KOLOM TIDAK SALING TINDIH
    // =========================================================================
    private void ApplyPreviewGridStyling()
    {
        _gridPreview.EnableHeadersVisualStyles = false;
        _gridPreview.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _gridPreview.ColumnHeadersHeight = 36;
        _gridPreview.RowTemplate.Height = 30;

        _gridPreview.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);
        _gridPreview.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
        _gridPreview.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        _gridPreview.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 4, 6, 4);

        _gridPreview.DefaultCellStyle.Font = new Font("Segoe UI", 8.8F, FontStyle.Regular);
        _gridPreview.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
        _gridPreview.DefaultCellStyle.Padding = new Padding(6, 2, 6, 2);
    }

    private static void ConfigureFixedSmallColumn(DataGridViewColumn? col, int width, bool center = true)
    {
        if (col is null) return;
        col.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
        col.Width = width;
        col.MinimumWidth = width;
        if (center)
        {
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
    }

    private static void ConfigureFillColumn(DataGridViewColumn? col, float fillWeight, int minWidth, bool center = false)
    {
        if (col is null) return;
        col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        col.FillWeight = fillWeight;
        col.MinimumWidth = minWidth;
        if (center)
        {
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
    }

    // =========================================================================
    // MANAJEMEN LOGO & PENYIMPANAN KOP SEKOLAH
    // =========================================================================
    private static string GetKopStorageDirectory()
    {
        string dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HK92",
            "KopSekolah");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string GetKopConfigFilePath() =>
        Path.Combine(GetKopStorageDirectory(), "kop_config.json");

    private void LoadKopSettings()
    {
        var profile = _academic.GetSchoolProfile();
        KopSavedConfig? saved = null;

        try
        {
            string configPath = GetKopConfigFilePath();
            if (File.Exists(configPath))
            {
                saved = JsonSerializer.Deserialize<KopSavedConfig>(File.ReadAllText(configPath));
            }
        }
        catch
        {
            // Abaikan jika file konfigurasi belum ada atau rusak
        }

        _isLoadingFilters = true;
        try
        {
            _txtDinasTitle.Text = !string.IsNullOrWhiteSpace(saved?.DinasTitle)
                ? saved.DinasTitle
                : "DINAS PENDIDIKAN";

            _txtSchoolName.Text = !string.IsNullOrWhiteSpace(saved?.SchoolName)
                ? saved.SchoolName
                : (string.IsNullOrWhiteSpace(profile.SchoolName) ? "NAMA SEKOLAH" : profile.SchoolName);

            _txtSchoolAddress.Text = !string.IsNullOrWhiteSpace(saved?.SchoolAddress)
                ? saved.SchoolAddress
                : profile.Address;

            if (!string.IsNullOrWhiteSpace(saved?.DinasLogoPath) && File.Exists(saved.DinasLogoPath))
            {
                _dinasLogoPath = saved.DinasLogoPath;
                ApplyImageToPictureBoxes(_dinasLogoPath, _picDinasLogo, _picKopPreviewDinas);
            }

            if (!string.IsNullOrWhiteSpace(saved?.SchoolLogoPath) && File.Exists(saved.SchoolLogoPath))
            {
                _schoolLogoPath = saved.SchoolLogoPath;
                ApplyImageToPictureBoxes(_schoolLogoPath, _picSchoolLogo, _picKopPreviewSchool);
            }
        }
        finally
        {
            _isLoadingFilters = false;
        }

        UpdateKopPreviewText();
    }

    private void SaveKopSettings()
    {
        if (_isLoadingFilters) return;

        try
        {
            var cfg = new KopSavedConfig
            {
                DinasTitle = _txtDinasTitle.Text.Trim(),
                SchoolName = _txtSchoolName.Text.Trim(),
                SchoolAddress = _txtSchoolAddress.Text.Trim(),
                DinasLogoPath = _dinasLogoPath,
                SchoolLogoPath = _schoolLogoPath
            };
            File.WriteAllText(GetKopConfigFilePath(), JsonSerializer.Serialize(cfg));
        }
        catch
        {
            // Abaikan error tulis konfigurasi non-kritis
        }
    }

    private void BrowseLogo(bool isDinas)
    {
        using var ofd = new OpenFileDialog
        {
            Title = isDinas ? "Pilih Logo Dinas Pendidikan" : "Pilih Logo Sekolah",
            Filter = "File Gambar (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
        };

        if (ofd.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        try
        {
            string ext = Path.GetExtension(ofd.FileName);
            string destName = isDinas
                ? $"logo_dinas_{DateTime.Now:yyyyMMddHHmmss}{ext}"
                : $"logo_sekolah_{DateTime.Now:yyyyMMddHHmmss}{ext}";
            string destPath = Path.Combine(GetKopStorageDirectory(), destName);
            File.Copy(ofd.FileName, destPath, overwrite: true);

            if (isDinas)
            {
                _dinasLogoPath = destPath;
                ApplyImageToPictureBoxes(destPath, _picDinasLogo, _picKopPreviewDinas);
            }
            else
            {
                _schoolLogoPath = destPath;
                ApplyImageToPictureBoxes(destPath, _picSchoolLogo, _picKopPreviewSchool);
            }

            SaveKopSettings();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal memuat file logo:\n{ex.Message}", "Error Gambar", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ClearLogo(bool isDinas)
    {
        if (isDinas)
        {
            _dinasLogoPath = null;
            _picDinasLogo.Image = null;
            _picKopPreviewDinas.Image = null;
        }
        else
        {
            _schoolLogoPath = null;
            _picSchoolLogo.Image = null;
            _picKopPreviewSchool.Image = null;
        }

        SaveKopSettings();
    }

    private static void ApplyImageToPictureBoxes(string path, PictureBox mainBox, PictureBox previewBox)
    {
        byte[] bytes = File.ReadAllBytes(path);
        mainBox.Image = Image.FromStream(new MemoryStream(bytes));
        previewBox.Image = Image.FromStream(new MemoryStream(bytes));
    }

    private void OnKopFieldChanged()
    {
        UpdateKopPreviewText();
        SaveKopSettings();
    }

    private void UpdateKopPreviewText()
    {
        _lblKopPreviewDinas.Text = _txtDinasTitle.Text.Trim().ToUpperInvariant();
        _lblKopPreviewSchool.Text = string.IsNullOrWhiteSpace(_txtSchoolName.Text)
            ? "NAMA SEKOLAH"
            : _txtSchoolName.Text.Trim().ToUpperInvariant();
        _lblKopPreviewAddress.Text = _txtSchoolAddress.Text.Trim();
    }

    private ReportExportService.SchoolHeaderConfig GetCurrentHeaderConfig() => new(
        _txtDinasTitle.Text.Trim(),
        _txtSchoolName.Text.Trim(),
        _txtSchoolAddress.Text.Trim(),
        _dinasLogoPath,
        _schoolLogoPath);

    // =========================================================================
    // TAB, FILTER, PRATINJAU & EKSPOR
    // =========================================================================
    private void SelectTab(int index)
    {
        _activeTabIndex = index;
        UpdateTabAppearance();
        UpdateFilterVisibility();
        RefreshPreview();
    }

    private void UpdateTabAppearance()
    {
        for (int i = 0; i < _tabButtons.Count; i++)
        {
            bool active = i == _activeTabIndex;
            _tabButtons[i].BackColor = active ? Aubergine : Color.White;
            _tabButtons[i].ForeColor = active ? Color.White : TextColor;
            _tabButtons[i].FlatAppearance.BorderColor = active ? Aubergine : BorderGray;
        }
    }

    private void UpdateFilterVisibility()
    {
        // 0: Rapor Sekolah (Word/PDF) | 1: Daftar Nilai Mapel | 2: Leger Kelas | 3: Daftar Remedial
        bool isRapor = _activeTabIndex == 0;
        bool needsSubject = _activeTabIndex is 1 or 3;

        _lblStudent.Visible = isRapor;
        _cmbStudent.Visible = isRapor;

        _lblSubject.Visible = needsSubject;
        _cmbSubject.Visible = needsSubject;

        _rbWord.Enabled = isRapor;
        _rbExcel.Enabled = !isRapor;

        if (isRapor)
        {
            if (!_rbWord.Checked && !_rbPdf.Checked)
                _rbWord.Checked = true;
        }
        else if (_activeTabIndex == 2)
        {
            _rbExcel.Checked = true;
        }
        else
        {
            _rbPdf.Checked = true;
        }
    }

    private void LoadFilters()
    {
        _isLoadingFilters = true;
        try
        {
            _cmbClassroom.DataSource = _academic.GetClassrooms().ToList();
            _cmbSubject.DataSource = _academic.GetSubjects().ToList();
            LoadStudentFilter();
        }
        finally
        {
            _isLoadingFilters = false;
        }

        UpdateFilterVisibility();
        RefreshPreview();
    }

    private void LoadStudentFilter()
    {
        var period = _academic.GetActivePeriod();
        if (period is null || _cmbClassroom.SelectedItem is not LookupItem classroom)
        {
            _cmbStudent.DataSource = null;
            return;
        }

        var subjects = _academic.GetSubjects();
        var items = new List<LookupItem>
        {
            new(0, "Semua Siswa dalam Kelas (1 Dokumen)")
        };

        if (subjects.Count > 0)
        {
            var rows = _grades.GetRows(period.Id, classroom.Id, subjects[0].Id);
            items.AddRange(rows.Select(r => new LookupItem(r.StudentId, r.FullName)));
        }

        _cmbStudent.DataSource = items;
    }

    private void RefreshPreview()
    {
        _gridPreview.Columns.Clear();
        _gridPreview.Rows.Clear();

        var period = _academic.GetActivePeriod();
        if (period is null)
        {
            _lblPreviewTitle.Text = "Periode Akademik Belum Aktif";
            _lblPreviewSummary.Text = "Silakan atur tahun ajaran dan semester aktif di menu Pengaturan.";
            _btnExport.Enabled = false;
            return;
        }

        if (_cmbClassroom.SelectedItem is not LookupItem classroom)
        {
            _lblPreviewTitle.Text = "Data Kelas Belum Tersedia";
            _lblPreviewSummary.Text = "Tambahkan kelas terlebih dahulu di menu Pengaturan.";
            _btnExport.Enabled = false;
            return;
        }

        _btnExport.Enabled = true;

        switch (_activeTabIndex)
        {
            case 0:
                RenderRaporPreview(period, classroom);
                break;
            case 1:
                RenderSubjectGradesPreview(period, classroom);
                break;
            case 2:
                RenderClassLedgerPreview(period, classroom);
                break;
            case 3:
                RenderRemedialPreview(period, classroom);
                break;
        }

        ApplyPreviewGridStyling();
    }

    private void RenderRaporPreview(AcademicPeriod period, LookupItem classroom)
    {
        int selectedStudentId = (_cmbStudent.SelectedItem as LookupItem)?.Id ?? 0;
        var cards = _exportService.BuildStudentReportCards(
            period.Id,
            classroom.Id,
            selectedStudentId > 0 ? selectedStudentId : null);

        if (cards.Count == 0)
        {
            _lblPreviewTitle.Text = $"Rapor Sekolah — {classroom.Name}";
            _lblPreviewSummary.Text = "Belum ada peserta didik terdaftar di kelas ini.";
            _btnExport.Enabled = false;
            return;
        }

        var previewCard = cards[0];
        _lblPreviewTitle.Text = selectedStudentId > 0
            ? $"Pratinjau Rapor — {previewCard.FullName}"
            : $"Pratinjau Rapor ({cards.Count} Siswa) — Contoh: {previewCard.FullName}";
        _lblPreviewSummary.Text = $"Jumlah: {previewCard.TotalScore:0.0}   •   Rata-rata: {previewCard.AverageScore:0.00}   •   Peringkat: {previewCard.Rank} dari {previewCard.TotalStudents} siswa";

        _gridPreview.Columns.Add("No", "No");
        _gridPreview.Columns.Add("Subject", "Mata Pelajaran");
        _gridPreview.Columns.Add("Daily", "Harian");
        _gridPreview.Columns.Add("Early", "Sum. Awal");
        _gridPreview.Columns.Add("Final", "Sum. Akhir");
        _gridPreview.Columns.Add("Score", "Nilai Akhir");
        _gridPreview.Columns.Add("Pred", "Pred.");
        _gridPreview.Columns.Add("Status", "Capaian");

        ConfigureFixedSmallColumn(_gridPreview.Columns["No"], 44);
        ConfigureFillColumn(_gridPreview.Columns["Subject"], 180, 140);
        ConfigureFillColumn(_gridPreview.Columns["Daily"], 65, 58, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Early"], 75, 68, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Final"], 78, 72, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Score"], 78, 72, center: true);
        ConfigureFixedSmallColumn(_gridPreview.Columns["Pred"], 52);
        ConfigureFillColumn(_gridPreview.Columns["Status"], 95, 85, center: true);

        foreach (var res in previewCard.Results)
        {
            int idx = _gridPreview.Rows.Add(
                res.No,
                res.SubjectName,
                res.DailyAverage?.ToString("0.0") ?? "-",
                res.EarlySummative?.ToString("0.0") ?? "-",
                res.FinalSummative?.ToString("0.0") ?? "-",
                res.FinalScore?.ToString("0.0") ?? "-",
                res.Predicate,
                res.Status);

            if (res.FinalScore.HasValue && res.FinalScore.Value < res.PassingScore)
            {
                _gridPreview.Rows[idx].DefaultCellStyle.ForeColor = Color.Firebrick;
            }
        }
    }

    private void RenderSubjectGradesPreview(AcademicPeriod period, LookupItem classroom)
    {
        if (_cmbSubject.SelectedItem is not LookupItem subject)
        {
            _lblPreviewTitle.Text = "Mata Pelajaran Belum Tersedia";
            _lblPreviewSummary.Text = "Tambahkan mata pelajaran di menu Pengaturan.";
            _btnExport.Enabled = false;
            return;
        }

        var items = _exportService.GetSubjectGradeItems(period.Id, classroom.Id, subject.Id);
        var scored = items.Where(x => x.FinalScore.HasValue).ToList();
        decimal avg = scored.Count > 0 ? scored.Average(x => x.FinalScore!.Value) : 0m;
        int passed = items.Count(x => x.IsPassed);
        int remedial = items.Count(x => x.FinalScore.HasValue && !x.IsPassed);

        _lblPreviewTitle.Text = $"Daftar Nilai — {subject.Name} ({classroom.Name})";
        _lblPreviewSummary.Text = $"Total: {items.Count} siswa   •   Rata-rata: {avg:0.00}   •   Tuntas: {passed}   •   Belum Tuntas: {remedial}";

        _gridPreview.Columns.Add("No", "No");
        _gridPreview.Columns.Add("Nisn", "NISN");
        _gridPreview.Columns.Add("Name", "Nama Siswa");
        _gridPreview.Columns.Add("Daily", "Harian");
        _gridPreview.Columns.Add("Early", "Sum. Awal");
        _gridPreview.Columns.Add("Final", "Sum. Akhir");
        _gridPreview.Columns.Add("Score", "Nilai Akhir");
        _gridPreview.Columns.Add("Pred", "Pred.");
        _gridPreview.Columns.Add("Status", "Keterangan");

        ConfigureFixedSmallColumn(_gridPreview.Columns["No"], 44);
        ConfigureFillColumn(_gridPreview.Columns["Nisn"], 85, 78, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Name"], 170, 130);
        ConfigureFillColumn(_gridPreview.Columns["Daily"], 62, 56, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Early"], 72, 66, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Final"], 75, 70, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Score"], 75, 70, center: true);
        ConfigureFixedSmallColumn(_gridPreview.Columns["Pred"], 50);
        ConfigureFillColumn(_gridPreview.Columns["Status"], 92, 82, center: true);

        foreach (var item in items)
        {
            int idx = _gridPreview.Rows.Add(
                item.No,
                item.Nisn,
                item.FullName,
                item.DailyAverage?.ToString("0.0") ?? "-",
                item.EarlySummative?.ToString("0.0") ?? "-",
                item.FinalSummative?.ToString("0.0") ?? "-",
                item.FinalScore?.ToString("0.0") ?? "-",
                item.Predicate,
                item.Status);

            if (item.FinalScore.HasValue && !item.IsPassed)
            {
                _gridPreview.Rows[idx].DefaultCellStyle.ForeColor = Color.Firebrick;
            }
        }
    }

    private void RenderClassLedgerPreview(AcademicPeriod period, LookupItem classroom)
    {
        var ledger = _exportService.BuildClassLedger(period.Id, classroom.Id);
        var settings = _academic.GetGradingSettings(period.Id);
        decimal kktp = settings?.PassingScore ?? 75m;

        _lblPreviewTitle.Text = $"Leger Nilai Kelas {classroom.Name}";
        _lblPreviewSummary.Text = $"Total: {ledger.Students.Count} siswa   •   Jumlah Mapel: {ledger.Subjects.Count}   •   KKTP: {kktp:0.##}";

        _gridPreview.Columns.Add("No", "No");
        _gridPreview.Columns.Add("Nisn", "NISN");
        _gridPreview.Columns.Add("Name", "Nama Siswa");

        foreach (var subj in ledger.Subjects)
        {
            _gridPreview.Columns.Add($"S_{subj.Id}", subj.Name);
        }

        _gridPreview.Columns.Add("Total", "Jumlah");
        _gridPreview.Columns.Add("Avg", "Rata-Rata");
        _gridPreview.Columns.Add("Rank", "Rank");

        ConfigureFixedSmallColumn(_gridPreview.Columns["No"], 44);
        ConfigureFillColumn(_gridPreview.Columns["Nisn"], 85, 75, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Name"], 160, 120);
        foreach (var subj in ledger.Subjects)
        {
            ConfigureFillColumn(_gridPreview.Columns[$"S_{subj.Id}"], 75, 65, center: true);
        }
        ConfigureFillColumn(_gridPreview.Columns["Total"], 70, 62, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Avg"], 78, 70, center: true);
        ConfigureFixedSmallColumn(_gridPreview.Columns["Rank"], 52);

        foreach (var st in ledger.Students)
        {
            var rowValues = new List<object> { st.No, st.Nisn, st.FullName };
            foreach (var subj in ledger.Subjects)
            {
                st.SubjectScores.TryGetValue(subj.Id, out var val);
                rowValues.Add(val?.ToString("0.0") ?? "-");
            }
            rowValues.Add(st.TotalScore.ToString("0.0"));
            rowValues.Add(st.AverageScore.ToString("0.00"));
            rowValues.Add(st.Rank);

            int rowIdx = _gridPreview.Rows.Add(rowValues.ToArray());

            int colOffset = 3;
            foreach (var subj in ledger.Subjects)
            {
                st.SubjectScores.TryGetValue(subj.Id, out var val);
                if (val.HasValue && val.Value < kktp)
                {
                    _gridPreview.Rows[rowIdx].Cells[colOffset].Style.ForeColor = Color.Firebrick;
                    _gridPreview.Rows[rowIdx].Cells[colOffset].Style.Font = new Font("Segoe UI", 8.8F, FontStyle.Bold);
                }
                colOffset++;
            }
        }
    }

    private void RenderRemedialPreview(AcademicPeriod period, LookupItem classroom)
    {
        if (_cmbSubject.SelectedItem is not LookupItem subject)
        {
            _lblPreviewTitle.Text = "Mata Pelajaran Belum Tersedia";
            _lblPreviewSummary.Text = "Tambahkan mata pelajaran di menu Pengaturan.";
            _btnExport.Enabled = false;
            return;
        }

        var items = _exportService.GetRemedialItems(period.Id, classroom.Id, subject.Id);
        _lblPreviewTitle.Text = $"Daftar Siswa Remedial — {subject.Name} ({classroom.Name})";
        _lblPreviewSummary.Text = items.Count == 0
            ? "Tidak ada siswa yang memerlukan remedial pada mata pelajaran ini."
            : $"Ditemukan {items.Count} siswa dengan nilai akhir di bawah batas ketuntasan.";

        _gridPreview.Columns.Add("No", "No");
        _gridPreview.Columns.Add("Nisn", "NISN");
        _gridPreview.Columns.Add("Name", "Nama Siswa");
        _gridPreview.Columns.Add("Score", "Nilai Akhir");
        _gridPreview.Columns.Add("Kktp", "KKTP");
        _gridPreview.Columns.Add("Gap", "Selisih");

        ConfigureFixedSmallColumn(_gridPreview.Columns["No"], 46);
        ConfigureFillColumn(_gridPreview.Columns["Nisn"], 95, 85, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Name"], 190, 140);
        ConfigureFillColumn(_gridPreview.Columns["Score"], 85, 78, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Kktp"], 70, 62, center: true);
        ConfigureFillColumn(_gridPreview.Columns["Gap"], 80, 72, center: true);

        foreach (var item in items)
        {
            int idx = _gridPreview.Rows.Add(
                item.No,
                item.Nisn,
                item.FullName,
                item.FinalScore.ToString("0.0"),
                item.PassingScore.ToString("0"),
                $"-{item.Gap:0.0}");

            _gridPreview.Rows[idx].DefaultCellStyle.ForeColor = Color.Firebrick;
        }
    }

    private async void OnExportClicked(object? sender, EventArgs e)
    {
        var period = _academic.GetActivePeriod();
        if (period is null || _cmbClassroom.SelectedItem is not LookupItem classroom)
        {
            return;
        }

        bool isWord = _rbWord.Checked;
        bool isPdf = _rbPdf.Checked;

        string safeClass = SanitizeFileName(classroom.Name);
        string safeSubject = SanitizeFileName((_cmbSubject.SelectedItem as LookupItem)?.Name ?? "Mapel");
        string safeStudent = SanitizeFileName((_cmbStudent.SelectedItem as LookupItem)?.Name ?? "Siswa");
        int selectedStudentId = (_cmbStudent.SelectedItem as LookupItem)?.Id ?? 0;

        string baseFileName = _activeTabIndex switch
        {
            0 => selectedStudentId > 0
                ? $"Rapor_{safeClass}_{safeStudent}_{DateTime.Now:yyyyMMdd}"
                : $"Rapor_Kelas_{safeClass}_{DateTime.Now:yyyyMMdd}",
            1 => $"Daftar_Nilai_{safeClass}_{safeSubject}_{DateTime.Now:yyyyMMdd}",
            2 => $"Leger_Nilai_{safeClass}_{DateTime.Now:yyyyMMdd}",
            3 => $"Daftar_Remedial_{safeClass}_{safeSubject}_{DateTime.Now:yyyyMMdd}",
            _ => $"Laporan_HK92_{DateTime.Now:yyyyMMdd}"
        };

        string filter = isWord
            ? "Word Document (*.docx)|*.docx"
            : (isPdf ? "PDF Document (*.pdf)|*.pdf" : "Excel Workbook (*.xlsx)|*.xlsx");
        string ext = isWord ? "docx" : (isPdf ? "pdf" : "xlsx");

        using var sfd = new SaveFileDialog
        {
            FileName = baseFileName,
            Filter = filter,
            DefaultExt = ext
        };

        if (sfd.ShowDialog() != DialogResult.OK)
        {
            return;
        }

        string filePath = sfd.FileName;
        var subject = _cmbSubject.SelectedItem as LookupItem;
        var headerConfig = GetCurrentHeaderConfig();
        DateTime printDate = _dtpPrintDate.Value;
        int tabIndex = _activeTabIndex;

        try
        {
            _btnExport.Enabled = false;
            _lblStatus.ForeColor = Orange;
            _lblStatus.Text = "Sedang menyusun dokumen...";

            await Task.Run(() =>
            {
                switch (tabIndex)
                {
                    case 0:
                        if (isWord)
                            _exportService.ExportStudentReportCardsToWord(
                                period, classroom, selectedStudentId > 0 ? selectedStudentId : null, headerConfig, printDate, filePath);
                        else
                            _exportService.ExportStudentReportCardsToPdf(
                                period, classroom, selectedStudentId > 0 ? selectedStudentId : null, headerConfig, printDate, filePath);
                        break;

                    case 1 when subject is not null:
                        if (isPdf)
                            _exportService.ExportSubjectGradesToPdf(period, classroom, subject, headerConfig, printDate, filePath);
                        else
                            _exportService.ExportSubjectGradesToExcel(period, classroom, subject, headerConfig, filePath);
                        break;

                    case 2:
                        if (isPdf)
                            _exportService.ExportClassLedgerToPdf(period, classroom, headerConfig, printDate, filePath);
                        else
                            _exportService.ExportClassLedgerToExcel(period, classroom, headerConfig, filePath);
                        break;

                    case 3 when subject is not null:
                        if (isPdf)
                            _exportService.ExportRemedialToPdf(period, classroom, subject, headerConfig, printDate, filePath);
                        else
                            _exportService.ExportRemedialToExcel(period, classroom, subject, headerConfig, filePath);
                        break;
                }
            });

            _lblStatus.ForeColor = Color.SeaGreen;
            _lblStatus.Text = $"Tersimpan: {Path.GetFileName(filePath)}";

            if (_chkAutoOpen.Checked && File.Exists(filePath))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = filePath,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            _lblStatus.ForeColor = Color.Firebrick;
            _lblStatus.Text = "Gagal membuat dokumen.";
            MessageBox.Show(
                $"Terjadi kesalahan saat mengekspor dokumen:\n{ex.Message}",
                "Ekspor Gagal",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            _btnExport.Enabled = true;
        }
    }

    private static string SanitizeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return name.Replace(' ', '_');
    }
}