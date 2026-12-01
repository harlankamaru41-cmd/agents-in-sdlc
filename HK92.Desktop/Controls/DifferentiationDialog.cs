using System.Drawing;
using System.Text;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using HK92.Desktop.Services;

namespace HK92.Desktop.Controls;

public sealed class DifferentiationDialog : Form
{
    private readonly SchoolProfile _school;
    private readonly AcademicPeriod? _period;
    private readonly GradingSettings _settings;
    private readonly string _classroomName;
    private readonly string _subjectName;
    private readonly IReadOnlyList<GradeRow> _grades;
    private readonly IReadOnlyList<DailyGradeRow>? _dailyGrades;

    private readonly DifferentiationAssistService _assistService = new();
    private readonly LessonPlanExportService _exportService = new();
    private readonly Database _database = new();

    private readonly ComboBox _phaseBox = new();
    private readonly TextBox _topicBox = new();
    private readonly RadioButton _offlineRadio = new();
    private readonly RadioButton _geminiRadio = new();
    private readonly TextBox _apiKeyBox = new();
    private readonly Button _generateButton = new();
    private readonly Label _statusLabel = new();

    private readonly Label _groupALabel = new();
    private readonly Label _groupBLabel = new();
    private readonly Label _groupCLabel = new();
    private readonly Label _diagnosticNoteLabel = new();

    private readonly TextBox _previewBox = new();
    private readonly Button _exportWordButton = new();
    private readonly Button _closeButton = new();

    private DifferentiationAnalysisResult _currentAnalysis;

    public DifferentiationDialog(
        SchoolProfile school,
        AcademicPeriod? period,
        GradingSettings settings,
        string classroomName,
        string subjectName,
        IReadOnlyList<GradeRow> grades,
        IReadOnlyList<DailyGradeRow>? dailyGrades = null)
    {
        _school = school;
        _period = period;
        _settings = settings;
        _classroomName = classroomName;
        _subjectName = subjectName;
        _grades = grades;
        _dailyGrades = (dailyGrades is { Count: > 0 }) ? dailyGrades : _database.GetDailyGradeRowsForAnalysis(_period?.Id, _classroomName, _subjectName);

        Text = $"Analisis Diagnostik & LKPD Berdiferensiasi — {subjectName} ({classroomName})";
        Size = new Size(1060, 720);
        MinimumSize = new Size(920, 620);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9.5F);

        BuildLayout();
        BindInitialData();

        _currentAnalysis = RunAnalysis();
        UpdateDiagnosticSummary(_currentAnalysis);
        _previewBox.Text = _assistService.BuildOfflineTemplate(_school, _period, _currentAnalysis);
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(18),
            Margin = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 130)); // Ringkasan Diagnostik
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));  // Konfigurasi Topik & Mode
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // Preview Dokumen
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));  // Tombol Aksi Bawah

        // 1. Panel Ringkasan Kelompok A, B, C
        var summaryGroup = new GroupBox
        {
            Text = "Hasil Pemetaan Diagnostik Otomatis (Berbasis KKTP)",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 51, 51),
            Padding = new Padding(12, 8, 12, 8)
        };

        var summaryGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2
        };
        summaryGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        summaryGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        summaryGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 72));
        summaryGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 28));

        ConfigureGroupLabel(_groupALabel, Color.FromArgb(254, 242, 242), Color.FromArgb(153, 27, 27));
        ConfigureGroupLabel(_groupBLabel, Color.FromArgb(254, 252, 232), Color.FromArgb(133, 77, 14));
        ConfigureGroupLabel(_groupCLabel, Color.FromArgb(240, 253, 244), Color.FromArgb(22, 101, 52));

        summaryGrid.Controls.Add(_groupALabel, 0, 0);
        summaryGrid.Controls.Add(_groupBLabel, 1, 0);
        summaryGrid.Controls.Add(_groupCLabel, 2, 0);

        _diagnosticNoteLabel.Dock = DockStyle.Fill;
        _diagnosticNoteLabel.Font = new Font("Segoe UI", 8.75F, FontStyle.Italic);
        _diagnosticNoteLabel.ForeColor = Color.FromArgb(85, 85, 85);
        _diagnosticNoteLabel.TextAlign = ContentAlignment.MiddleLeft;
        summaryGrid.Controls.Add(_diagnosticNoteLabel, 0, 1);
        summaryGrid.SetColumnSpan(_diagnosticNoteLabel, 3);

        summaryGroup.Controls.Add(summaryGrid);
        root.Controls.Add(summaryGroup, 0, 0);

        // 2. Panel Input Topik & Mode Generator
        var configGroup = new GroupBox
        {
            Text = "Pengaturan Materi & Mode Penyusunan LKPD",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 51, 51),
            Padding = new Padding(12, 8, 12, 8)
        };

        var configFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = Padding.Empty
        };

        configFlow.Controls.Add(CreateInlineLabel("Fase:"));
        _phaseBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _phaseBox.Width = 105;
        _phaseBox.Font = new Font("Segoe UI", 9.5F);
        _phaseBox.Items.AddRange(new object[] { "Fase A", "Fase B", "Fase C" });
        _phaseBox.Margin = new Padding(0, 8, 12, 0);
        configFlow.Controls.Add(_phaseBox);

        configFlow.Controls.Add(CreateInlineLabel("Topik/Materi:"));
        _topicBox.Width = 220;
        _topicBox.Font = new Font("Segoe UI", 9.5F);
        _topicBox.Margin = new Padding(0, 8, 14, 0);
        configFlow.Controls.Add(_topicBox);

        _offlineRadio.Text = "Template Offline";
        _offlineRadio.AutoSize = true;
        _offlineRadio.Font = new Font("Segoe UI", 9F);
        _offlineRadio.Checked = true;
        _offlineRadio.Margin = new Padding(0, 10, 10, 0);
        _offlineRadio.CheckedChanged += (_, _) => ToggleApiKeyInput();
        configFlow.Controls.Add(_offlineRadio);

        _geminiRadio.Text = "Gemini AI";
        _geminiRadio.AutoSize = true;
        _geminiRadio.Font = new Font("Segoe UI", 9F);
        _geminiRadio.Margin = new Padding(0, 10, 8, 0);
        _geminiRadio.CheckedChanged += (_, _) => ToggleApiKeyInput();
        configFlow.Controls.Add(_geminiRadio);

        _apiKeyBox.Width = 145;
        _apiKeyBox.Font = new Font("Segoe UI", 9F);
        _apiKeyBox.PlaceholderText = "API Key Gemini...";
        _apiKeyBox.UseSystemPasswordChar = true;
        _apiKeyBox.Enabled = false;
        _apiKeyBox.Margin = new Padding(0, 8, 12, 0);
        configFlow.Controls.Add(_apiKeyBox);

        _generateButton.Text = "Susun Ulang LKPD";
        _generateButton.AutoSize = true;
        _generateButton.Height = 32;
        _generateButton.BackColor = Color.FromArgb(37, 99, 235);
        _generateButton.ForeColor = Color.White;
        _generateButton.FlatStyle = FlatStyle.Flat;
        _generateButton.FlatAppearance.BorderSize = 0;
        _generateButton.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _generateButton.Padding = new Padding(10, 4, 10, 4);
        _generateButton.Margin = new Padding(0, 6, 0, 0);
        _generateButton.Click += async (_, _) => await GenerateContentAsync();
        configFlow.Controls.Add(_generateButton);

        configGroup.Controls.Add(configFlow);
        root.Controls.Add(configGroup, 0, 1);

        // 3. Kotak Pratinjau Teks Terstruktur (Dapat Diedit Guru)
        var previewGroup = new GroupBox
        {
            Text = "Pratinjau Dokumen (Dapat Diedit Langsung Sebelum Diekspor ke Word)",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 51, 51),
            Padding = new Padding(12, 8, 12, 8)
        };

        _previewBox.Dock = DockStyle.Fill;
        _previewBox.Multiline = true;
        _previewBox.ScrollBars = ScrollBars.Vertical;
        _previewBox.Font = new Font("Consolas", 9.5F);
        _previewBox.BackColor = Color.FromArgb(250, 250, 250);
        _previewBox.ForeColor = Color.FromArgb(30, 30, 30);
        _previewBox.BorderStyle = BorderStyle.FixedSingle;
        previewGroup.Controls.Add(_previewBox);
        root.Controls.Add(previewGroup, 0, 2);

        // 4. Baris Tombol Bawah
        var footer = new Panel { Dock = DockStyle.Fill };

        _statusLabel.Location = new Point(0, 14);
        _statusLabel.AutoSize = true;
        _statusLabel.ForeColor = Color.FromArgb(100, 100, 100);
        _statusLabel.Font = new Font("Segoe UI", 9F);
        footer.Controls.Add(_statusLabel);

        _closeButton.Text = "Tutup";
        _closeButton.Width = 95;
        _closeButton.Height = 34;
        _closeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _closeButton.Location = new Point(footer.Width - 95, 8);
        _closeButton.BackColor = Color.FromArgb(243, 244, 246);
        _closeButton.ForeColor = Color.FromArgb(51, 51, 51);
        _closeButton.FlatStyle = FlatStyle.Flat;
        _closeButton.FlatAppearance.BorderColor = Color.FromArgb(209, 213, 219);
        _closeButton.Click += (_, _) => Close();
        footer.Controls.Add(_closeButton);

        _exportWordButton.Text = "Ekspor ke Word (.docx)";
        _exportWordButton.Width = 185;
        _exportWordButton.Height = 34;
        _exportWordButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _exportWordButton.Location = new Point(footer.Width - 290, 8);
        _exportWordButton.BackColor = Color.FromArgb(22, 163, 74);
        _exportWordButton.ForeColor = Color.White;
        _exportWordButton.FlatStyle = FlatStyle.Flat;
        _exportWordButton.FlatAppearance.BorderSize = 0;
        _exportWordButton.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _exportWordButton.Click += (_, _) => ExportToWord();
        footer.Controls.Add(_exportWordButton);

        root.Controls.Add(footer, 0, 3);
        Controls.Add(root);
    }

    private static void ConfigureGroupLabel(Label label, Color backColor, Color foreColor)
    {
        label.Dock = DockStyle.Fill;
        label.BackColor = backColor;
        label.ForeColor = foreColor;
        label.Font = new Font("Segoe UI", 8.75F);
        label.Padding = new Padding(8, 6, 8, 6);
        label.Margin = new Padding(3);
    }

    private static Label CreateInlineLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Font = new Font("Segoe UI", 9F),
            ForeColor = Color.FromArgb(60, 60, 60),
            Margin = new Padding(0, 11, 4, 0)
        };
    }

    private void BindInitialData()
    {
        _phaseBox.SelectedItem = InferPhaseFromClassroom(_classroomName);
        _topicBox.Text = $"Penguatan & Pengayaan Materi {_subjectName}";

        var envKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (!string.IsNullOrWhiteSpace(envKey))
        {
            _apiKeyBox.Text = envKey.Trim();
        }
    }

    private static string InferPhaseFromClassroom(string classroomName)
    {
        if (classroomName.Contains('1') || classroomName.Contains('2')
            || classroomName.Contains("I ") || classroomName.Contains("II"))
        {
            return "Fase A";
        }

        if (classroomName.Contains('3') || classroomName.Contains('4')
            || classroomName.Contains("III") || classroomName.Contains("IV"))
        {
            return "Fase B";
        }

        return "Fase C";
    }

    private void ToggleApiKeyInput()
    {
        _apiKeyBox.Enabled = _geminiRadio.Checked;
    }

    private DifferentiationAnalysisResult RunAnalysis()
    {
        var phase = _phaseBox.SelectedItem?.ToString() ?? "Fase C";
        var topic = string.IsNullOrWhiteSpace(_topicBox.Text)
            ? $"Materi {_subjectName}"
            : _topicBox.Text.Trim();

        return DifferentiationAnalyzer.Analyze(
            _subjectName,
            _classroomName,
            phase,
            topic,
            _settings,
            _grades,
            _dailyGrades);
    }

    private void UpdateDiagnosticSummary(DifferentiationAnalysisResult analysis)
    {
        var namesA = analysis.NeedsGuidanceGroup.Count > 0
            ? string.Join(", ", analysis.NeedsGuidanceGroup.Select(s => s.FullName))
            : "Tidak ada";
        var namesB = analysis.ProficientGroup.Count > 0
            ? string.Join(", ", analysis.ProficientGroup.Select(s => s.FullName))
            : "Tidak ada";
        var namesC = analysis.AdvancedGroup.Count > 0
            ? string.Join(", ", analysis.AdvancedGroup.Select(s => s.FullName))
            : "Tidak ada";

        _groupALabel.Text = $"Kelompok A — Perlu Bimbingan ({analysis.NeedsGuidanceGroup.Count} siswa):\n{namesA}";
        _groupBLabel.Text = $"Kelompok B — Cukup Mahir ({analysis.ProficientGroup.Count} siswa):\n{namesB}";
        _groupCLabel.Text = $"Kelompok C — Sangat Mahir ({analysis.AdvancedGroup.Count} siswa):\n{namesC}";

        _diagnosticNoteLabel.Text =
            $"KKTP: {analysis.PassingScore:F0} | Rata-rata Kelas: {analysis.ClassAverage:F1} | {analysis.WeakestMeetingNote}";
    }

    private async Task GenerateContentAsync()
    {
        _currentAnalysis = RunAnalysis();
        UpdateDiagnosticSummary(_currentAnalysis);

        if (_offlineRadio.Checked)
        {
            _previewBox.Text = _assistService.BuildOfflineTemplate(_school, _period, _currentAnalysis);
            _statusLabel.Text = "LKPD berdiferensiasi berhasil disusun dari template offline.";
            return;
        }

        _generateButton.Enabled = false;
        _exportWordButton.Enabled = false;
        _statusLabel.Text = "Menghubungi Gemini AI untuk menyusun LKPD berdiferensiasi...";

        try
        {
            var generated = await _assistService.GenerateWithGeminiAsync(
                _apiKeyBox.Text,
                _school,
                _period,
                _currentAnalysis);

            _previewBox.Text = generated;
            _statusLabel.Text = "LKPD berdiferensiasi berhasil disusun oleh Gemini AI.";
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Gagal menyusun via AI. Anda dapat beralih ke Template Offline.";
            MessageBox.Show(
                this,
                ex.Message,
                "Penyusunan AI Gagal",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        finally
        {
            _generateButton.Enabled = true;
            _exportWordButton.Enabled = true;
        }
    }

    private void ExportToWord()
    {
        var content = _previewBox.Text.Trim();
        if (content.Length == 0)
        {
            MessageBox.Show(
                this,
                "Isi dokumen masih kosong. Silakan susun LKPD terlebih dahulu.",
                "Dokumen Kosong",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        var safeSubject = SanitizeFileName(_subjectName);
        var safeClass = SanitizeFileName(_classroomName);

        using var saveDialog = new SaveFileDialog
        {
            Title = "Simpan Modul Tindak Lanjut & LKPD Berdiferensiasi",
            Filter = "Dokumen Word (*.docx)|*.docx",
            FileName = $"LKPD_Berdiferensiasi_{safeClass}_{safeSubject}.docx"
        };

        if (saveDialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            var plan = new LessonPlanRecord(
                Id: 0,
                AcademicPeriodId: _period?.Id,
                ClassroomName: _classroomName,
                SubjectName: _subjectName,
                Phase: _currentAnalysis.Phase,
                Topic: _currentAnalysis.Topic,
                Duration: "1 Pertemuan (2 x 35 Menit)",
                LearningObjectives: "Tindak lanjut pembelajaran berdiferensiasi berdasarkan hasil asesmen diagnostik kelas.",
                ContentMarkdown: content,
                CreatedAt: now,
                UpdatedAt: now);

            _exportService.ExportToDocx(saveDialog.FileName, plan, _school);

            _statusLabel.Text = $"Berhasil diekspor ke: {Path.GetFileName(saveDialog.FileName)}";
            MessageBox.Show(
                this,
                "Dokumen Word (.docx) lengkap dengan Lembar Pengesahan berhasil disimpan.",
                "Ekspor Berhasil",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Gagal menyimpan dokumen Word: {ex.Message}",
                "Ekspor Gagal",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static string SanitizeFileName(string raw)
    {
        var sb = new StringBuilder();
        var invalidChars = Path.GetInvalidFileNameChars();
        foreach (var ch in raw.Trim())
        {
            if (char.IsWhiteSpace(ch))
            {
                sb.Append('_');
            }
            else if (!invalidChars.Contains(ch))
            {
                sb.Append(ch);
            }
        }
        return sb.Length > 0 ? sb.ToString() : "Dokumen";
    }
}