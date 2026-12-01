using System.Drawing;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using HK92.Desktop.Services;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Controls;

public sealed class TeacherAssistControl : UserControl
{
    private static readonly Color Aubergine = Color.FromArgb(119, 33, 111);
    private static readonly Color Orange = Color.FromArgb(233, 84, 32);
    private static readonly Color TextColor = Color.FromArgb(51, 51, 51);
    private static readonly Color MutedTextColor = Color.FromArgb(112, 107, 103);
    private static readonly Color SubtleBorder = Color.FromArgb(224, 220, 216);

    private readonly AcademicRepository _academic;
    private readonly LessonPlanRepository _lessonPlans;
    private readonly TeacherAssistService _assistService = new();
    private readonly LessonPlanExportService _exportService = new();

    private readonly Label _identitySummary = new();
    private readonly Label _apiStatusLabel = new();
    private readonly ComboBox _classroomBox = new();
    private readonly ComboBox _subjectBox = new();
    private readonly ComboBox _phaseBox = new();
    private readonly TextBox _topicBox = new();
    private readonly TextBox _durationBox = new();
    private readonly ComboBox _modelBox = new();
    private readonly TextBox _objectivesBox = new();
    private readonly TextBox _notesBox = new();

    private readonly Button _generateAiButton = new();
    private readonly Button _generateOfflineButton = new();
    private readonly Button _copyPromptButton = new();

    private readonly TextBox _archiveSearchBox = new();
    private readonly ListBox _archiveListBox = new();

    private readonly Label _editorStatusLabel = new();
    private readonly TextBox _contentEditor = new();

    private int _currentPlanId;
    private bool _isGenerating;

    public TeacherAssistControl(AcademicRepository academic, LessonPlanRepository lessonPlans)
    {
        _academic = academic;
        _lessonPlans = lessonPlans;

        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Padding = new Padding(20);

        BuildLayout();
        LoadInitialData();
        RefreshArchiveList();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(BuildHeader(), 0, 0);

        var workspace = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 365));
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        workspace.Controls.Add(BuildLeftPanel(), 0, 0);
        workspace.Controls.Add(BuildRightEditorPanel(), 1, 0);

        root.Controls.Add(workspace, 0, 1);
        Controls.Add(root);
    }

    private Control BuildHeader()
    {
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 8)
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var titlePanel = new Panel { Dock = DockStyle.Fill };
        titlePanel.Controls.Add(new Label
        {
            Text = "Teacher Assist — Penyusun Modul Ajar",
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 15.5F, FontStyle.Bold)
        });
        _identitySummary.Location = new Point(0, 34);
        _identitySummary.AutoSize = true;
        _identitySummary.ForeColor = MutedTextColor;
        _identitySummary.Font = new Font("Segoe UI", 9F);
        titlePanel.Controls.Add(_identitySummary);

        var apiPanel = new Panel { Dock = DockStyle.Fill };
        var apiButton = new Button
        {
            Text = "Atur API Key Gemini",
            Width = 165,
            Height = 32,
            Location = new Point(100, 2),
            BackColor = Color.FromArgb(247, 246, 244),
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        apiButton.FlatAppearance.BorderColor = SubtleBorder;
        apiButton.Click += (_, _) => ConfigureApiKey();

        _apiStatusLabel.Location = new Point(15, 38);
        _apiStatusLabel.Size = new Size(250, 20);
        _apiStatusLabel.TextAlign = ContentAlignment.MiddleRight;
        _apiStatusLabel.Font = new Font("Segoe UI", 8.5F);

        apiPanel.Controls.Add(apiButton);
        apiPanel.Controls.Add(_apiStatusLabel);

        header.Controls.Add(titlePanel, 0, 0);
        header.Controls.Add(apiPanel, 1, 0);
        return header;
    }

    private Control BuildLeftPanel()
    {
        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 14, 0)
        };

        var createTab = new TabPage("Susun Modul")
        {
            BackColor = Color.White,
            Padding = new Padding(10)
        };
        createTab.Controls.Add(BuildGeneratorForm());

        var archiveTab = new TabPage("Arsip Lokal")
        {
            BackColor = Color.White,
            Padding = new Padding(10)
        };
        archiveTab.Controls.Add(BuildArchivePanel());

        tabs.TabPages.Add(createTab);
        tabs.TabPages.Add(archiveTab);
        return tabs;
    }

    private Control BuildGeneratorForm()
    {
        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true
        };

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Padding = new Padding(0, 0, 6, 8)
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _classroomBox.DropDownStyle = ComboBoxStyle.DropDown;
        _classroomBox.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        _classroomBox.AutoCompleteSource = AutoCompleteSource.ListItems;
        _classroomBox.SelectedIndexChanged += (_, _) => InferPhaseFromClassroom();
        AddFormRow(form, "Kelas", _classroomBox);

        _subjectBox.DropDownStyle = ComboBoxStyle.DropDown;
        _subjectBox.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        _subjectBox.AutoCompleteSource = AutoCompleteSource.ListItems;
        AddFormRow(form, "Mata Pelajaran", _subjectBox);

        _phaseBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _phaseBox.Items.AddRange(
        [
            "Fase A (Kelas 1–2 SD)",
            "Fase B (Kelas 3–4 SD)",
            "Fase C (Kelas 5–6 SD)",
            "Fase D (SMP)",
            "Fase E / F (SMA/SMK)"
        ]);
        _phaseBox.SelectedIndex = 0;
        AddFormRow(form, "Fase Kurikulum", _phaseBox);

        _topicBox.PlaceholderText = "Contoh: Perubahan Wujud Benda";
        AddFormRow(form, "Topik / Materi Pokok *", _topicBox);

        _durationBox.Text = "2 x 35 menit";
        _durationBox.PlaceholderText = "Contoh: 2 x 35 menit";
        AddFormRow(form, "Alokasi Waktu", _durationBox);

        _modelBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _modelBox.Items.AddRange(
        [
            "Problem Based Learning (PBL)",
            "Project Based Learning (PjBL)",
            "Discovery Learning",
            "Inquiry Learning",
            "Cooperative Learning"
        ]);
        _modelBox.SelectedIndex = 0;
        AddFormRow(form, "Model Pembelajaran", _modelBox);

        _objectivesBox.Multiline = true;
        _objectivesBox.Height = 56;
        _objectivesBox.ScrollBars = ScrollBars.Vertical;
        _objectivesBox.PlaceholderText = "Opsional: kosongkan agar dirumuskan otomatis sesuai topik";
        AddFormRow(form, "Tujuan Pembelajaran", _objectivesBox);

        _notesBox.PlaceholderText = "Opsional: fokus praktik, media sekitar, dll.";
        AddFormRow(form, "Catatan Tambahan", _notesBox);

        _generateAiButton.Text = "Susun Otomatis dengan Gemini AI";
        _generateAiButton.Height = 38;
        _generateAiButton.Dock = DockStyle.Top;
        _generateAiButton.BackColor = Aubergine;
        _generateAiButton.ForeColor = Color.White;
        _generateAiButton.FlatStyle = FlatStyle.Flat;
        _generateAiButton.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _generateAiButton.Cursor = Cursors.Hand;
        _generateAiButton.Margin = new Padding(0, 10, 0, 6);
        _generateAiButton.FlatAppearance.BorderSize = 0;
        _generateAiButton.Click += async (_, _) => await GenerateWithAiAsync();
        form.Controls.Add(_generateAiButton);

        var secondaryActions = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        secondaryActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        secondaryActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        secondaryActions.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _generateOfflineButton.Text = "Kerangka Offline";
        _generateOfflineButton.Dock = DockStyle.Fill;
        _generateOfflineButton.BackColor = Color.FromArgb(247, 246, 244);
        _generateOfflineButton.ForeColor = TextColor;
        _generateOfflineButton.FlatStyle = FlatStyle.Flat;
        _generateOfflineButton.Cursor = Cursors.Hand;
        _generateOfflineButton.Margin = new Padding(0, 0, 4, 0);
        _generateOfflineButton.FlatAppearance.BorderColor = SubtleBorder;
        _generateOfflineButton.Click += (_, _) => GenerateOfflineTemplate();

        _copyPromptButton.Text = "Salin Prompt AI";
        _copyPromptButton.Dock = DockStyle.Fill;
        _copyPromptButton.BackColor = Color.FromArgb(247, 246, 244);
        _copyPromptButton.ForeColor = TextColor;
        _copyPromptButton.FlatStyle = FlatStyle.Flat;
        _copyPromptButton.Cursor = Cursors.Hand;
        _copyPromptButton.Margin = new Padding(4, 0, 0, 0);
        _copyPromptButton.FlatAppearance.BorderColor = SubtleBorder;
        _copyPromptButton.Click += (_, _) => CopyPromptToClipboard();

        secondaryActions.Controls.Add(_generateOfflineButton, 0, 0);
        secondaryActions.Controls.Add(_copyPromptButton, 1, 0);
        form.Controls.Add(secondaryActions);

        scroll.Controls.Add(form);
        return scroll;
    }

    private Control BuildArchivePanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));

        _archiveSearchBox.Dock = DockStyle.Fill;
        _archiveSearchBox.PlaceholderText = "Cari topik, mapel, atau kelas...";
        _archiveSearchBox.TextChanged += (_, _) => RefreshArchiveList();
        panel.Controls.Add(_archiveSearchBox, 0, 0);

        _archiveListBox.Dock = DockStyle.Fill;
        _archiveListBox.IntegralHeight = false;
        _archiveListBox.MouseDoubleClick += (_, _) => OpenSelectedArchive();
        panel.Controls.Add(_archiveListBox, 0, 1);

        var actions = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(0, 6, 0, 0),
            Margin = Padding.Empty
        };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));

        var openBtn = new Button
        {
            Text = "Buka",
            Dock = DockStyle.Fill,
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 4, 0)
        };
        openBtn.FlatAppearance.BorderSize = 0;
        openBtn.Click += (_, _) => OpenSelectedArchive();

        var newBtn = new Button
        {
            Text = "Baru",
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(247, 246, 244),
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(2, 0, 2, 0)
        };
        newBtn.FlatAppearance.BorderColor = SubtleBorder;
        newBtn.Click += (_, _) => StartNewDraft();

        var deleteBtn = new Button
        {
            Text = "Hapus",
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(253, 237, 237),
            ForeColor = Color.FromArgb(168, 36, 36),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 0, 0, 0)
        };
        deleteBtn.FlatAppearance.BorderColor = Color.FromArgb(230, 180, 180);
        deleteBtn.Click += (_, _) => DeleteSelectedArchive();

        actions.Controls.Add(openBtn, 0, 0);
        actions.Controls.Add(newBtn, 1, 0);
        actions.Controls.Add(deleteBtn, 2, 0);
        panel.Controls.Add(actions, 0, 2);

        return panel;
    }

    private Control BuildRightEditorPanel()
    {
        var container = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(6, 0, 0, 0)
        };
        container.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        container.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        container.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6)
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 152));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _editorStatusLabel.Text = "Draf baru • Isi formulir di kiri lalu klik susun modul.";
        _editorStatusLabel.Dock = DockStyle.Fill;
        _editorStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _editorStatusLabel.ForeColor = MutedTextColor;
        _editorStatusLabel.Font = new Font("Segoe UI", 9F);

        var saveButton = new Button
        {
            Text = "Simpan ke Arsip",
            Dock = DockStyle.Fill,
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 0, 4, 0),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        saveButton.FlatAppearance.BorderSize = 0;
        saveButton.Click += (_, _) => SaveCurrentPlan();

        var exportWordButton = new Button
        {
            Text = "Download Word (.docx)",
            Dock = DockStyle.Fill,
            BackColor = Orange,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 0, 4, 0),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        exportWordButton.FlatAppearance.BorderSize = 0;
        exportWordButton.Click += (_, _) => ExportCurrentPlanToWord();

        var copyTextButton = new Button
        {
            Text = "Salin Teks",
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(247, 246, 244),
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(4, 0, 0, 0)
        };
        copyTextButton.FlatAppearance.BorderColor = SubtleBorder;
        copyTextButton.Click += (_, _) => CopyEditorContent();

        toolbar.Controls.Add(_editorStatusLabel, 0, 0);
        toolbar.Controls.Add(saveButton, 1, 0);
        toolbar.Controls.Add(exportWordButton, 2, 0);
        toolbar.Controls.Add(copyTextButton, 3, 0);
        var p5Btn = new Button { Text = "Laporan P5", Dock = DockStyle.Fill, BackColor = Color.FromArgb(46, 125, 50), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Margin = new Padding(4, 0, 0, 0), Font = new Font("Segoe UI", 9F, FontStyle.Bold) }; p5Btn.FlatAppearance.BorderSize = 0; p5Btn.Click += (_, _) => { using var dlg = new P5ProjectDialog(new HK92.Desktop.Models.P5ProjectReportRequest { ClassName = _classroomBox.Text }); dlg.ShowDialog(FindForm()); }; toolbar.Controls.Add(p5Btn, 4, 0);
        var p5Button = new Button { Text = "Laporan P5", Dock = DockStyle.Fill, BackColor = Color.FromArgb(46, 125, 50), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Margin = new Padding(4, 0, 0, 0), Font = new Font("Segoe UI", 9F, FontStyle.Bold) };
        p5Button.FlatAppearance.BorderSize = 0;
        p5Button.Click += (_, _) => { using var dlg = new P5ProjectDialog(new HK92.Desktop.Models.P5ProjectReportRequest { ClassName = _classroomBox.Text }); dlg.ShowDialog(FindForm()); };
        toolbar.Controls.Add(p5Button, 4, 0);
        container.Controls.Add(toolbar, 0, 0);

        var editorBorder = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = SubtleBorder,
            Padding = new Padding(1)
        };
        _contentEditor.Dock = DockStyle.Fill;
        _contentEditor.Multiline = true;
        _contentEditor.ScrollBars = ScrollBars.Both;
        _contentEditor.WordWrap = true;
        _contentEditor.BorderStyle = BorderStyle.None;
        _contentEditor.BackColor = Color.FromArgb(252, 252, 251);
        _contentEditor.ForeColor = TextColor;
        _contentEditor.Font = new Font("Segoe UI", 10F);
        _contentEditor.PlaceholderText =
            "Hasil Modul Ajar akan tampil di sini dan dapat langsung Anda sunting sebelum disimpan ke arsip lokal atau diunduh sebagai file Word (.docx)...";
        editorBorder.Controls.Add(_contentEditor);
        container.Controls.Add(editorBorder, 0, 1);

        return container;
    }

    private static void AddFormRow(TableLayoutPanel panel, string labelText, Control input)
    {
        panel.Controls.Add(new Label
        {
            Text = labelText,
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Margin = new Padding(0, 6, 0, 2)
        });
        input.Dock = DockStyle.Top;
        input.Margin = new Padding(0, 0, 0, 4);
        panel.Controls.Add(input);
    }

    private void LoadInitialData()
    {
        var school = _academic.GetSchoolProfile();
        var period = _academic.GetActivePeriod();
        var schoolLabel = string.IsNullOrWhiteSpace(school.SchoolName)
            ? "Sekolah belum diatur di Pengaturan"
            : school.SchoolName;
        var teacherLabel = string.IsNullOrWhiteSpace(school.TeacherName)
            ? "Guru belum diatur"
            : school.TeacherName;
        var periodLabel = period is null
            ? "Periode aktif belum diatur"
            : $"{period.AcademicYear} ({period.Semester})";

        _identitySummary.Text = $"{schoolLabel}  •  Penyusun: {teacherLabel}  •  {periodLabel}";

        var classrooms = _academic.GetClassrooms().ToList();
        _classroomBox.DataSource = classrooms;
        _classroomBox.DisplayMember = nameof(LookupItem.Name);
        _classroomBox.ValueMember = nameof(LookupItem.Id);
        InferPhaseFromClassroom();

        var subjects = _academic.GetSubjects().ToList();
        _subjectBox.DataSource = subjects;
        _subjectBox.DisplayMember = nameof(LookupItem.Name);
        _subjectBox.ValueMember = nameof(LookupItem.Id);

        UpdateApiStatusIndicator();
    }

    private void UpdateApiStatusIndicator()
    {
        var hasKey = !string.IsNullOrWhiteSpace(_lessonPlans.GetGeminiApiKey());
        _apiStatusLabel.Text = hasKey
            ? "Status AI: API Key Gemini aktif"
            : "Status AI: Mode Offline (API Key belum diisi)";
        _apiStatusLabel.ForeColor = hasKey
            ? Color.FromArgb(27, 122, 62)
            : MutedTextColor;
    }

    private void InferPhaseFromClassroom()
    {
        var text = _classroomBox.Text.Trim();
        if (text.Contains('1') || text.Contains('2'))
        {
            _phaseBox.SelectedIndex = 0; // Fase A
        }
        else if (text.Contains('3') || text.Contains('4'))
        {
            _phaseBox.SelectedIndex = 1; // Fase B
        }
        else if (text.Contains('5') || text.Contains('6'))
        {
            _phaseBox.SelectedIndex = 2; // Fase C
        }
    }

    private bool TryBuildRequest(out LessonPlanDraftRequest request)
    {
        var topic = _topicBox.Text.Trim();
        if (topic.Length == 0)
        {
            MessageBox.Show(
                FindForm(),
                "Isi Topik / Materi Pokok terlebih dahulu sebelum menyusun modul ajar.",
                "Topik belum diisi",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            _topicBox.Focus();
            request = null!;
            return false;
        }

        var classroomName = string.IsNullOrWhiteSpace(_classroomBox.Text) ? "Umum" : _classroomBox.Text.Trim();
        var subjectName = string.IsNullOrWhiteSpace(_subjectBox.Text) ? "Umum" : _subjectBox.Text.Trim();
        var phase = _phaseBox.SelectedItem?.ToString() ?? "Fase A (Kelas 1–2 SD)";
        var duration = string.IsNullOrWhiteSpace(_durationBox.Text) ? "2 x 35 menit" : _durationBox.Text.Trim();
        var model = _modelBox.SelectedItem?.ToString() ?? "Problem Based Learning (PBL)";

        request = new LessonPlanDraftRequest(
            _academic.GetSchoolProfile(),
            _academic.GetActivePeriod(),
            classroomName,
            subjectName,
            phase,
            topic,
            duration,
            _objectivesBox.Text,
            model,
            _notesBox.Text);
        return true;
    }

    private async Task GenerateWithAiAsync()
    {
        if (_isGenerating || !TryBuildRequest(out var request))
        {
            return;
        }

        var apiKey = _lessonPlans.GetGeminiApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            var choice = MessageBox.Show(
                FindForm(),
                "API Key Gemini belum diatur.\r\n\r\nPilih YES untuk memasukkan API Key sekarang, atau NO untuk menyusun kerangka modul secara offline.",
                "API Key belum diatur",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information);

            if (choice == DialogResult.Yes)
            {
                ConfigureApiKey();
                apiKey = _lessonPlans.GetGeminiApiKey();
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    return;
                }
            }
            else
            {
                GenerateOfflineTemplate();
                return;
            }
        }

        try
        {
            SetGeneratingState(true);
            var generated = await _assistService.GenerateWithGeminiAsync(apiKey, request);
            _currentPlanId = 0;
            _contentEditor.Text = generated;
            _editorStatusLabel.Text = $"Draf AI siap ({request.SubjectName} — {request.ClassroomName}) • Klik 'Simpan ke Arsip' agar tersimpan offline.";
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                FindForm(),
                $"{exception.Message}\r\n\r\nAnda tetap dapat menggunakan tombol 'Kerangka Offline' atau 'Salin Prompt AI'.",
                "Penyusunan AI terkendala",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
        finally
        {
            SetGeneratingState(false);
        }
    }

    private void SetGeneratingState(bool generating)
    {
        _isGenerating = generating;
        _generateAiButton.Enabled = !generating;
        _generateOfflineButton.Enabled = !generating;
        _generateAiButton.Text = generating
            ? "Menyusun modul ajar..."
            : "Susun Otomatis dengan Gemini AI";
    }

    private void GenerateOfflineTemplate()
    {
        if (!TryBuildRequest(out var request))
        {
            return;
        }

        _currentPlanId = 0;
        _contentEditor.Text = _assistService.BuildOfflineTemplate(request);
        _editorStatusLabel.Text = $"Kerangka offline siap ({request.SubjectName} — {request.ClassroomName}) • Silakan lengkapi lalu simpan.";
    }

    private void CopyPromptToClipboard()
    {
        if (!TryBuildRequest(out var request))
        {
            return;
        }

        var prompt = _assistService.BuildPrompt(request);
        Clipboard.SetText(prompt);
        MessageBox.Show(
            FindForm(),
            "Prompt Modul Ajar lengkap dengan identitas sekolah dan guru sudah disalin ke Clipboard.\r\n\r\nAnda bisa langsung menempelkannya (Ctrl + V) ke Gemini atau ChatGPT di browser.",
            "Prompt disalin",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void SaveCurrentPlan()
    {
        if (string.IsNullOrWhiteSpace(_contentEditor.Text))
        {
            MessageBox.Show(
                FindForm(),
                "Isi modul ajar masih kosong. Susun modul terlebih dahulu sebelum menyimpan.",
                "Belum ada isi modul",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        var topic = _topicBox.Text.Trim();
        if (topic.Length == 0)
        {
            MessageBox.Show(
                FindForm(),
                "Isi Topik / Materi Pokok di panel kiri sebagai judul arsip modul ajar.",
                "Topik belum diisi",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            _topicBox.Focus();
            return;
        }

        try
        {
            var period = _academic.GetActivePeriod();
            var record = new LessonPlanRecord(
                _currentPlanId,
                period?.Id,
                string.IsNullOrWhiteSpace(_classroomBox.Text) ? "Umum" : _classroomBox.Text.Trim(),
                string.IsNullOrWhiteSpace(_subjectBox.Text) ? "Umum" : _subjectBox.Text.Trim(),
                _phaseBox.SelectedItem?.ToString() ?? string.Empty,
                topic,
                string.IsNullOrWhiteSpace(_durationBox.Text) ? "2 x 35 menit" : _durationBox.Text.Trim(),
                _objectivesBox.Text.Trim(),
                _contentEditor.Text,
                string.Empty,
                string.Empty);

            _currentPlanId = _lessonPlans.Save(record);
            RefreshArchiveList();
            _editorStatusLabel.Text = $"Tersimpan di arsip lokal • {record.SubjectName} ({record.ClassroomName}) — {record.Topic}";
            MessageBox.Show(
                FindForm(),
                "Modul Ajar berhasil disimpan ke arsip lokal dan dapat dibuka kembali kapan saja secara offline.",
                "Tersimpan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception exception) when (exception is ArgumentException or SqliteException)
        {
            MessageBox.Show(
                FindForm(),
                $"Gagal menyimpan modul ajar: {exception.Message}",
                "Kesalahan penyimpanan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void ExportCurrentPlanToWord()
    {
        if (string.IsNullOrWhiteSpace(_contentEditor.Text))
        {
            MessageBox.Show(
                FindForm(),
                "Isi modul ajar masih kosong. Susun atau buka modul terlebih dahulu sebelum mengunduh Word.",
                "Belum ada isi modul",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        var safeTopic = SanitizeFileName(string.IsNullOrWhiteSpace(_topicBox.Text) ? "Modul_Ajar" : _topicBox.Text);
        var safeSubject = SanitizeFileName(string.IsNullOrWhiteSpace(_subjectBox.Text) ? "Mapel" : _subjectBox.Text);

        using var dialog = new SaveFileDialog
        {
            Title = "Simpan Modul Ajar sebagai Word (.docx)",
            Filter = "Dokumen Word (*.docx)|*.docx",
            FileName = $"Modul_Ajar_{safeSubject}_{safeTopic}.docx"
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var plan = new LessonPlanRecord(
                _currentPlanId,
                _academic.GetActivePeriod()?.Id,
                _classroomBox.Text.Trim(),
                _subjectBox.Text.Trim(),
                _phaseBox.SelectedItem?.ToString() ?? string.Empty,
                _topicBox.Text.Trim(),
                _durationBox.Text.Trim(),
                _objectivesBox.Text.Trim(),
                _contentEditor.Text,
                string.Empty,
                string.Empty);

            _exportService.ExportToDocx(dialog.FileName, plan, _academic.GetSchoolProfile());
            MessageBox.Show(
                FindForm(),
                $"File Word berhasil dibuat:\r\n{dialog.FileName}",
                "Ekspor berhasil",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                FindForm(),
                $"Gagal mengekspor file Word: {exception.Message}",
                "Kesalahan ekspor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void CopyEditorContent()
    {
        if (string.IsNullOrWhiteSpace(_contentEditor.Text))
        {
            return;
        }

        Clipboard.SetText(_contentEditor.Text);
        MessageBox.Show(
            FindForm(),
            "Isi Modul Ajar berhasil disalin ke Clipboard.",
            "Tersalin",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void RefreshArchiveList()
    {
        var records = _lessonPlans.GetAll(_archiveSearchBox.Text)
            .Select(r => new ArchiveDisplayItem(r))
            .ToList();
        _archiveListBox.DataSource = records;
        _archiveListBox.DisplayMember = nameof(ArchiveDisplayItem.Label);
    }

    private void OpenSelectedArchive()
    {
        if (_archiveListBox.SelectedItem is not ArchiveDisplayItem item)
        {
            MessageBox.Show(
                FindForm(),
                "Pilih salah satu modul dari daftar arsip terlebih dahulu.",
                "Belum ada pilihan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        var record = item.Record;
        _currentPlanId = record.Id;
        _classroomBox.Text = record.ClassroomName;
        _subjectBox.Text = record.SubjectName;
        if (!string.IsNullOrWhiteSpace(record.Phase) && _phaseBox.Items.Contains(record.Phase))
        {
            _phaseBox.SelectedItem = record.Phase;
        }
        _topicBox.Text = record.Topic;
        _durationBox.Text = record.Duration;
        _objectivesBox.Text = record.LearningObjectives;
        _contentEditor.Text = record.ContentMarkdown;
        _editorStatusLabel.Text = $"Membuka arsip • {record.SubjectName} ({record.ClassroomName}) — Diperbarui {record.UpdatedAt}";
    }

    private void StartNewDraft()
    {
        _currentPlanId = 0;
        _topicBox.Clear();
        _objectivesBox.Clear();
        _notesBox.Clear();
        _contentEditor.Clear();
        _editorStatusLabel.Text = "Draf baru • Isi formulir di kiri lalu klik susun modul.";
        _topicBox.Focus();
    }

    private void DeleteSelectedArchive()
    {
        if (_archiveListBox.SelectedItem is not ArchiveDisplayItem item)
        {
            MessageBox.Show(
                FindForm(),
                "Pilih salah satu modul dari daftar arsip yang ingin dihapus.",
                "Belum ada pilihan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(
            FindForm(),
            $"Hapus arsip modul ajar '{item.Record.Topic}' ({item.Record.SubjectName} - {item.Record.ClassroomName})?",
            "Konfirmasi hapus",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
        {
            return;
        }

        _lessonPlans.Delete(item.Record.Id);
        if (_currentPlanId == item.Record.Id)
        {
            StartNewDraft();
        }
        RefreshArchiveList();
    }

    private void ConfigureApiKey()
    {
        using var dialog = new Form
        {
            Text = "Pengaturan API Key Gemini",
            Width = 460,
            Height = 225,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Color.White
        };

        var description = new Label
        {
            Text = "Masukkan API Key dari Google AI Studio (Gemini) agar Teacher Assist dapat menyusun Modul Ajar otomatis secara langsung.\r\nKosongkan jika ingin menggunakan mode offline.",
            Left = 18,
            Top = 16,
            Width = 410,
            Height = 52,
            ForeColor = MutedTextColor
        };

        var keyInput = new TextBox
        {
            Text = _lessonPlans.GetGeminiApiKey(),
            Left = 18,
            Top = 76,
            Width = 410,
            UseSystemPasswordChar = true,
            PlaceholderText = "AIzaSy..."
        };

        var showCheck = new CheckBox
        {
            Text = "Tampilkan API Key",
            Left = 18,
            Top = 108,
            AutoSize = true
        };
        showCheck.CheckedChanged += (_, _) => keyInput.UseSystemPasswordChar = !showCheck.Checked;

        var saveBtn = new Button
        {
            Text = "Simpan",
            DialogResult = DialogResult.OK,
            Left = 258,
            Top = 142,
            Width = 82,
            Height = 30,
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        saveBtn.FlatAppearance.BorderSize = 0;

        var cancelBtn = new Button
        {
            Text = "Batal",
            DialogResult = DialogResult.Cancel,
            Left = 346,
            Top = 142,
            Width = 82,
            Height = 30
        };

        dialog.Controls.AddRange([description, keyInput, showCheck, saveBtn, cancelBtn]);
        dialog.AcceptButton = saveBtn;
        dialog.CancelButton = cancelBtn;

        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
        {
            _lessonPlans.SaveGeminiApiKey(keyInput.Text);
            UpdateApiStatusIndicator();
        }
    }

    private static string SanitizeFileName(string raw)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(raw.Trim().Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        return cleaned.Replace(' ', '_');
    }

    private sealed class ArchiveDisplayItem(LessonPlanRecord record)
    {
        public LessonPlanRecord Record { get; } = record;
        public string Label => $"[{record.ClassroomName}] {record.SubjectName} — {record.Topic}";
    }
}


