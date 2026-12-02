using System.Drawing;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using HK92.Desktop.Services;

namespace HK92.Desktop.Controls;

public sealed class ParentWhatsAppDialog : Form
{
    private readonly SchoolProfile _school;
    private readonly AcademicPeriod? _period;
    private readonly GradingSettings _settings;
    private readonly string _classroomName;
    private readonly string _subjectName;
    private readonly IReadOnlyList<GradeRow> _grades;
    private readonly ParentReportService _reportService = new();
    private readonly Database _database = new();

    private readonly ComboBox _studentBox = new();
    private readonly TextBox _phoneBox = new();
    private readonly TextBox _teacherNoteBox = new();
    private readonly TextBox _previewBox = new();
    private readonly Label _statusLabel = new();
    private readonly Button _copyButton = new();
    private readonly Button _sendWaButton = new();
    private readonly Button _closeButton = new();

    private bool _isLoadingStudentPhone;

    public ParentWhatsAppDialog(
        SchoolProfile school,
        AcademicPeriod? period,
        GradingSettings settings,
        string classroomName,
        string subjectName,
        IReadOnlyList<GradeRow> grades,
        int initialSelectedIndex = 0)
    {
        _school = school;
        _period = period;
        _settings = settings;
        _classroomName = classroomName;
        _subjectName = subjectName;
        _grades = grades;

        Text = $"Kirim Laporan Wali Murid (WhatsApp) — {subjectName} ({classroomName})";
        Size = new Size(780, 640);
        MinimumSize = new Size(700, 560);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9.5F);

        try
        {
            _database.Initialize();
        }
        catch
        {
            // Abaikan jika skema database sudah siap atau sedang terkunci sementara
        }

        BuildLayout();
        BindStudents(initialSelectedIndex);
        LoadSelectedStudentPhone();
        RefreshMessagePreview();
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));

        var targetGroup = new GroupBox
        {
            Text = "Data Penerima (Siswa & Nomor WhatsApp Wali Murid)",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 51, 51),
            Padding = new Padding(12, 8, 12, 8)
        };

        var targetFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = Padding.Empty
        };

        targetFlow.Controls.Add(CreateInlineLabel("Siswa:"));
        _studentBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _studentBox.Width = 270;
        _studentBox.Font = new Font("Segoe UI", 9.5F);
        _studentBox.Margin = new Padding(0, 6, 16, 0);
        _studentBox.SelectedIndexChanged += (_, _) =>
        {
            LoadSelectedStudentPhone();
            RefreshMessagePreview();
        };
        targetFlow.Controls.Add(_studentBox);

        targetFlow.Controls.Add(CreateInlineLabel("No. WA Wali:"));
        _phoneBox.Width = 200;
        _phoneBox.Font = new Font("Segoe UI", 9.5F);
        _phoneBox.PlaceholderText = "Contoh: 081234567890";
        _phoneBox.Margin = new Padding(0, 6, 0, 0);
        targetFlow.Controls.Add(_phoneBox);

        targetGroup.Controls.Add(targetFlow);
        root.Controls.Add(targetGroup, 0, 0);

        var noteGroup = new GroupBox
        {
            Text = "Catatan Tambahan Guru (Opsional)",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 51, 51),
            Padding = new Padding(12, 6, 12, 6)
        };

        _teacherNoteBox.Dock = DockStyle.Fill;
        _teacherNoteBox.Font = new Font("Segoe UI", 9.5F);
        _teacherNoteBox.PlaceholderText = "Tulis catatan khusus untuk orang tua/wali (otomatis masuk ke pesan)...";
        _teacherNoteBox.TextChanged += (_, _) => RefreshMessagePreview();
        noteGroup.Controls.Add(_teacherNoteBox);
        root.Controls.Add(noteGroup, 0, 1);

        var previewGroup = new GroupBox
        {
            Text = "Pratinjau Pesan WhatsApp (Dapat Diedit Langsung Sebelum Dikirim)",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 51, 51),
            Padding = new Padding(12, 8, 12, 8)
        };

        _previewBox.Dock = DockStyle.Fill;
        _previewBox.Multiline = true;
        _previewBox.ScrollBars = ScrollBars.Vertical;
        _previewBox.Font = new Font("Segoe UI", 9.5F);
        _previewBox.BackColor = Color.FromArgb(248, 250, 252);
        _previewBox.ForeColor = Color.FromArgb(30, 30, 30);
        _previewBox.BorderStyle = BorderStyle.FixedSingle;
        previewGroup.Controls.Add(_previewBox);
        root.Controls.Add(previewGroup, 0, 2);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(0, 8, 0, 0),
            Margin = Padding.Empty
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _statusLabel.ForeColor = Color.FromArgb(100, 100, 100);
        _statusLabel.Font = new Font("Segoe UI", 8.5F);
        _statusLabel.Text = "No. WA otomatis tersimpan ke database saat pesan dikirim.";
        footer.Controls.Add(_statusLabel, 0, 0);

        _sendWaButton.Text = "Kirim ke WhatsApp";
        _sendWaButton.Dock = DockStyle.Fill;
        _sendWaButton.Margin = new Padding(0, 2, 8, 2);
        _sendWaButton.BackColor = Color.FromArgb(22, 163, 74);
        _sendWaButton.ForeColor = Color.White;
        _sendWaButton.FlatStyle = FlatStyle.Flat;
        _sendWaButton.FlatAppearance.BorderSize = 0;
        _sendWaButton.Font = new Font("Segoe UI", 9.25F, FontStyle.Bold);
        _sendWaButton.Click += (_, _) => SendViaWhatsApp();
        footer.Controls.Add(_sendWaButton, 1, 0);

        _copyButton.Text = "Salin Teks";
        _copyButton.Dock = DockStyle.Fill;
        _copyButton.Margin = new Padding(0, 2, 8, 2);
        _copyButton.BackColor = Color.FromArgb(243, 244, 246);
        _copyButton.ForeColor = Color.FromArgb(51, 51, 51);
        _copyButton.FlatStyle = FlatStyle.Flat;
        _copyButton.FlatAppearance.BorderColor = Color.FromArgb(209, 213, 219);
        _copyButton.Click += (_, _) => CopyMessageToClipboard();
        footer.Controls.Add(_copyButton, 2, 0);

        _closeButton.Text = "Tutup";
        _closeButton.Dock = DockStyle.Fill;
        _closeButton.Margin = new Padding(0, 2, 0, 2);
        _closeButton.BackColor = Color.FromArgb(243, 244, 246);
        _closeButton.ForeColor = Color.FromArgb(51, 51, 51);
        _closeButton.FlatStyle = FlatStyle.Flat;
        _closeButton.FlatAppearance.BorderColor = Color.FromArgb(209, 213, 219);
        _closeButton.Click += (_, _) => Close();
        footer.Controls.Add(_closeButton, 3, 0);

        root.Controls.Add(footer, 0, 3);
        Controls.Add(root);
    }

    private static Label CreateInlineLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Font = new Font("Segoe UI", 9F),
            ForeColor = Color.FromArgb(60, 60, 60),
            Margin = new Padding(0, 9, 6, 0)
        };
    }

    private void BindStudents(int initialSelectedIndex)
    {
        _studentBox.Items.Clear();
        foreach (var grade in _grades)
        {
            var label = string.IsNullOrWhiteSpace(grade.StudentNumber)
                ? grade.FullName
                : $"{grade.FullName} (NIS: {grade.StudentNumber})";
            _studentBox.Items.Add(label);
        }

        if (_studentBox.Items.Count > 0)
        {
            var safeIndex = Math.Clamp(initialSelectedIndex, 0, _studentBox.Items.Count - 1);
            _studentBox.SelectedIndex = safeIndex;
        }
    }

    private GradeRow? GetSelectedGrade()
    {
        if (_studentBox.SelectedIndex < 0 || _studentBox.SelectedIndex >= _grades.Count)
        {
            return null;
        }

        return _grades[_studentBox.SelectedIndex];
    }

    private void LoadSelectedStudentPhone()
    {
        var selected = GetSelectedGrade();
        if (selected is null)
        {
            _phoneBox.Text = string.Empty;
            return;
        }

        _isLoadingStudentPhone = true;
        try
        {
            var savedPhone = _database.GetStudentParentWhatsApp(selected.StudentId);
            _phoneBox.Text = savedPhone;

            _statusLabel.ForeColor = Color.FromArgb(100, 100, 100);
            _statusLabel.Text = string.IsNullOrWhiteSpace(savedPhone)
                ? "Nomor WA belum tersimpan. Isi nomor lalu klik Kirim untuk menyimpan otomatis."
                : "Nomor WA wali murid berhasil dimuat otomatis dari database.";
        }
        catch
        {
            _phoneBox.Text = string.Empty;
        }
        finally
        {
            _isLoadingStudentPhone = false;
        }
    }

    private void RefreshMessagePreview()
    {
        if (_isLoadingStudentPhone)
        {
            return;
        }

        var selected = GetSelectedGrade();
        if (selected is null)
        {
            _previewBox.Text = string.Empty;
            return;
        }

        _previewBox.Text = _reportService.BuildStudentSummaryMessage(
            _school,
            _period,
            _settings,
            _classroomName,
            _subjectName,
            selected,
            _teacherNoteBox.Text);
    }

    private void CopyMessageToClipboard()
    {
        var message = _previewBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        try
        {
            Clipboard.SetDataObject(message, true, 3, 100);
            _statusLabel.ForeColor = Color.FromArgb(22, 163, 74);
            _statusLabel.Text = "Teks laporan berhasil disalin ke clipboard.";
        }
        catch
        {
            _statusLabel.ForeColor = Color.FromArgb(180, 83, 9);
            _statusLabel.Text = "Gagal menyalin ke clipboard, coba ulangi.";
        }
    }

    private void SendViaWhatsApp()
    {
        var selected = GetSelectedGrade();
        if (selected is null)
        {
            MessageBox.Show("Silakan pilih siswa terlebih dahulu.", "Informasi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var rawPhone = _phoneBox.Text.Trim();
        if (!_reportService.IsValidWhatsAppNumber(rawPhone))
        {
            MessageBox.Show(
                "Nomor WhatsApp wali murid belum valid.\nMasukkan nomor HP Indonesia yang benar (contoh: 081234567890 atau 6281234567890).",
                "Nomor WhatsApp Tidak Valid",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            _phoneBox.Focus();
            return;
        }

        var normalizedPhone = _reportService.NormalizeIndonesianPhoneNumber(rawPhone);
        _phoneBox.Text = normalizedPhone;

        try
        {
            _database.UpdateStudentParentWhatsApp(selected.StudentId, normalizedPhone);
            _statusLabel.ForeColor = Color.FromArgb(22, 163, 74);
            _statusLabel.Text = $"Nomor ({normalizedPhone}) tersimpan & membuka WhatsApp...";
        }
        catch
        {
            _statusLabel.ForeColor = Color.FromArgb(180, 83, 9);
            _statusLabel.Text = "Membuka WhatsApp (gagal menyimpan nomor ke database).";
        }

        var message = _previewBox.Text.Trim();
        _reportService.OpenInWhatsApp(normalizedPhone, message);
    }
}