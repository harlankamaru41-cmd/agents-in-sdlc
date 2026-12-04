using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;

namespace HK92.Desktop.Controls;

public sealed class ImportExportControl : UserControl
{
    private static readonly Color Aubergine = Color.FromArgb(119, 33, 111);
    private static readonly Color OrangeAccent = Color.FromArgb(233, 84, 32);
    private static readonly Color DangerRed = Color.FromArgb(192, 57, 43);
    private static readonly Color TextColor = Color.FromArgb(51, 51, 51);
    private static readonly Color MutedTextColor = Color.FromArgb(112, 107, 103);
    private static readonly Color CardBorderColor = Color.FromArgb(228, 224, 220);
    private static readonly Color SubtleBg = Color.FromArgb(250, 248, 250);

    private readonly StudentRepository _students;
    private readonly AcademicRepository _academic;
    private readonly GradeRepository _grades;
    private readonly Action _onDataChanged;
    private readonly AcademicPeriod? _period;

    // --- KONTROL KOLOM KIRI: IMPORT DATA ---
    private readonly ComboBox _importClassroom = new();
    private readonly ComboBox _importSubject = new();
    private readonly CheckBox _chkAddNewStudents = new();
    private readonly CheckBox _chkUpdateExisting = new();
    private readonly CheckBox _chkImportGrades = new();
    private readonly Label _importFileLabel = new();
    private readonly Button _btnDeleteSelectedFile = new();
    private readonly Button _btnRemovePreviewRow = new();
    private readonly DataGridView _previewGrid = new();
    private readonly Label _importSummaryLabel = new();
    private readonly Button _commitImportButton = new();
    private List<ImportPreviewRow> _currentPreview = [];
    private string? _selectedImportFilePath;

    // --- KONTROL KOLOM KANAN: EXPORT DATA ---
    private readonly ComboBox _exportKind = new();
    private readonly ComboBox _exportClassroom = new();
    private readonly ComboBox _exportSubject = new();
    private readonly FlowLayoutPanel _columnChecklistPanel = new();
    private readonly List<CheckBox> _columnCheckboxes = [];
    private readonly Label _exportPreviewCountLabel = new();

    private sealed record KindOption(ExportDataKind Kind, string Title);

    public ImportExportControl(
        StudentRepository students,
        AcademicRepository academic,
        GradeRepository grades,
        Action onDataChanged)
    {
        _students = students;
        _academic = academic;
        _grades = grades;
        _onDataChanged = onDataChanged;
        _period = academic.GetActivePeriod();

        Dock = DockStyle.Fill;
        BackColor = Color.FromArgb(247, 246, 244);
        Padding = new Padding(16);

        BuildLayout();
        LoadDropdownOptions();
        RebuildExportColumnCheckboxes();
        UpdateExportRowCount();
    }

    private void BuildLayout()
    {
        var splitContainer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = Padding.Empty
        };
        splitContainer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        splitContainer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 14f));
        splitContainer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        splitContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        splitContainer.Controls.Add(BuildImportCard(), 0, 0);
        splitContainer.Controls.Add(BuildExportCard(), 2, 0);

        Controls.Add(splitContainer);
    }

    // =========================================================================
    // KOLOM 1 (KIRI): PANEL IMPORT EXCEL & PDF + HAPUS FILE TIDAK PERLU
    // =========================================================================
    private Control BuildImportCard()
    {
        var card = CreateCardPanel();
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
            Padding = new Padding(16),
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 0: Header
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 1: Target Kelas & Mapel
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 2: Opsi Integrasi Siswa
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 3: Baris Pilih File & Template
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 4: Baris Hapus Permanen File / Baris
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));  // 5: Tabel Pratinjau
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));  // 6: Footer Simpan

        // 1. Header Import
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.Controls.Add(new Label
        {
            Text = "1. IMPORT DATA (Excel & PDF)",
            AutoSize = true,
            ForeColor = Aubergine,
            Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 2)
        }, 0, 0);

        var lblSubImport = new Label
        {
            Text = "Baca file .xlsx / .pdf, pratinjau sebelum simpan, atau hapus permanen file yang tidak perlu.",
            AutoSize = true,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 8.6F),
            Margin = Padding.Empty
        };
        header.SizeChanged += (_, _) =>
        {
            if (header.Width > 20)
                lblSubImport.MaximumSize = new Size(header.Width - 4, 0);
        };
        header.Controls.Add(lblSubImport, 0, 1);
        layout.Controls.Add(header, 0, 0);

        // 2. Target Kelas & Mata Pelajaran
        var targetGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 6)
        };
        targetGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        targetGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        targetGrid.Controls.Add(CreateFieldLabel("Kelas Tujuan (Jika tanpa kolom Kelas)"), 0, 0);
        targetGrid.Controls.Add(CreateFieldLabel("Mata Pelajaran Tujuan (Untuk Nilai)"), 1, 0);

        _importClassroom.Dock = DockStyle.Fill;
        _importClassroom.DropDownStyle = ComboBoxStyle.DropDownList;
        _importClassroom.Margin = new Padding(0, 2, 6, 0);

        _importSubject.Dock = DockStyle.Fill;
        _importSubject.DropDownStyle = ComboBoxStyle.DropDownList;
        _importSubject.Margin = new Padding(6, 2, 0, 0);

        targetGrid.Controls.Add(_importClassroom, 0, 1);
        targetGrid.Controls.Add(_importSubject, 1, 1);
        layout.Controls.Add(targetGrid, 0, 1);

        // 3. Opsi Integrasi Data Siswa
        var optionsPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = SubtleBg,
            Padding = new Padding(10, 8, 10, 8),
            Margin = new Padding(0, 2, 0, 6)
        };
        optionsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _chkAddNewStudents.Text = "Otomatis tambahkan siswa baru ke Data Siswa (jika NISN/Nama belum ada)";
        _chkAddNewStudents.Checked = true;
        _chkAddNewStudents.AutoSize = true;
        _chkAddNewStudents.Font = new Font("Segoe UI", 8.6F);
        _chkAddNewStudents.Margin = new Padding(0, 0, 0, 3);

        _chkUpdateExisting.Text = "Perbarui biodata & penempatan kelas siswa lama yang cocok";
        _chkUpdateExisting.Checked = true;
        _chkUpdateExisting.AutoSize = true;
        _chkUpdateExisting.Font = new Font("Segoe UI", 8.6F);
        _chkUpdateExisting.Margin = new Padding(0, 0, 0, 3);

        _chkImportGrades.Text = "Simpan kolom nilai (NH / Sumatif Awal / Sumatif Akhir) jika tersedia di file";
        _chkImportGrades.Checked = true;
        _chkImportGrades.AutoSize = true;
        _chkImportGrades.Font = new Font("Segoe UI", 8.6F);
        _chkImportGrades.Margin = Padding.Empty;

        optionsPanel.SizeChanged += (_, _) =>
        {
            int maxW = Math.Max(180, optionsPanel.ClientSize.Width - 24);
            _chkAddNewStudents.MaximumSize = new Size(maxW, 0);
            _chkUpdateExisting.MaximumSize = new Size(maxW, 0);
            _chkImportGrades.MaximumSize = new Size(maxW, 0);
        };

        optionsPanel.Controls.Add(_chkAddNewStudents, 0, 0);
        optionsPanel.Controls.Add(_chkUpdateExisting, 0, 1);
        optionsPanel.Controls.Add(_chkImportGrades, 0, 2);
        layout.Controls.Add(optionsPanel, 0, 2);

        // 4. Baris Tombol Pilih File & Template
        var fileBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 4),
            Padding = Padding.Empty
        };

        var btnBrowse = new Button
        {
            Text = "Pilih File Excel / PDF...",
            AutoSize = true,
            MinimumSize = new Size(160, 32),
            Height = 32,
            Padding = new Padding(10, 0, 10, 0),
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 8.7F, FontStyle.Bold),
            Margin = new Padding(0, 0, 6, 4)
        };
        btnBrowse.FlatAppearance.BorderSize = 0;
        btnBrowse.Click += OnBrowseImportFile;

        var btnTemplate = new Button
        {
            Text = "Template Excel",
            AutoSize = true,
            MinimumSize = new Size(115, 32),
            Height = 32,
            Padding = new Padding(10, 0, 10, 0),
            BackColor = Color.White,
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 4),
            Font = new Font("Segoe UI", 8.5F)
        };
        btnTemplate.FlatAppearance.BorderColor = CardBorderColor;
        btnTemplate.Click += OnDownloadTemplate;

        _importFileLabel.Text = "Belum ada file dipilih";
        _importFileLabel.AutoSize = true;
        _importFileLabel.ForeColor = MutedTextColor;
        _importFileLabel.Padding = new Padding(0, 7, 0, 0);
        _importFileLabel.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);

        fileBar.Controls.Add(btnBrowse);
        fileBar.Controls.Add(btnTemplate);
        fileBar.Controls.Add(_importFileLabel);
        layout.Controls.Add(fileBar, 0, 3);

        // 5. Baris Hapus Permanen File Tidak Perlu / Baris Pratinjau
        var cleanupBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 6),
            Padding = Padding.Empty
        };

        _btnRemovePreviewRow.Text = "Hapus Baris Terpilih";
        _btnRemovePreviewRow.AutoSize = true;
        _btnRemovePreviewRow.Height = 30;
        _btnRemovePreviewRow.Padding = new Padding(8, 0, 8, 0);
        _btnRemovePreviewRow.BackColor = Color.White;
        _btnRemovePreviewRow.ForeColor = TextColor;
        _btnRemovePreviewRow.FlatStyle = FlatStyle.Flat;
        _btnRemovePreviewRow.Cursor = Cursors.Hand;
        _btnRemovePreviewRow.Enabled = false;
        _btnRemovePreviewRow.Font = new Font("Segoe UI", 8.3F);
        _btnRemovePreviewRow.Margin = new Padding(0, 0, 6, 4);
        _btnRemovePreviewRow.FlatAppearance.BorderColor = CardBorderColor;
        _btnRemovePreviewRow.Click += OnRemoveSelectedPreviewRow;

        _btnDeleteSelectedFile.Text = "Hapus Permanen File Ini";
        _btnDeleteSelectedFile.AutoSize = true;
        _btnDeleteSelectedFile.Height = 30;
        _btnDeleteSelectedFile.Padding = new Padding(8, 0, 8, 0);
        _btnDeleteSelectedFile.BackColor = Color.FromArgb(253, 236, 234);
        _btnDeleteSelectedFile.ForeColor = DangerRed;
        _btnDeleteSelectedFile.FlatStyle = FlatStyle.Flat;
        _btnDeleteSelectedFile.Cursor = Cursors.Hand;
        _btnDeleteSelectedFile.Enabled = false;
        _btnDeleteSelectedFile.Margin = new Padding(0, 0, 6, 4);
        _btnDeleteSelectedFile.Font = new Font("Segoe UI", 8.3F, FontStyle.Bold);
        _btnDeleteSelectedFile.FlatAppearance.BorderColor = Color.FromArgb(230, 176, 170);
        _btnDeleteSelectedFile.Click += OnDeleteSelectedImportFilePermanently;

        var btnManageUnneededFiles = new Button
        {
            Text = "Hapus Permanen File Tidak Perlu...",
            AutoSize = true,
            Height = 30,
            Padding = new Padding(8, 0, 8, 0),
            BackColor = Color.FromArgb(253, 236, 234),
            ForeColor = DangerRed,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 0, 4),
            Font = new Font("Segoe UI", 8.3F, FontStyle.Bold)
        };
        btnManageUnneededFiles.FlatAppearance.BorderColor = Color.FromArgb(230, 176, 170);
        btnManageUnneededFiles.Click += OnOpenPermanentFileCleanupDialog;

        cleanupBar.Controls.Add(_btnRemovePreviewRow);
        cleanupBar.Controls.Add(_btnDeleteSelectedFile);
        cleanupBar.Controls.Add(btnManageUnneededFiles);
        layout.Controls.Add(cleanupBar, 0, 4);

        // 6. Tabel Pratinjau Import
        ConfigurePreviewGrid();
        layout.Controls.Add(_previewGrid, 0, 5);

        // 7. Footer Status & Tombol Simpan Import
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 6, 0, 0)
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _importSummaryLabel.Text = "Pilih file .xlsx atau .pdf untuk melihat pratinjau.";
        _importSummaryLabel.Dock = DockStyle.Fill;
        _importSummaryLabel.TextAlign = ContentAlignment.MiddleLeft;
        _importSummaryLabel.ForeColor = MutedTextColor;
        _importSummaryLabel.Font = new Font("Segoe UI", 8.6F);

        _commitImportButton.Text = "Simpan Hasil Import";
        _commitImportButton.Dock = DockStyle.Fill;
        _commitImportButton.BackColor = OrangeAccent;
        _commitImportButton.ForeColor = Color.White;
        _commitImportButton.FlatStyle = FlatStyle.Flat;
        _commitImportButton.Cursor = Cursors.Hand;
        _commitImportButton.Enabled = false;
        _commitImportButton.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _commitImportButton.FlatAppearance.BorderSize = 0;
        _commitImportButton.Click += OnCommitImport;

        footer.Controls.Add(_importSummaryLabel, 0, 0);
        footer.Controls.Add(_commitImportButton, 1, 0);
        layout.Controls.Add(footer, 0, 6);

        card.Controls.Add(layout);
        return card;
    }

    // =========================================================================
    // KOLOM 2 (KANAN): PANEL EXPORT EXCEL & PDF DENGAN KUSTOMISASI KOLOM
    // =========================================================================
    private Control BuildExportCard()
    {
        var card = CreateCardPanel();
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(16),
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 0: Header
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 1: Jenis Data Export
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // 2: Filter Kelas & Mapel
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));  // 3: Checklist Kolom
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));  // 4: Info Jumlah Baris
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46f));  // 5: Tombol Export Excel & PDF

        // 1. Header Export
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.Controls.Add(new Label
        {
            Text = "2. EXPORT DATA (Excel & PDF)",
            AutoSize = true,
            ForeColor = Aubergine,
            Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 2)
        }, 0, 0);

        var lblSubExport = new Label
        {
            Text = "Sesuaikan jenis data dan kolom yang ingin dicetak ke Excel (.xlsx) atau PDF (.pdf).",
            AutoSize = true,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 8.6F),
            Margin = Padding.Empty
        };
        header.SizeChanged += (_, _) =>
        {
            if (header.Width > 20)
                lblSubExport.MaximumSize = new Size(header.Width - 4, 0);
        };
        header.Controls.Add(lblSubExport, 0, 1);
        layout.Controls.Add(header, 0, 0);

        // 2. Jenis Data Export
        var kindPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 6)
        };
        kindPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        kindPanel.Controls.Add(CreateFieldLabel("Jenis Data yang Akan Di-Export"), 0, 0);

        _exportKind.Dock = DockStyle.Fill;
        _exportKind.Margin = new Padding(0, 2, 0, 0);
        _exportKind.DropDownStyle = ComboBoxStyle.DropDownList;
        _exportKind.SelectedIndexChanged += (_, _) =>
        {
            _exportSubject.Enabled = _exportKind.SelectedValue is ExportDataKind kind && kind != ExportDataKind.StudentsOnly;
            RebuildExportColumnCheckboxes();
            UpdateExportRowCount();
        };
        kindPanel.Controls.Add(_exportKind, 0, 1);
        layout.Controls.Add(kindPanel, 0, 1);

        // 3. Filter Kelas & Mata Pelajaran
        var filterGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 6)
        };
        filterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        filterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        filterGrid.Controls.Add(CreateFieldLabel("Filter Kelas"), 0, 0);
        filterGrid.Controls.Add(CreateFieldLabel("Mata Pelajaran"), 1, 0);

        _exportClassroom.Dock = DockStyle.Fill;
        _exportClassroom.DropDownStyle = ComboBoxStyle.DropDownList;
        _exportClassroom.Margin = new Padding(0, 2, 6, 0);
        _exportClassroom.SelectedIndexChanged += (_, _) => UpdateExportRowCount();

        _exportSubject.Dock = DockStyle.Fill;
        _exportSubject.DropDownStyle = ComboBoxStyle.DropDownList;
        _exportSubject.Margin = new Padding(6, 2, 0, 0);
        _exportSubject.SelectedIndexChanged += (_, _) => UpdateExportRowCount();

        filterGrid.Controls.Add(_exportClassroom, 0, 1);
        filterGrid.Controls.Add(_exportSubject, 1, 1);
        layout.Controls.Add(filterGrid, 0, 2);

        // 4. Panel Penyesuaian Kolom
        var colBox = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = SubtleBg,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0, 4, 0, 4)
        };
        colBox.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        colBox.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        colBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var colHeader = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 6)
        };
        colHeader.Controls.Add(new Label
        {
            Text = "Pilih Kolom Output:",
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Padding = new Padding(0, 2, 10, 0)
        });

        var selectAllLink = new LinkLabel
        {
            Text = "Pilih semua",
            AutoSize = true,
            Padding = new Padding(0, 2, 8, 0),
            Font = new Font("Segoe UI", 8.5F)
        };
        selectAllLink.LinkClicked += (_, _) =>
        {
            foreach (var cb in _columnCheckboxes) cb.Checked = true;
        };

        var clearAllLink = new LinkLabel
        {
            Text = "Kosongkan",
            AutoSize = true,
            Padding = new Padding(0, 2, 0, 0),
            Font = new Font("Segoe UI", 8.5F)
        };
        clearAllLink.LinkClicked += (_, _) =>
        {
            foreach (var cb in _columnCheckboxes) cb.Checked = false;
        };

        colHeader.Controls.Add(selectAllLink);
        colHeader.Controls.Add(clearAllLink);
        colBox.Controls.Add(colHeader, 0, 0);

        _columnChecklistPanel.Dock = DockStyle.Fill;
        _columnChecklistPanel.FlowDirection = FlowDirection.TopDown;
        _columnChecklistPanel.WrapContents = true;
        _columnChecklistPanel.AutoScroll = true;
        colBox.Controls.Add(_columnChecklistPanel, 0, 1);

        layout.Controls.Add(colBox, 0, 3);

        // 5. Info Jumlah Data Siap Export
        _exportPreviewCountLabel.Dock = DockStyle.Fill;
        _exportPreviewCountLabel.TextAlign = ContentAlignment.MiddleLeft;
        _exportPreviewCountLabel.ForeColor = MutedTextColor;
        _exportPreviewCountLabel.Font = new Font("Segoe UI", 8.6F);
        layout.Controls.Add(_exportPreviewCountLabel, 0, 4);

        // 6. Dua Tombol Terpisah: Export Excel & Export PDF
        var exportButtons = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 4, 0, 0)
        };
        exportButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        exportButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        exportButtons.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        var btnExportExcel = new Button
        {
            Text = "Export ke Excel (.xlsx)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 6, 0),
            BackColor = Color.FromArgb(33, 115, 70),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        btnExportExcel.FlatAppearance.BorderSize = 0;
        btnExportExcel.Click += (_, _) => ExecuteExport(isPdf: false);

        var btnExportPdf = new Button
        {
            Text = "Export ke PDF (.pdf)",
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 0, 0, 0),
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        btnExportPdf.FlatAppearance.BorderSize = 0;
        btnExportPdf.Click += (_, _) => ExecuteExport(isPdf: true);

        exportButtons.Controls.Add(btnExportExcel, 0, 0);
        exportButtons.Controls.Add(btnExportPdf, 1, 0);
        layout.Controls.Add(exportButtons, 0, 5);

        card.Controls.Add(layout);
        return card;
    }

    // =========================================================================
    // LOGIKA DATA & AKSI TOMBOL
    // =========================================================================
    private void LoadDropdownOptions()
    {
        var classrooms = _academic.GetClassrooms().ToList();
        var subjects = _academic.GetSubjects().ToList();

        _importClassroom.DataSource = classrooms.ToList();
        _importClassroom.DisplayMember = nameof(LookupItem.Name);
        _importClassroom.ValueMember = nameof(LookupItem.Id);

        _importSubject.DataSource = subjects.ToList();
        _importSubject.DisplayMember = nameof(LookupItem.Name);
        _importSubject.ValueMember = nameof(LookupItem.Id);

        var exportClasses = new List<LookupItem> { new(0, "Semua Kelas") };
        exportClasses.AddRange(classrooms);
        _exportClassroom.DataSource = exportClasses;
        _exportClassroom.DisplayMember = nameof(LookupItem.Name);
        _exportClassroom.ValueMember = nameof(LookupItem.Id);

        _exportSubject.DataSource = subjects.ToList();
        _exportSubject.DisplayMember = nameof(LookupItem.Name);
        _exportSubject.ValueMember = nameof(LookupItem.Id);

        var kinds = new List<KindOption>
        {
            new(ExportDataKind.CombinedStudentAndGrades, "Data Siswa + Rekap Nilai Lengkap"),
            new(ExportDataKind.SubjectGrades, "Nilai per Mata Pelajaran"),
            new(ExportDataKind.StudentsOnly, "Data Siswa Saja (Biodata & Kelas)")
        };
        _exportKind.DataSource = kinds;
        _exportKind.DisplayMember = nameof(KindOption.Title);
        _exportKind.ValueMember = nameof(KindOption.Kind);
    }

    private void ConfigurePreviewGrid()
    {
        _previewGrid.Dock = DockStyle.Fill;
        _previewGrid.AllowUserToAddRows = false;
        _previewGrid.AllowUserToDeleteRows = false;
        _previewGrid.AllowUserToResizeRows = false;
        _previewGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _previewGrid.ReadOnly = true;
        _previewGrid.RowHeadersVisible = false;
        _previewGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _previewGrid.MultiSelect = false;
        _previewGrid.BackgroundColor = Color.White;
        _previewGrid.BorderStyle = BorderStyle.FixedSingle;
        _previewGrid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _previewGrid.ColumnHeadersHeight = 36;
        _previewGrid.EnableHeadersVisualStyles = false;
        _previewGrid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(247, 246, 244),
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            WrapMode = DataGridViewTriState.False
        };
        _previewGrid.DefaultCellStyle = new DataGridViewCellStyle
        {
            Font = new Font("Segoe UI", 8.8F),
            Padding = new Padding(4)
        };

        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "RowNo", HeaderText = "No", FillWeight = 7f, MinimumWidth = 36 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "FullName", HeaderText = "Nama Siswa", FillWeight = 26f, MinimumWidth = 130 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nisn", HeaderText = "NISN", FillWeight = 14f, MinimumWidth = 85 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Class", HeaderText = "Kelas", FillWeight = 11f, MinimumWidth = 65 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "NH", HeaderText = "NH", FillWeight = 8f, MinimumWidth = 48 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Early", HeaderText = "S.Awal", FillWeight = 9f, MinimumWidth = 56 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Final", HeaderText = "S.Akhir", FillWeight = 9f, MinimumWidth = 58 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 16f, MinimumWidth = 95 });
    }

    private void RebuildExportColumnCheckboxes()
    {
        _columnChecklistPanel.Controls.Clear();
        _columnCheckboxes.Clear();

        var kind = _exportKind.SelectedValue is ExportDataKind k
            ? k
            : ExportDataKind.CombinedStudentAndGrades;

        foreach (var col in DataTransferService.GetAvailableColumns(kind))
        {
            var cb = new CheckBox
            {
                Text = col.Label,
                Tag = col.Key,
                Checked = col.DefaultSelected,
                AutoSize = true,
                Margin = new Padding(0, 3, 20, 4),
                Font = new Font("Segoe UI", 9F),
                ForeColor = TextColor
            };
            _columnCheckboxes.Add(cb);
            _columnChecklistPanel.Controls.Add(cb);
        }
    }

    private void OnBrowseImportFile(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Pilih File Data Siswa / Nilai (Excel atau PDF)",
            Filter = "File Excel & PDF (*.xlsx;*.pdf)|*.xlsx;*.pdf|Excel Workbook (*.xlsx)|*.xlsx|Dokumen PDF (*.pdf)|*.pdf"
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var fallbackClass = (_importClassroom.SelectedItem as LookupItem)?.Name ?? "Kelas 1";
            var existing = _students.GetAll(includeArchived: true, academicPeriodId: _period?.Id);
            _selectedImportFilePath = dialog.FileName;
            _currentPreview = DataTransferService.PreviewImport(dialog.FileName, fallbackClass, existing);

            _importFileLabel.Text = Path.GetFileName(dialog.FileName);
            _importFileLabel.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            _importFileLabel.ForeColor = TextColor;
            _btnDeleteSelectedFile.Enabled = File.Exists(_selectedImportFilePath);

            RefreshPreviewGridDisplay();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                FindForm(),
                $"Gagal membaca file:\n{ex.Message}",
                "Gagal Membaca File",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void RefreshPreviewGridDisplay()
    {
        _previewGrid.Rows.Clear();
        foreach (var row in _currentPreview)
        {
            int idx = _previewGrid.Rows.Add(
                row.RowNumber,
                row.FullName,
                row.Nisn ?? "-",
                row.ClassroomName,
                row.DailyAverage?.ToString("0.##", CultureInfo.CurrentCulture) ?? "-",
                row.EarlySummative?.ToString("0.##", CultureInfo.CurrentCulture) ?? "-",
                row.FinalSummative?.ToString("0.##", CultureInfo.CurrentCulture) ?? "-",
                row.ActionLabel);

            if (!row.IsValid)
            {
                _previewGrid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(255, 235, 235);
            }
            else if (row.MatchedStudentId is null)
            {
                _previewGrid.Rows[idx].DefaultCellStyle.BackColor = Color.FromArgb(236, 249, 240);
            }
        }

        int validCount = _currentPreview.Count(r => r.IsValid);
        int newCount = _currentPreview.Count(r => r.IsValid && r.MatchedStudentId is null);
        int updateCount = _currentPreview.Count(r => r.IsValid && r.MatchedStudentId is not null);

        _importSummaryLabel.Text = _currentPreview.Count == 0
            ? "Pilih file .xlsx atau .pdf untuk melihat pratinjau."
            : $"Terbaca {_currentPreview.Count} baris ({newCount} siswa baru, {updateCount} siswa lama).";
        _commitImportButton.Enabled = validCount > 0;
        _btnRemovePreviewRow.Enabled = _currentPreview.Count > 0;
    }

    private void OnRemoveSelectedPreviewRow(object? sender, EventArgs e)
    {
        if (_previewGrid.CurrentRow is null)
            return;

        int rowIndex = _previewGrid.CurrentRow.Index;
        if (rowIndex < 0 || rowIndex >= _currentPreview.Count)
            return;

        _currentPreview.RemoveAt(rowIndex);
        RefreshPreviewGridDisplay();
    }

    private void OnDeleteSelectedImportFilePermanently(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_selectedImportFilePath) || !File.Exists(_selectedImportFilePath))
        {
            _selectedImportFilePath = null;
            _btnDeleteSelectedFile.Enabled = false;
            return;
        }

        string fileName = Path.GetFileName(_selectedImportFilePath);
        var confirm = MessageBox.Show(
            FindForm(),
            $"Apakah Anda yakin ingin MENGHAPUS PERMANEN file berikut dari komputer?\n\n" +
            $"Nama File: {fileName}\n" +
            $"Lokasi: {_selectedImportFilePath}\n\n" +
            $"Peringatan: File yang dihapus permanen tidak masuk ke Recycle Bin dan tidak dapat dikembalikan.",
            "Konfirmasi Hapus File Permanen",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            File.Delete(_selectedImportFilePath);
            _selectedImportFilePath = null;
            _currentPreview.Clear();
            _importFileLabel.Text = "File telah dihapus permanen";
            _importFileLabel.ForeColor = DangerRed;
            _btnDeleteSelectedFile.Enabled = false;
            RefreshPreviewGridDisplay();

            MessageBox.Show(
                FindForm(),
                $"File '{fileName}' berhasil dihapus permanen.",
                "File Dihapus Permanen",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                FindForm(),
                $"Gagal menghapus file (pastikan file tidak sedang dibuka di Excel/PDF Viewer):\n{ex.Message}",
                "Gagal Menghapus File",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void OnOpenPermanentFileCleanupDialog(object? sender, EventArgs e)
    {
        string appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "HK92");
        string backupDir = Path.Combine(appDataDir, "Backups");

        var candidateFiles = new List<FileInfo>();
        if (Directory.Exists(backupDir))
        {
            candidateFiles.AddRange(new DirectoryInfo(backupDir).GetFiles("*.*"));
        }

        using var dlg = new Form
        {
            Text = "Hapus Permanen File Tidak Perlu (Backup & Dokumen Lama)",
            ClientSize = new Size(920, 540),
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.Sizable,
            MinimumSize = new Size(760, 460),
            MaximizeBox = true,
            MinimizeBox = false,
            BackColor = Color.White,
            Font = new Font("Segoe UI", 9.2F)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(16)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblDesc = new Label
        {
            Text = "Centang file cadangan (backup) otomatis atau pilih file dokumen dari folder lain untuk dihapus permanen:",
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 8)
        };
        layout.SizeChanged += (_, _) =>
        {
            if (layout.ClientSize.Width > 40)
                lblDesc.MaximumSize = new Size(layout.ClientSize.Width - 36, 0);
        };

        var topActions = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 8)
        };

        var chkList = new CheckedListBox
        {
            Dock = DockStyle.Fill,
            CheckOnClick = true,
            HorizontalScrollbar = true,
            BorderStyle = BorderStyle.FixedSingle
        };

        var fileItems = new List<FileInfo>();

        void AddFilesToChecklist(IEnumerable<FileInfo> files)
        {
            int maxWidth = chkList.HorizontalExtent;
            using var g = chkList.CreateGraphics();
            foreach (var fi in files.OrderByDescending(f => f.LastWriteTime))
            {
                if (fileItems.Any(x => string.Equals(x.FullName, fi.FullName, StringComparison.OrdinalIgnoreCase)))
                    continue;

                fileItems.Add(fi);
                double kb = Math.Max(1, Math.Round(fi.Length / 1024.0, 1));
                string entryText = $"{fi.Name}   ({kb} KB  •  {fi.LastWriteTime:dd/MM/yyyy HH:mm})   [{fi.DirectoryName}]";
                chkList.Items.Add(entryText, false);
                int itemWidth = (int)Math.Ceiling(g.MeasureString(entryText, chkList.Font).Width) + 40;
                if (itemWidth > maxWidth)
                    maxWidth = itemWidth;
            }
            chkList.HorizontalExtent = maxWidth;
        }

        AddFilesToChecklist(candidateFiles);

        var btnAddOtherFiles = new Button
        {
            Text = "+ Pilih File Tidak Perlu dari Folder Lain...",
            AutoSize = true,
            Height = 32,
            Padding = new Padding(10, 0, 10, 0),
            BackColor = SubtleBg,
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 8, 4)
        };
        btnAddOtherFiles.FlatAppearance.BorderColor = CardBorderColor;
        btnAddOtherFiles.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Title = "Pilih File Tidak Perlu untuk Dihapus Permanen",
                Filter = "Semua File (*.*)|*.*|Dokumen Excel & PDF (*.xlsx;*.pdf;*.docx)|*.xlsx;*.pdf;*.docx",
                Multiselect = true
            };
            if (ofd.ShowDialog(dlg) == DialogResult.OK)
            {
                AddFilesToChecklist(ofd.FileNames.Select(p => new FileInfo(p)));
            }
        };

        var btnSelectAll = new Button
        {
            Text = "Centang Semua",
            AutoSize = true,
            Height = 32,
            Padding = new Padding(10, 0, 10, 0),
            BackColor = Color.White,
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 0, 4)
        };
        btnSelectAll.FlatAppearance.BorderColor = CardBorderColor;
        btnSelectAll.Click += (_, _) =>
        {
            for (int i = 0; i < chkList.Items.Count; i++)
                chkList.SetItemChecked(i, true);
        };

        topActions.Controls.Add(btnAddOtherFiles);
        topActions.Controls.Add(btnSelectAll);

        var bottomBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = true,
            Margin = new Padding(0, 10, 0, 0)
        };

        var btnDeleteChecked = new Button
        {
            Text = "Hapus Permanen File Tercentang",
            AutoSize = true,
            Height = 36,
            Padding = new Padding(14, 0, 14, 0),
            BackColor = DangerRed,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        btnDeleteChecked.FlatAppearance.BorderSize = 0;
        btnDeleteChecked.Click += (_, _) =>
        {
            var selectedIndices = chkList.CheckedIndices.Cast<int>().OrderByDescending(i => i).ToList();
            if (selectedIndices.Count == 0)
            {
                MessageBox.Show(dlg, "Centang minimal satu file terlebih dahulu.", "Belum Ada File Dipilih", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var confirm = MessageBox.Show(
                dlg,
                $"Hapus permanen {selectedIndices.Count} file yang dicentang?\n\nFile yang sudah dihapus tidak dapat dipulihkan kembali.",
                "Konfirmasi Hapus Permanen",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes)
                return;

            int deleted = 0;
            foreach (int idx in selectedIndices)
            {
                var fi = fileItems[idx];
                try
                {
                    if (fi.Exists)
                        fi.Delete();

                    fileItems.RemoveAt(idx);
                    chkList.Items.RemoveAt(idx);
                    deleted++;
                }
                catch
                {
                    // Lewati file yang sedang terkunci oleh proses lain
                }
            }

            MessageBox.Show(
                dlg,
                $"Berhasil menghapus permanen {deleted} file yang tidak diperlukan.",
                "Pembersihan File Selesai",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        };

        bottomBar.Controls.Add(btnDeleteChecked);

        layout.Controls.Add(lblDesc, 0, 0);
        layout.Controls.Add(topActions, 0, 1);
        layout.Controls.Add(chkList, 0, 2);
        layout.Controls.Add(bottomBar, 0, 3);

        dlg.Controls.Add(layout);
        dlg.ShowDialog(FindForm());
    }

    private void OnDownloadTemplate(object? sender, EventArgs e)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Simpan Template Import Excel",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            FileName = "Template_Import_Siswa_dan_Nilai.xlsx"
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var className = (_importClassroom.SelectedItem as LookupItem)?.Name ?? "Kelas 1";
            var rows = BuildExportRows(ExportDataKind.CombinedStudentAndGrades,
                (_importClassroom.SelectedItem as LookupItem)?.Id ?? 0,
                (_importSubject.SelectedItem as LookupItem)?.Id);

            if (rows.Count == 0)
            {
                rows =
                [
                    new ExportRowItem("Ahmad Fauzi", "1001", "0123456789", className, 85, 88, 90, null, null),
                    new ExportRowItem("Siti Aminah", "1002", "0123456790", className, 90, 92, 94, null, null)
                ];
            }

            DataTransferService.Export(new ExportRequest(
                dialog.FileName,
                IsPdf: false,
                ExportDataKind.CombinedStudentAndGrades,
                _period?.AcademicYear ?? "-",
                _period?.Semester ?? "-",
                className,
                (_importSubject.SelectedItem as LookupItem)?.Name ?? "Mata Pelajaran",
                new[] { "No", "FullName", "StudentNumber", "Nisn", "ClassroomName", "DailyAverage", "EarlySummative", "FinalSummative" }
                    .Select(k => k == "Nomor Induk" ? "StudentNumber" : k).ToList(),
                rows));

            MessageBox.Show(
                FindForm(),
                "Template Excel berhasil disimpan. Anda dapat mengisi atau mengedit file tersebut lalu mengimpornya kembali.",
                "Template Tersimpan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(FindForm(), ex.Message, "Gagal Membuat Template", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnCommitImport(object? sender, EventArgs e)
    {
        if (_currentPreview.Count == 0)
        {
            return;
        }

        if (_chkImportGrades.Checked && (_period is null || _importSubject.SelectedValue is not int))
        {
            MessageBox.Show(
                FindForm(),
                "Pastikan Periode Aktif dan Mata Pelajaran Tujuan sudah dipilih untuk menyimpan nilai.",
                "Periode / Mapel Belum Dipilih",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        try
        {
            var summary = DataTransferService.CommitImport(
                _currentPreview,
                _period?.Id,
                _importClassroom.SelectedValue is int cid ? cid : null,
                _importSubject.SelectedValue is int sid ? sid : null,
                _chkAddNewStudents.Checked,
                _chkUpdateExisting.Checked,
                _chkImportGrades.Checked,
                _students,
                _academic,
                _grades);

            _onDataChanged();
            UpdateExportRowCount();
            _commitImportButton.Enabled = false;

            MessageBox.Show(
                FindForm(),
                $"Import selesai dan terintegrasi ke database:\n\n" +
                $"• Siswa baru ditambahkan : {summary.InsertedStudents}\n" +
                $"• Siswa lama diperbarui  : {summary.UpdatedStudents}\n" +
                $"• Komponen nilai disimpan: {summary.SavedGradeRecords}\n" +
                $"• Baris dilewati         : {summary.SkippedRows}",
                "Import Berhasil",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                FindForm(),
                $"Terjadi kesalahan saat menyimpan data import:\n{ex.Message}",
                "Gagal Menyimpan Import",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void ExecuteExport(bool isPdf)
    {
        var selectedKeys = _columnCheckboxes
            .Where(cb => cb.Checked && cb.Tag is string)
            .Select(cb => (string)cb.Tag!)
            .ToList();

        if (selectedKeys.Count == 0)
        {
            MessageBox.Show(
                FindForm(),
                "Centang minimal satu kolom pada bagian 'Pilih Kolom Output' sebelum melakukan export.",
                "Kolom Belum Dipilih",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        var kind = _exportKind.SelectedValue is ExportDataKind k
            ? k
            : ExportDataKind.CombinedStudentAndGrades;
        int classId = _exportClassroom.SelectedValue is int cid ? cid : 0;
        int? subjectId = _exportSubject.SelectedValue is int sid ? sid : null;

        var rows = BuildExportRows(kind, classId, subjectId);
        if (rows.Count == 0)
        {
            MessageBox.Show(
                FindForm(),
                "Tidak ada data yang sesuai dengan filter kelas/mata pelajaran yang dipilih.",
                "Data Kosong",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        var classLabel = (_exportClassroom.SelectedItem as LookupItem)?.Name ?? "Semua_Kelas";
        var subjectLabel = (_exportSubject.SelectedItem as LookupItem)?.Name;
        var defaultFileName = kind == ExportDataKind.StudentsOnly
            ? $"Data_Siswa_{classLabel.Replace(' ', '_')}"
            : $"Rekap_Nilai_{subjectLabel?.Replace(' ', '_')}_{classLabel.Replace(' ', '_')}";

        using var dialog = new SaveFileDialog
        {
            Title = isPdf ? "Simpan Laporan PDF" : "Simpan Laporan Excel",
            Filter = isPdf ? "Dokumen PDF (*.pdf)|*.pdf" : "Excel Workbook (*.xlsx)|*.xlsx",
            FileName = defaultFileName + (isPdf ? ".pdf" : ".xlsx")
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            DataTransferService.Export(new ExportRequest(
                dialog.FileName,
                isPdf,
                kind,
                _period?.AcademicYear ?? "-",
                _period?.Semester ?? "-",
                classLabel,
                subjectLabel,
                selectedKeys,
                rows,
                _academic.GetSchoolProfile()));

            MessageBox.Show(
                FindForm(),
                $"File {(isPdf ? "PDF" : "Excel")} berhasil disimpan ({rows.Count} baris data).",
                "Export Berhasil",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                FindForm(),
                $"Gagal melakukan export:\n{ex.Message}",
                "Gagal Export",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void UpdateExportRowCount()
    {
        var kind = _exportKind.SelectedValue is ExportDataKind k
            ? k
            : ExportDataKind.CombinedStudentAndGrades;
        int classId = _exportClassroom.SelectedValue is int cid ? cid : 0;
        int? subjectId = _exportSubject.SelectedValue is int sid ? sid : null;

        var count = BuildExportRows(kind, classId, subjectId).Count;
        _exportPreviewCountLabel.Text = $"Siap di-export: {count} baris data sesuai filter.";
    }

    private List<ExportRowItem> BuildExportRows(ExportDataKind kind, int classroomId, int? subjectId)
    {
        var allStudents = _students.GetAll(includeArchived: false, academicPeriodId: _period?.Id);
        var studentLookup = allStudents.ToDictionary(s => s.Id);

        if (kind == ExportDataKind.StudentsOnly || _period is null || subjectId is null)
        {
            return allStudents
                .Where(s => classroomId == 0 || s.ClassroomId == classroomId)
                .Select(s => new ExportRowItem(
                    s.FullName,
                    s.StudentNumber,
                    s.Nisn,
                    s.ClassroomName,
                    null,
                    null,
                    null,
                    null,
                    null))
                .ToList();
        }

        var targetClassrooms = classroomId == 0
            ? _academic.GetClassrooms().ToList()
            : _academic.GetClassrooms().Where(c => c.Id == classroomId).ToList();

        var result = new List<ExportRowItem>();
        foreach (var cls in targetClassrooms)
        {
            foreach (var g in _grades.GetRows(_period.Id, cls.Id, subjectId.Value))
            {
                studentLookup.TryGetValue(g.StudentId, out var st);
                result.Add(new ExportRowItem(
                    g.FullName,
                    st?.StudentNumber,
                    st?.Nisn ?? g.StudentNumber,
                    cls.Name,
                    g.DailyAverage,
                    g.EarlySummative,
                    g.FinalSummative,
                    g.FinalScore,
                    g.Status));
            }
        }

        return result;
    }

    private static Panel CreateCardPanel()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White
        };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorderColor);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
        };
        return panel;
    }

    private static Label CreateFieldLabel(string text) => new()
    {
        Text = text,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.BottomLeft,
        ForeColor = TextColor,
        Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
    };
}