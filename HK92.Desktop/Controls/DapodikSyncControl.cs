using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using HK92.Desktop.Services.Dapodik;
using HK92.Desktop.Theme;

namespace HK92.Desktop.Controls;

public sealed class DapodikSyncControl : UserControl
{
    private readonly DapodikSyncRepository _repository;
    private readonly DapodikClientService _client;
    private readonly Action? _onDataChanged;

    private TextBox _txtBaseUrl = null!;
    private TextBox _txtNpsn = null!;
    private TextBox _txtToken = null!;
    private TextBox _txtSemesterId = null!;
    private Label _lblConnBadge = null!;
    private Label _lblStatusBanner = null!;

    private Button _btnSaveConfig = null!;
    private Button _btnTestConnection = null!;
    private Button _btnPullMaster = null!;
    private Button _btnRefreshPreview = null!;
    private Button _btnPushGrades = null!;
    private Button _btnExportFallback = null!;

    private DataGridView _dgvPreview = null!;
    private DataGridView _dgvLogs = null!;
    private List<DapodikGradePushItem> _currentItems = new();

    public DapodikSyncControl(Action? onDataChanged = null)
    {
        _repository = new DapodikSyncRepository();
        _client = new DapodikClientService();
        _onDataChanged = onDataChanged;

        Dock = DockStyle.Fill;
        BackColor = UbuntuTheme.PrimaryBackground;
        Font = UbuntuTheme.FontBody;

        BuildLayout();
        LoadInitialState();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _client.Dispose();
        base.Dispose(disposing);
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UbuntuTheme.PrimaryBackground,
            Margin = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 168));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 64));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 36));

        // 1. Kartu Konfigurasi Koneksi Web Service Dapodik
        var configCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            CornerRadius = 14,
            Padding = new Padding(16, 12, 16, 12),
            Margin = new Padding(0, 0, 0, 8)
        };

        var cfgGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 3,
            BackColor = Color.Transparent
        };
        cfgGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        cfgGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 14));
        cfgGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
        cfgGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12));
        cfgGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22));
        cfgGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
        cfgGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        cfgGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        cfgGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var lblHeader = new Label
        {
            Text = "Konfigurasi Web Service Dapodik Lokal (Standar Port 5774)",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UbuntuTheme.FontSection,
            ForeColor = UbuntuTheme.TextPrimary
        };
        cfgGrid.Controls.Add(lblHeader, 0, 0);
        cfgGrid.SetColumnSpan(lblHeader, 3);

        _lblConnBadge = new Label
        {
            Text = "● STATUS: BELUM DIUJI",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleRight,
            Font = UbuntuTheme.FontCaptionBold,
            ForeColor = UbuntuTheme.TextSecondary
        };
        cfgGrid.Controls.Add(_lblConnBadge, 3, 0);
        cfgGrid.SetColumnSpan(_lblConnBadge, 2);

        cfgGrid.Controls.Add(CreateFieldGroup("URL Host Dapodik", out _txtBaseUrl), 0, 1);
        cfgGrid.Controls.Add(CreateFieldGroup("NPSN Sekolah", out _txtNpsn), 1, 1);
        cfgGrid.Controls.Add(CreateFieldGroup("Token Web Service Dapodik", out _txtToken), 2, 1);
        cfgGrid.Controls.Add(CreateFieldGroup("Semester ID", out _txtSemesterId), 3, 1);

        var connBtnPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(4, 17, 0, 0),
            BackColor = Color.Transparent
        };
        _btnSaveConfig = CreateButton("Simpan", UbuntuTheme.SecondaryBackground, UbuntuTheme.TextPrimary, 84);
        _btnSaveConfig.Click += (_, _) => SaveCurrentConfig();

        _btnTestConnection = CreateButton("Uji Koneksi", UbuntuTheme.PrimaryBrand, Color.White, 112);
        _btnTestConnection.Click += async (_, _) => await TestConnectionAsync();

        connBtnPanel.Controls.Add(_btnSaveConfig);
        connBtnPanel.Controls.Add(_btnTestConnection);
        cfgGrid.Controls.Add(connBtnPanel, 4, 1);

        var actionBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0),
            BackColor = Color.Transparent
        };

        _btnPullMaster = CreateButton("⬇ Tarik Data Master Dapodik", UbuntuTheme.SecondaryBrand, Color.White, 210);
        _btnPullMaster.Click += async (_, _) => await PullMasterDataAsync();

        _btnRefreshPreview = CreateButton("🔄 Muat Pratinjau Nilai", UbuntuTheme.SecondaryBackground, UbuntuTheme.TextPrimary, 165);
        _btnRefreshPreview.Click += (_, _) => LoadGradePreview();

        _btnPushGrades = CreateButton("⬆ Kirim Nilai ke Dapodik / e-Rapor", ColorTranslator.FromHtml("#2E7D32"), Color.White, 235);
        _btnPushGrades.Click += async (_, _) => await PushGradesAsync();

        _btnExportFallback = CreateButton("📊 Ekspor Excel Cadangan e-Rapor", ColorTranslator.FromHtml("#00695C"), Color.White, 225);
        _btnExportFallback.Click += (_, _) => ExportFallbackExcel();

        actionBar.Controls.Add(_btnPullMaster);
        actionBar.Controls.Add(_btnRefreshPreview);
        actionBar.Controls.Add(_btnPushGrades);
        actionBar.Controls.Add(_btnExportFallback);
        cfgGrid.Controls.Add(actionBar, 0, 2);
        cfgGrid.SetColumnSpan(actionBar, 5);

        configCard.Controls.Add(cfgGrid);
        root.Controls.Add(configCard, 0, 0);

        // 2. Kartu Pratinjau Nilai Siap Kirim
        var previewCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            CornerRadius = 14,
            Padding = new Padding(16, 12, 16, 12),
            Margin = new Padding(0, 0, 0, 8)
        };

        var prevLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent
        };
        prevLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        prevLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        prevLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblStatusBanner = new Label
        {
            Text = "Pratinjau paket nilai akhir rapor siap sinkronisasi (otomatis backup SQLite sebelum tarik/kirim data).",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UbuntuTheme.FontBodyBold,
            ForeColor = UbuntuTheme.TextPrimary
        };
        prevLayout.Controls.Add(_lblStatusBanner, 0, 0);

        _dgvPreview = CreateConfiguredGrid();
        _dgvPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Kelas", DataPropertyName = "ClassroomName", Width = 64 });
        _dgvPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "NISN", DataPropertyName = "Nisn", Width = 105 });
        _dgvPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nama Peserta Didik", DataPropertyName = "StudentName", Width = 190 });
        _dgvPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Mata Pelajaran", DataPropertyName = "SubjectName", Width = 165 });
        _dgvPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Nilai", DataPropertyName = "FinalScore", Width = 62 });
        _dgvPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Pred", DataPropertyName = "Predicate", Width = 54 });
        _dgvPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Deskripsi Capaian Kompetensi", DataPropertyName = "CompetencyDescription", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _dgvPreview.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "UUID Dapodik", DataPropertyName = "PesertaDidikId", Width = 130 });
        prevLayout.Controls.Add(_dgvPreview, 0, 1);

        previewCard.Controls.Add(prevLayout);
        root.Controls.Add(previewCard, 0, 1);

        // 3. Kartu Log Riwayat Sinkronisasi
        var logCard = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            CornerRadius = 14,
            Padding = new Padding(16, 10, 16, 10)
        };

        var logLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent
        };
        logLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        logLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        logLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        logLayout.Controls.Add(new Label
        {
            Text = "Log Riwayat Sinkronisasi Dapodik & e-Rapor",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UbuntuTheme.FontSection,
            ForeColor = UbuntuTheme.TextPrimary
        }, 0, 0);

        _dgvLogs = CreateConfiguredGrid();
        _dgvLogs.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Waktu", DataPropertyName = "Timestamp", Width = 145 });
        _dgvLogs.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Arah / Proses", DataPropertyName = "Direction", Width = 175 });
        _dgvLogs.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Keterangan Hasil", DataPropertyName = "Summary", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        logLayout.Controls.Add(_dgvLogs, 0, 1);

        logCard.Controls.Add(logLayout);
        root.Controls.Add(logCard, 0, 2);

        Controls.Add(root);
    }

    private static Control CreateFieldGroup(string labelText, out TextBox textBox)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 8, 0), BackColor = Color.Transparent };
        var lbl = new Label
        {
            Text = labelText,
            Dock = DockStyle.Top,
            Height = 18,
            Font = UbuntuTheme.FontCaptionBold,
            ForeColor = UbuntuTheme.TextSecondary
        };
        textBox = new TextBox
        {
            Dock = DockStyle.Top,
            Font = UbuntuTheme.FontBody,
            BorderStyle = BorderStyle.FixedSingle
        };
        panel.Controls.Add(textBox);
        panel.Controls.Add(lbl);
        return panel;
    }

    private static Button CreateButton(string text, Color back, Color fore, int width)
    {
        return new Button
        {
            Text = text,
            BackColor = back,
            ForeColor = fore,
            FlatStyle = FlatStyle.Flat,
            Font = UbuntuTheme.FontBodyBold,
            Width = width,
            Height = 32,
            Margin = new Padding(0, 0, 8, 0),
            Cursor = Cursors.Hand
        };
    }

    private static DataGridView CreateConfiguredGrid()
    {
        return new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            GridColor = UbuntuTheme.CardBorder,
            EnableHeadersVisualStyles = false,
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = UbuntuTheme.SecondaryBrand,
                ForeColor = Color.White,
                Font = UbuntuTheme.FontCaptionBold
            }
        };
    }

    private void LoadInitialState()
    {
        var cfg = _repository.LoadConfig();
        _txtBaseUrl.Text = cfg.BaseUrl;
        _txtNpsn.Text = cfg.Npsn;
        _txtToken.Text = cfg.WebServiceToken;
        _txtSemesterId.Text = cfg.SemesterId;
        if (!string.IsNullOrWhiteSpace(cfg.LastTestedAt))
            _lblConnBadge.Text = $"● TERAKHIR DIUJI: {cfg.LastTestedAt}";

        LoadGradePreview();
        RefreshLogs();
    }

    private DapodikConnectionConfig ReadConfigFromForm() => new()
    {
        BaseUrl = _txtBaseUrl.Text.Trim(),
        Npsn = _txtNpsn.Text.Trim(),
        WebServiceToken = _txtToken.Text.Trim(),
        SemesterId = string.IsNullOrWhiteSpace(_txtSemesterId.Text) ? "20261" : _txtSemesterId.Text.Trim()
    };

    private void SaveCurrentConfig()
    {
        var cfg = ReadConfigFromForm();
        _repository.SaveConfig(cfg);
        SetBanner("Konfigurasi koneksi Web Service Dapodik berhasil disimpan.", false);
    }

    private async Task TestConnectionAsync()
    {
        SetBusy(true);
        try
        {
            var cfg = ReadConfigFromForm();
            var result = await _client.TestConnectionAsync(cfg);
            cfg.LastTestedAt = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            cfg.LastStatusMessage = result.Message;
            _repository.SaveConfig(cfg);

            _lblConnBadge.Text = result.IsConnected ? "● TERHUBUNG (PORT 5774)" : "● TERPUTUS / OFFLINE";
            _lblConnBadge.ForeColor = result.IsConnected ? ColorTranslator.FromHtml("#2E7D32") : ColorTranslator.FromHtml("#C62828");
            SetBanner(result.Message, !result.IsConnected);
            _repository.AppendSyncLog("Uji Koneksi", result.Message, result.IsConnected);
            RefreshLogs();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task PullMasterDataAsync()
    {
        var cfg = ReadConfigFromForm();
        _repository.SaveConfig(cfg);

        SetBusy(true);
        try
        {
            var test = await _client.TestConnectionAsync(cfg);
            if (!test.IsConnected)
            {
                SetBanner(test.Message, true);
                MessageBox.Show(test.Message, "Dapodik Tidak Terjangkau", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var schools = await _client.GetSekolahAsync(cfg);
            var gtks = await _client.GetGtkAsync(cfg);
            var rombels = await _client.GetRombonganBelajarAsync(cfg);
            var students = await _client.GetPesertaDidikAsync(cfg);

            var confirm = MessageBox.Show(
                $"Data master ditemukan dari Dapodik Lokal:\n" +
                $"• Sekolah: {schools.FirstOrDefault()?.Nama ?? test.SchoolName}\n" +
                $"• GTK / Pendidik: {gtks.Count} orang\n" +
                $"• Rombongan Belajar: {rombels.Count} rombel\n" +
                $"• Peserta Didik: {students.Count} siswa\n\n" +
                $"Aplikasi akan membuat backup database otomatis terlebih dahulu sebelum menyinkronkan data ke HK92. Lanjutkan?",
                "Konfirmasi Tarik Data Dapodik",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;

            var (clsCount, stCount) = _repository.ApplyMasterPullFromDapodik(schools.FirstOrDefault(), gtks, rombels, students);
            string msg = $"Tarik Data Master selesai: {clsCount} rombel & {stCount} peserta didik disinkronkan (auto-backup database tersimpan).";
            _repository.AppendSyncLog("Tarik Master (Pull)", msg, true);
            SetBanner(msg, false);
            RefreshLogs();
            LoadGradePreview();
            _onDataChanged?.Invoke();
        }
        catch (Exception ex)
        {
            string err = $"Gagal menarik data master Dapodik: {ex.Message}";
            _repository.AppendSyncLog("Tarik Master (Pull)", err, false);
            SetBanner(err, true);
            RefreshLogs();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void LoadGradePreview()
    {
        string semId = string.IsNullOrWhiteSpace(_txtSemesterId.Text) ? "20261" : _txtSemesterId.Text.Trim();
        _currentItems = _repository.BuildGradePushPreview(semId);
        _dgvPreview.DataSource = null;
        _dgvPreview.DataSource = _currentItems;

        int mappedCount = _currentItems.Count(x => x.IsReadyForWebService);
        SetBanner($"Pratinjau memuat {_currentItems.Count} baris nilai rapor ({mappedCount} terpetakan dengan UUID Dapodik).", false);
    }

    private async Task PushGradesAsync()
    {
        LoadGradePreview();
        if (_currentItems.Count == 0)
        {
            SetBanner("Belum ada nilai akhir pada menu Input Rapor yang siap dikirim.", true);
            return;
        }

        var confirm = MessageBox.Show(
            $"Anda akan mengirimkan {_currentItems.Count} baris nilai akhir & deskripsi capaian kompetensi ke Web Service Dapodik/e-Rapor.\n" +
            $"Backup database otomatis akan dibuat sebelum proses pengiriman. Lanjutkan?",
            "Konfirmasi Kirim Nilai",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
            return;

        SetBusy(true);
        try
        {
            _repository.CreateDatabaseBackup();
            var cfg = ReadConfigFromForm();
            var (ok, msg) = await _client.PushGradesAsync(cfg, _currentItems);
            _repository.AppendSyncLog("Kirim Nilai (Push)", msg, ok);
            SetBanner(msg, !ok);
            RefreshLogs();
            MessageBox.Show(msg, ok ? "Pengiriman Berhasil" : "Informasi Pengiriman", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ExportFallbackExcel()
    {
        LoadGradePreview();
        if (_currentItems.Count == 0)
        {
            SetBanner("Belum ada data nilai rapor untuk diekspor ke template cadangan e-Rapor.", true);
            return;
        }

        using var sfd = new SaveFileDialog
        {
            Title = "Simpan File Cadangan Impor e-Rapor",
            FileName = $"Paket_Nilai_eRapor_{DateTime.Now:yyyyMMdd_HHmm}.xlsx",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx"
        };

        if (sfd.ShowDialog() != DialogResult.OK)
            return;

        _repository.ExportERaporFallbackExcel(sfd.FileName, _currentItems);
        string msg = $"Berhasil mengekspor {_currentItems.Count} baris nilai ke file cadangan e-Rapor: {Path.GetFileName(sfd.FileName)}";
        _repository.AppendSyncLog("Ekspor Cadangan Excel", msg, true);
        SetBanner(msg, false);
        RefreshLogs();
        Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
    }

    private void RefreshLogs()
    {
        _dgvLogs.DataSource = null;
        _dgvLogs.DataSource = _repository.GetRecentLogs();
    }

    private void SetBanner(string text, bool isError)
    {
        _lblStatusBanner.Text = text;
        _lblStatusBanner.ForeColor = isError ? ColorTranslator.FromHtml("#C62828") : UbuntuTheme.TextPrimary;
    }

    private void SetBusy(bool busy)
    {
        _btnTestConnection.Enabled = !busy;
        _btnPullMaster.Enabled = !busy;
        _btnPushGrades.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }
}