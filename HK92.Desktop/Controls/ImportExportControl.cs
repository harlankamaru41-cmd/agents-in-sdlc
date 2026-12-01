using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;

namespace HK92.Desktop.Controls;

public sealed class ImportExportControl : UserControl
{
    private static readonly Color Aubergine = Color.FromArgb(119, 33, 111);
    private static readonly Color OrangeAccent = Color.FromArgb(233, 84, 32);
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
    private readonly DataGridView _previewGrid = new();
    private readonly Label _importSummaryLabel = new();
    private readonly Button _commitImportButton = new();
    private List<ImportPreviewRow> _currentPreview = [];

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
        Padding = new Padding(18);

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
        splitContainer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        splitContainer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 16));
        splitContainer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        splitContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        splitContainer.Controls.Add(BuildImportCard(), 0, 0);
        splitContainer.Controls.Add(BuildExportCard(), 2, 0);

        Controls.Add(splitContainer);
    }

    // =========================================================================
    // KOLOM 1 (KIRI): PANEL IMPORT EXCEL & PDF
    // =========================================================================
    private Control BuildImportCard()
    {
        var card = CreateCardPanel();
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(18),
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));  // Header
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));  // Target Kelas & Mapel
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));  // Opsi Integrasi Siswa
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));  // Tombol Pilih File & Template
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // Tabel Pratinjau
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));  // Footer Simpan

        // 1. Header Import
        var header = new Panel { Dock = DockStyle.Fill };
        header.Controls.Add(new Label
        {
            Text = "1. IMPORT DATA (Excel & PDF)",
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = Aubergine,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold)
        });
        header.Controls.Add(new Label
        {
            Text = "Baca file .xlsx / .pdf, cocokkan dengan Data Siswa, dan pratinjau sebelum simpan.",
            Location = new Point(0, 26),
            AutoSize = true,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 8.8F)
        });
        layout.Controls.Add(header, 0, 0);

        // 2. Target Kelas & Mata Pelajaran
        var targetGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Margin = Padding.Empty
        };
        targetGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        targetGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        targetGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        targetGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

        targetGrid.Controls.Add(CreateFieldLabel("Kelas Tujuan (Jika file tanpa kolom Kelas)"), 0, 0);
        targetGrid.Controls.Add(CreateFieldLabel("Mata Pelajaran Tujuan (Untuk Nilai)"), 1, 0);

        _importClassroom.Dock = DockStyle.Fill;
        _importClassroom.DropDownStyle = ComboBoxStyle.DropDownList;
        _importClassroom.Margin = new Padding(0, 2, 8, 0);

        _importSubject.Dock = DockStyle.Fill;
        _importSubject.DropDownStyle = ComboBoxStyle.DropDownList;
        _importSubject.Margin = new Padding(8, 2, 0, 0);

        targetGrid.Controls.Add(_importClassroom, 0, 1);
        targetGrid.Controls.Add(_importSubject, 1, 1);
        layout.Controls.Add(targetGrid, 0, 1);

        // 3. Opsi Integrasi Data Siswa
        var optionsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = SubtleBg,
            Padding = new Padding(10, 6, 10, 6),
            Margin = new Padding(0, 2, 0, 4)
        };
        _chkAddNewStudents.Text = "Otomatis tambahkan siswa baru ke Data Siswa (jika NISN/Nama belum ada)";
        _chkAddNewStudents.Checked = true;
        _chkAddNewStudents.AutoSize = true;
        _chkAddNewStudents.Font = new Font("Segoe UI", 8.8F);

        _chkUpdateExisting.Text = "Perbarui biodata & penempatan kelas siswa lama yang cocok";
        _chkUpdateExisting.Checked = true;
        _chkUpdateExisting.AutoSize = true;
        _chkUpdateExisting.Font = new Font("Segoe UI", 8.8F);

        _chkImportGrades.Text = "Simpan kolom nilai (NH / Sumatif Awal / Sumatif Akhir) jika tersedia di file";
        _chkImportGrades.Checked = true;
        _chkImportGrades.AutoSize = true;
        _chkImportGrades.Font = new Font("Segoe UI", 8.8F);

        optionsPanel.Controls.Add(_chkAddNewStudents);
        optionsPanel.Controls.Add(_chkUpdateExisting);
        optionsPanel.Controls.Add(_chkImportGrades);
        layout.Controls.Add(optionsPanel, 0, 2);

        // 4. Baris Tombol Pilih File & Template
        var fileBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty,
            Padding = new Padding(0, 4, 0, 0)
        };

        var btnBrowse = new Button
        {
            Text = "Pilih File Excel / PDF...",
            Width = 175,
            Height = 34,
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        btnBrowse.FlatAppearance.BorderSize = 0;
        btnBrowse.Click += OnBrowseImportFile;

        var btnTemplate = new Button
        {
            Text = "Unduh Template Excel",
            Width = 160,
            Height = 34,
            BackColor = Color.White,
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(8, 0, 10, 0),
            Font = new Font("Segoe UI", 8.8F)
        };
        btnTemplate.FlatAppearance.BorderColor = CardBorderColor;
        btnTemplate.Click += OnDownloadTemplate;

        _importFileLabel.Text = "Belum ada file dipilih";
        _importFileLabel.AutoSize = true;
        _importFileLabel.ForeColor = MutedTextColor;
        _importFileLabel.Padding = new Padding(0, 8, 0, 0);
        _importFileLabel.Font = new Font("Segoe UI", 8.5F, FontStyle.Italic);

        fileBar.Controls.Add(btnBrowse);
        fileBar.Controls.Add(btnTemplate);
        fileBar.Controls.Add(_importFileLabel);
        layout.Controls.Add(fileBar, 0, 3);

        // 5. Tabel Pratinjau Import
        ConfigurePreviewGrid();
        layout.Controls.Add(_previewGrid, 0, 4);

        // 6. Footer Status & Tombol Simpan Import
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 6, 0, 0)
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _importSummaryLabel.Text = "Pilih file .xlsx atau .pdf untuk melihat pratinjau.";
        _importSummaryLabel.Dock = DockStyle.Fill;
        _importSummaryLabel.TextAlign = ContentAlignment.MiddleLeft;
        _importSummaryLabel.ForeColor = MutedTextColor;
        _importSummaryLabel.Font = new Font("Segoe UI", 8.8F);

        _commitImportButton.Text = "Simpan Hasil Import";
        _commitImportButton.Dock = DockStyle.Fill;
        _commitImportButton.BackColor = OrangeAccent;
        _commitImportButton.ForeColor = Color.White;
        _commitImportButton.FlatStyle = FlatStyle.Flat;
        _commitImportButton.Cursor = Cursors.Hand;
        _commitImportButton.Enabled = false;
        _commitImportButton.Font = new Font("Segoe UI", 9.2F, FontStyle.Bold);
        _commitImportButton.FlatAppearance.BorderSize = 0;
        _commitImportButton.Click += OnCommitImport;

        footer.Controls.Add(_importSummaryLabel, 0, 0);
        footer.Controls.Add(_commitImportButton, 1, 0);
        layout.Controls.Add(footer, 0, 5);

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
            Padding = new Padding(18),
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));  // Header
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));  // Jenis Data Export
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));  // Filter Kelas & Mapel
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // Checklist Kolom
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));  // Info Jumlah Baris
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));  // Tombol Export Excel & PDF

        // 1. Header Export
        var header = new Panel { Dock = DockStyle.Fill };
        header.Controls.Add(new Label
        {
            Text = "2. EXPORT DATA (Excel & PDF)",
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = Aubergine,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold)
        });
        header.Controls.Add(new Label
        {
            Text = "Sesuaikan jenis data dan kolom yang ingin dicetak ke Excel (.xlsx) atau PDF (.pdf).",
            Location = new Point(0, 26),
            AutoSize = true,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 8.8F)
        });
        layout.Controls.Add(header, 0, 0);

        // 2. Jenis Data Export
        var kindPanel = new Panel { Dock = DockStyle.Fill };
        kindPanel.Controls.Add(new Label
        {
            Text = "Jenis Data yang Akan Di-Export",
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold)
        });
        _exportKind.Location = new Point(0, 22);
        _exportKind.Width = 420;
        _exportKind.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _exportKind.DropDownStyle = ComboBoxStyle.DropDownList;
        _exportKind.SelectedIndexChanged += (_, _) =>
        {
            _exportSubject.Enabled = _exportKind.SelectedValue is ExportDataKind kind && kind != ExportDataKind.StudentsOnly;
            RebuildExportColumnCheckboxes();
            UpdateExportRowCount();
        };
        kindPanel.Controls.Add(_exportKind);
        layout.Controls.Add(kindPanel, 0, 1);

        // 3. Filter Kelas & Mata Pelajaran
        var filterGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Margin = Padding.Empty
        };
        filterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        filterGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        filterGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        filterGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));

        filterGrid.Controls.Add(CreateFieldLabel("Filter Kelas"), 0, 0);
        filterGrid.Controls.Add(CreateFieldLabel("Mata Pelajaran"), 1, 0);

        _exportClassroom.Dock = DockStyle.Fill;
        _exportClassroom.DropDownStyle = ComboBoxStyle.DropDownList;
        _exportClassroom.Margin = new Padding(0, 2, 8, 0);
        _exportClassroom.SelectedIndexChanged += (_, _) => UpdateExportRowCount();

        _exportSubject.Dock = DockStyle.Fill;
        _exportSubject.DropDownStyle = ComboBoxStyle.DropDownList;
        _exportSubject.Margin = new Padding(8, 2, 0, 0);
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
        colBox.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        colBox.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var colHeader = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty
        };
        colHeader.Controls.Add(new Label
        {
            Text = "Pilih Kolom Output:",
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Padding = new Padding(0, 3, 12, 0)
        });

        var selectAllLink = new LinkLabel
        {
            Text = "Pilih semua",
            AutoSize = true,
            Padding = new Padding(0, 3, 8, 0),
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
            Padding = new Padding(0, 3, 0, 0),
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
        _exportPreviewCountLabel.Font = new Font("Segoe UI", 8.8F);
        layout.Controls.Add(_exportPreviewCountLabel, 0, 4);

        // 6. Dua Tombol Terpisah: Export Excel & Export PDF
        var exportButtons = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 4, 0, 0)
        };
        exportButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        exportButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        exportButtons.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var btnExportExcel = new Button
        {
            Text = "Export ke Excel (.xlsx)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 6, 0),
            BackColor = Color.FromArgb(33, 115, 70),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9.2F, FontStyle.Bold)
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
            Font = new Font("Segoe UI", 9.2F, FontStyle.Bold)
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
        _previewGrid.ReadOnly = true;
        _previewGrid.RowHeadersVisible = false;
        _previewGrid.BackgroundColor = Color.White;
        _previewGrid.BorderStyle = BorderStyle.FixedSingle;
        _previewGrid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _previewGrid.ColumnHeadersHeight = 36;
        _previewGrid.EnableHeadersVisualStyles = false;
        _previewGrid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(247, 246, 244),
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold)
        };
        _previewGrid.DefaultCellStyle = new DataGridViewCellStyle
        {
            Font = new Font("Segoe UI", 8.8F),
            Padding = new Padding(4)
        };

        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "RowNo", HeaderText = "No", Width = 40 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "FullName", HeaderText = "Nama Siswa", Width = 155 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Nisn", HeaderText = "NISN", Width = 100 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Class", HeaderText = "Kelas", Width = 80 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "NH", HeaderText = "NH", Width = 55 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Early", HeaderText = "S.Awal", Width = 62 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Final", HeaderText = "S.Akhir", Width = 65 });
        _previewGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status Sinkronisasi", Width = 140 });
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
            _currentPreview = DataTransferService.PreviewImport(dialog.FileName, fallbackClass, existing);

            _importFileLabel.Text = Path.GetFileName(dialog.FileName);
            _importFileLabel.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            _importFileLabel.ForeColor = TextColor;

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

            _importSummaryLabel.Text = $"Terbaca {_currentPreview.Count} baris ({newCount} siswa baru, {updateCount} siswa lama).";
            _commitImportButton.Enabled = validCount > 0;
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

