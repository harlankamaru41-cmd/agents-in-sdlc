using System.Drawing;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using HK92.Desktop.Services;
using HK92.Desktop.Services.LessonExport;
using HK92.Desktop.Theme;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Controls;

public sealed class TeacherAssistControl : UserControl
{
    private readonly AcademicRepository _academic;
    private readonly LessonPlanRepository _lessonPlans;
    private readonly TeacherAssistService _assistService = new();
    private readonly LessonPlanExportService _exportService = new();

    private readonly Label _identitySummary = new();
    private readonly Label _apiStatusBadge = new();
    private readonly ComboBox _classroomBox = new();
    private readonly ComboBox _subjectBox = new();
    private readonly ComboBox _phaseBox = new();
    private readonly TextBox _topicBox = new();
    private readonly TextBox _durationBox = new();
    private readonly ComboBox _modelBox = new();
    private readonly ComboBox _pedagogyFocusBox = new();
    private readonly TextBox _localContextBox = new();
    private readonly TextBox _objectivesBox = new();

    private readonly RoundedActionButton _generateAiButton = new();
    private readonly RoundedActionButton _copyPromptButton = new();
    private readonly RoundedActionButton _previewPromptButton = new();
    private readonly RoundedActionButton _generateOfflineButton = new();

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
        BackColor = UbuntuTheme.PrimaryBackground;
        Padding = new Padding(0, 4, 0, 0);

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
            BackColor = UbuntuTheme.PrimaryBackground,
            Margin = Padding.Empty
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(BuildHeaderCard(), 0, 0);

        var workspace = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UbuntuTheme.PrimaryBackground,
            Margin = new Padding(0, 10, 0, 0)
        };
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 410));
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        workspace.Controls.Add(BuildLeftPanelCard(), 0, 0);
        workspace.Controls.Add(BuildRightEditorCard(), 1, 0);

        root.Controls.Add(workspace, 0, 1);
        Controls.Add(root);
    }

    private Control BuildHeaderCard()
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 16,
            CardColor = Color.White,
            OuterBackColor = UbuntuTheme.PrimaryBackground,
            Padding = new Padding(18, 12, 18, 12),
            Margin = Padding.Empty
        };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.White,
            Margin = Padding.Empty
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var leftInfo = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        var lblTitle = new Label
        {
            Text = "✨ Studio Modul Ajar — Deep Learning && CTL",
            Location = new Point(0, 2),
            AutoSize = true,
            ForeColor = UbuntuTheme.TextPrimary,
            Font = new Font("Segoe UI", 13.5F, FontStyle.Bold)
        };
        _identitySummary.Location = new Point(2, 33);
        _identitySummary.AutoSize = true;
        _identitySummary.ForeColor = UbuntuTheme.TextSecondary;
        _identitySummary.Font = UbuntuTheme.FontCaption;

        leftInfo.Controls.Add(lblTitle);
        leftInfo.Controls.Add(_identitySummary);

        var rightControls = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
            Margin = Padding.Empty
        };
        rightControls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rightControls.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        rightControls.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var apiBtnHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
        var apiButton = new RoundedActionButton
        {
            Text = "🔑 Atur API Key Gemini",
            Dock = DockStyle.Right,
            Width = 188,
            CornerRadius = 10,
            OuterBackColor = Color.White,
            FillColor = UbuntuTheme.SecondaryBackground,
            HoverColor = ColorTranslator.FromHtml("#FFE5B8"),
            BorderColor = ColorTranslator.FromHtml("#E2CFAF"),
            ForeColor = UbuntuTheme.TextPrimary,
            Font = UbuntuTheme.FontCaptionBold
        };
        apiButton.Click += (_, _) => ConfigureApiKey();
        apiBtnHost.Controls.Add(apiButton);

        _apiStatusBadge.Dock = DockStyle.Fill;
        _apiStatusBadge.TextAlign = ContentAlignment.MiddleRight;
        _apiStatusBadge.AutoEllipsis = true;
        _apiStatusBadge.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);

        rightControls.Controls.Add(apiBtnHost, 0, 0);
        rightControls.Controls.Add(_apiStatusBadge, 0, 1);

        grid.Controls.Add(leftInfo, 0, 0);
        grid.Controls.Add(rightControls, 1, 0);
        card.Controls.Add(grid);
        return card;
    }

    private Control BuildLeftPanelCard()
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 16,
            CardColor = Color.White,
            OuterBackColor = UbuntuTheme.PrimaryBackground,
            Padding = new Padding(12),
            Margin = new Padding(0, 0, 12, 0)
        };

        var tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = UbuntuTheme.FontBodyBold
        };

        var createTab = new TabPage("📝 Susun && Prompt")
        {
            BackColor = Color.White,
            Padding = new Padding(6, 8, 6, 4)
        };
        createTab.Controls.Add(BuildGeneratorForm());

        var archiveTab = new TabPage("📂 Arsip Modul")
        {
            BackColor = Color.White,
            Padding = new Padding(8)
        };
        archiveTab.Controls.Add(BuildArchivePanel());

        tabs.TabPages.Add(createTab);
        tabs.TabPages.Add(archiveTab);
        card.Controls.Add(tabs);
        return card;
    }

    private Control BuildGeneratorForm()
    {
        var scroll = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.White
        };

        var form = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            BackColor = Color.White,
            Padding = new Padding(2, 0, 8, 10)
        };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var rowClassMapel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.White,
            Margin = new Padding(0, 2, 0, 4)
        };
        rowClassMapel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        rowClassMapel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));

        _classroomBox.DropDownStyle = ComboBoxStyle.DropDown;
        _classroomBox.Font = UbuntuTheme.FontBody;
        _classroomBox.SelectedIndexChanged += (_, _) => InferPhaseFromClassroom();
        rowClassMapel.Controls.Add(CreateFieldBlock("Kelas", _classroomBox, new Padding(0, 0, 6, 0)), 0, 0);

        _subjectBox.DropDownStyle = ComboBoxStyle.DropDown;
        _subjectBox.Font = UbuntuTheme.FontBody;
        rowClassMapel.Controls.Add(CreateFieldBlock("Mata Pelajaran", _subjectBox, new Padding(6, 0, 0, 0)), 1, 0);
        form.Controls.Add(rowClassMapel);

        var rowPhaseTime = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.White,
            Margin = new Padding(0, 2, 0, 4)
        };
        rowPhaseTime.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        rowPhaseTime.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

        _phaseBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _phaseBox.Font = UbuntuTheme.FontBody;
        _phaseBox.Items.AddRange(
        [
            "Fase A (Kelas 1–2 SD)",
            "Fase B (Kelas 3–4 SD)",
            "Fase C (Kelas 5–6 SD)",
            "Fase D (SMP)",
            "Fase E / F (SMA/SMK)"
        ]);
        _phaseBox.SelectedIndex = 0;
        rowPhaseTime.Controls.Add(CreateFieldBlock("Fase Kurikulum", _phaseBox, new Padding(0, 0, 6, 0)), 0, 0);

        _durationBox.Text = "2 x 35 menit";
        _durationBox.Font = UbuntuTheme.FontBody;
        _durationBox.PlaceholderText = "2 x 35 menit";
        rowPhaseTime.Controls.Add(CreateFieldBlock("Alokasi Waktu", _durationBox, new Padding(6, 0, 0, 0)), 1, 0);
        form.Controls.Add(rowPhaseTime);

        _topicBox.Font = UbuntuTheme.FontBody;
        _topicBox.PlaceholderText = "Contoh: Perubahan Wujud Benda di Sekitar Kita";
        AddFormRow(form, "Topik / Materi Pokok *", _topicBox);

        _modelBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _modelBox.Font = UbuntuTheme.FontBody;
        _modelBox.Items.AddRange(
        [
            "Problem Based Learning (PBL)",
            "Project Based Learning (PjBL)",
            "Discovery Learning",
            "Inquiry Learning",
            "Cooperative Learning"
        ]);
        _modelBox.SelectedIndex = 0;
        AddFormRow(form, "Sintaks Model Pembelajaran", _modelBox);

        _pedagogyFocusBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _pedagogyFocusBox.Font = UbuntuTheme.FontBody;
        _pedagogyFocusBox.Items.AddRange(
        [
            "Deep Learning (Mindful, Meaningful, Joyful) + CTL",
            "Contextual Teaching & Learning (CTL) Berbasis Lingkungan",
            "Deep Learning: Penalaran Kritis & Eksplorasi Nyata",
            "Diferensiasi & Penguatan Profil Lulusan"
        ]);
        _pedagogyFocusBox.SelectedIndex = 0;
        AddFormRow(form, "Fokus Pedagogi Mendalam", _pedagogyFocusBox);

        _localContextBox.Multiline = true;
        _localContextBox.Height = 52;
        _localContextBox.ScrollBars = ScrollBars.Vertical;
        _localContextBox.Font = UbuntuTheme.FontBody;
        _localContextBox.PlaceholderText = "Contoh: Lingkungan sekitar sekolah, kebun, pasar tradisional, kebiasaan siswa di rumah...";
        AddFormRow(form, "Konteks Lokal && Media Nyata (CTL)", _localContextBox);

        _objectivesBox.Multiline = true;
        _objectivesBox.Height = 48;
        _objectivesBox.ScrollBars = ScrollBars.Vertical;
        _objectivesBox.Font = UbuntuTheme.FontBody;
        _objectivesBox.PlaceholderText = "Opsional: kosongkan agar dirumuskan otomatis sesuai CP";
        AddFormRow(form, "Tujuan Pembelajaran (Opsional)", _objectivesBox);

        _generateAiButton.Text = "✨ Susun Otomatis dengan Gemini AI";
        _generateAiButton.Height = 40;
        _generateAiButton.Dock = DockStyle.Top;
        _generateAiButton.CornerRadius = 11;
        _generateAiButton.OuterBackColor = Color.White;
        _generateAiButton.FillColor = UbuntuTheme.SecondaryBrand;
        _generateAiButton.HoverColor = UbuntuTheme.SecondaryBrandHover;
        _generateAiButton.ForeColor = Color.White;
        _generateAiButton.Font = UbuntuTheme.FontBodyBold;
        _generateAiButton.Margin = new Padding(0, 10, 0, 6);
        _generateAiButton.Click += async (_, _) => await GenerateWithAiAsync();
        form.Controls.Add(_generateAiButton);

        _copyPromptButton.Text = "📋 Salin Master Prompt (Deep Learning && CTL)";
        _copyPromptButton.Height = 38;
        _copyPromptButton.Dock = DockStyle.Top;
        _copyPromptButton.CornerRadius = 11;
        _copyPromptButton.OuterBackColor = Color.White;
        _copyPromptButton.FillColor = UbuntuTheme.PrimaryBrand;
        _copyPromptButton.HoverColor = UbuntuTheme.PrimaryBrandHover;
        _copyPromptButton.ForeColor = Color.White;
        _copyPromptButton.Font = UbuntuTheme.FontBodyBold;
        _copyPromptButton.Margin = new Padding(0, 0, 0, 6);
        _copyPromptButton.Click += (_, _) => CopyPromptToClipboard();
        form.Controls.Add(_copyPromptButton);

        var secondaryRow = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Color.White,
            Margin = Padding.Empty
        };
        secondaryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        secondaryRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        _previewPromptButton.Text = "👁 Pratinjau Prompt";
        _previewPromptButton.Dock = DockStyle.Fill;
        _previewPromptButton.CornerRadius = 10;
        _previewPromptButton.OuterBackColor = Color.White;
        _previewPromptButton.FillColor = UbuntuTheme.SecondaryBackground;
        _previewPromptButton.HoverColor = ColorTranslator.FromHtml("#FFE5B8");
        _previewPromptButton.BorderColor = ColorTranslator.FromHtml("#E2CFAF");
        _previewPromptButton.ForeColor = UbuntuTheme.TextPrimary;
        _previewPromptButton.Font = UbuntuTheme.FontCaptionBold;
        _previewPromptButton.Margin = new Padding(0, 0, 4, 0);
        _previewPromptButton.Click += (_, _) => PreviewPromptInEditor();

        _generateOfflineButton.Text = "📄 Kerangka Offline";
        _generateOfflineButton.Dock = DockStyle.Fill;
        _generateOfflineButton.CornerRadius = 10;
        _generateOfflineButton.OuterBackColor = Color.White;
        _generateOfflineButton.FillColor = UbuntuTheme.PrimaryBackground;
        _generateOfflineButton.HoverColor = UbuntuTheme.SecondaryBackground;
        _generateOfflineButton.BorderColor = ColorTranslator.FromHtml("#E2CFAF");
        _generateOfflineButton.ForeColor = UbuntuTheme.TextPrimary;
        _generateOfflineButton.Font = UbuntuTheme.FontCaptionBold;
        _generateOfflineButton.Margin = new Padding(4, 0, 0, 0);
        _generateOfflineButton.Click += (_, _) => GenerateOfflineTemplate();

        secondaryRow.Controls.Add(_previewPromptButton, 0, 0);
        secondaryRow.Controls.Add(_generateOfflineButton, 1, 0);
        form.Controls.Add(secondaryRow);

        scroll.Controls.Add(form);
        return scroll;
    }

    private static Panel CreateFieldBlock(string labelText, Control input, Padding margin)
    {
        var box = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Margin = margin
        };
        var lbl = new Label
        {
            Text = labelText,
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = UbuntuTheme.TextPrimary,
            Font = UbuntuTheme.FontCaptionBold
        };
        input.Location = new Point(0, 20);
        input.Width = 160;
        input.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        box.Controls.Add(lbl);
        box.Controls.Add(input);
        return box;
    }

    private Control BuildArchivePanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.White,
            Margin = Padding.Empty
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        _archiveSearchBox.Dock = DockStyle.Fill;
        _archiveSearchBox.Font = UbuntuTheme.FontBody;
        _archiveSearchBox.PlaceholderText = "Cari topik, mapel, atau kelas...";
        _archiveSearchBox.TextChanged += (_, _) => RefreshArchiveList();
        panel.Controls.Add(_archiveSearchBox, 0, 0);

        _archiveListBox.Dock = DockStyle.Fill;
        _archiveListBox.IntegralHeight = false;
        _archiveListBox.Font = UbuntuTheme.FontBody;
        _archiveListBox.BackColor = UbuntuTheme.PrimaryBackground;
        _archiveListBox.BorderStyle = BorderStyle.FixedSingle;
        _archiveListBox.MouseDoubleClick += (_, _) => OpenSelectedArchive();
        panel.Controls.Add(_archiveListBox, 0, 1);

        var actions = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.White,
            Padding = new Padding(0, 6, 0, 0),
            Margin = Padding.Empty
        };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));

        var openBtn = new RoundedActionButton
        {
            Text = "Buka",
            Dock = DockStyle.Fill,
            CornerRadius = 9,
            OuterBackColor = Color.White,
            FillColor = UbuntuTheme.SecondaryBrand,
            HoverColor = UbuntuTheme.SecondaryBrandHover,
            ForeColor = Color.White,
            Font = UbuntuTheme.FontCaptionBold,
            Margin = new Padding(0, 0, 4, 0)
        };
        openBtn.Click += (_, _) => OpenSelectedArchive();

        var newBtn = new RoundedActionButton
        {
            Text = "Baru",
            Dock = DockStyle.Fill,
            CornerRadius = 9,
            OuterBackColor = Color.White,
            FillColor = UbuntuTheme.SecondaryBackground,
            HoverColor = ColorTranslator.FromHtml("#FFE5B8"),
            BorderColor = ColorTranslator.FromHtml("#E2CFAF"),
            ForeColor = UbuntuTheme.TextPrimary,
            Font = UbuntuTheme.FontCaptionBold,
            Margin = new Padding(2, 0, 2, 0)
        };
        newBtn.Click += (_, _) => StartNewDraft();

        var deleteBtn = new RoundedActionButton
        {
            Text = "Hapus",
            Dock = DockStyle.Fill,
            CornerRadius = 9,
            OuterBackColor = Color.White,
            FillColor = ColorTranslator.FromHtml("#FDEDED"),
            HoverColor = ColorTranslator.FromHtml("#FAD7D7"),
            BorderColor = ColorTranslator.FromHtml("#E6B4B4"),
            ForeColor = ColorTranslator.FromHtml("#A82424"),
            Font = UbuntuTheme.FontCaptionBold,
            Margin = new Padding(4, 0, 0, 0)
        };
        deleteBtn.Click += (_, _) => DeleteSelectedArchive();

        actions.Controls.Add(openBtn, 0, 0);
        actions.Controls.Add(newBtn, 1, 0);
        actions.Controls.Add(deleteBtn, 2, 0);
        panel.Controls.Add(actions, 0, 2);

        return panel;
    }

    private Control BuildRightEditorCard()
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 16,
            CardColor = Color.White,
            OuterBackColor = UbuntuTheme.PrimaryBackground,
            Padding = new Padding(14),
            Margin = Padding.Empty
        };

        var container = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
            Margin = Padding.Empty
        };
        container.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        container.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        container.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = Color.White,
            Margin = new Padding(0, 0, 0, 8)
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        toolbar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _editorStatusLabel.Text = "Siap menyusun Modul Ajar.";
        _editorStatusLabel.Dock = DockStyle.Fill;
        _editorStatusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _editorStatusLabel.AutoEllipsis = true;
        _editorStatusLabel.ForeColor = UbuntuTheme.TextSecondary;
        _editorStatusLabel.Font = UbuntuTheme.FontCaption;

        var saveButton = new RoundedActionButton
        {
            Text = "💾 Simpan",
            Dock = DockStyle.Fill,
            CornerRadius = 10,
            OuterBackColor = Color.White,
            FillColor = UbuntuTheme.SecondaryBrand,
            HoverColor = UbuntuTheme.SecondaryBrandHover,
            ForeColor = Color.White,
            Font = UbuntuTheme.FontCaptionBold,
            Margin = new Padding(3, 0, 2, 0)
        };
        saveButton.Click += (_, _) => SaveCurrentPlan();

        var kopButton = new RoundedActionButton
        {
            Text = "🏫 Kop",
            Dock = DockStyle.Fill,
            CornerRadius = 10,
            OuterBackColor = Color.White,
            FillColor = UbuntuTheme.SecondaryBackground,
            HoverColor = ColorTranslator.FromHtml("#FFE5B8"),
            BorderColor = ColorTranslator.FromHtml("#E2CFAF"),
            ForeColor = UbuntuTheme.TextPrimary,
            Font = UbuntuTheme.FontCaptionBold,
            Margin = new Padding(2, 0, 2, 0)
        };
        kopButton.Click += (_, _) =>
        {
            using var dlg = new LessonHeaderDialog(_academic.GetSchoolProfile());
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
            {
                _editorStatusLabel.Text = "Kop & logo Modul Ajar diperbarui.";
            }
        };

        var exportWordButton = new RoundedActionButton
        {
            Text = "📥 Word",
            Dock = DockStyle.Fill,
            CornerRadius = 10,
            OuterBackColor = Color.White,
            FillColor = UbuntuTheme.PrimaryBrand,
            HoverColor = UbuntuTheme.PrimaryBrandHover,
            ForeColor = Color.White,
            Font = UbuntuTheme.FontCaptionBold,
            Margin = new Padding(2, 0, 2, 0)
        };
        exportWordButton.Click += (_, _) => ExportCurrentPlanToWord();

        var copyTextButton = new RoundedActionButton
        {
            Text = "📋 Salin",
            Dock = DockStyle.Fill,
            CornerRadius = 10,
            OuterBackColor = Color.White,
            FillColor = UbuntuTheme.SecondaryBackground,
            HoverColor = ColorTranslator.FromHtml("#FFE5B8"),
            BorderColor = ColorTranslator.FromHtml("#E2CFAF"),
            ForeColor = UbuntuTheme.TextPrimary,
            Font = UbuntuTheme.FontCaptionBold,
            Margin = new Padding(2, 0, 2, 0)
        };
        copyTextButton.Click += (_, _) => CopyEditorContent();

        var p5Button = new RoundedActionButton
        {
            Text = "🌱 P5",
            Dock = DockStyle.Fill,
            CornerRadius = 10,
            OuterBackColor = Color.White,
            FillColor = ColorTranslator.FromHtml("#2E7D32"),
            HoverColor = ColorTranslator.FromHtml("#256629"),
            ForeColor = Color.White,
            Font = UbuntuTheme.FontCaptionBold,
            Margin = new Padding(2, 0, 0, 0)
        };
        p5Button.Click += (_, _) =>
        {
            using var dlg = new P5ProjectDialog(new P5ProjectReportRequest { ClassName = _classroomBox.Text });
            dlg.ShowDialog(FindForm());
        };

        toolbar.Controls.Add(_editorStatusLabel, 0, 0);
        toolbar.Controls.Add(saveButton, 1, 0);
        toolbar.Controls.Add(kopButton, 2, 0);
        toolbar.Controls.Add(exportWordButton, 3, 0);
        toolbar.Controls.Add(copyTextButton, 4, 0);
        toolbar.Controls.Add(p5Button, 5, 0);
        container.Controls.Add(toolbar, 0, 0);

        var editorSurface = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = ColorTranslator.FromHtml("#EAD9BC"),
            Padding = new Padding(1)
        };
        _contentEditor.Dock = DockStyle.Fill;
        _contentEditor.Multiline = true;
        _contentEditor.ScrollBars = ScrollBars.Both;
        _contentEditor.WordWrap = true;
        _contentEditor.BorderStyle = BorderStyle.None;
        _contentEditor.BackColor = ColorTranslator.FromHtml("#FFFDF9");
        _contentEditor.ForeColor = UbuntuTheme.TextPrimary;
        _contentEditor.Font = new Font("Segoe UI", 10F);
        _contentEditor.PlaceholderText =
            "Hasil Modul Ajar (Deep Learning & CTL) atau Master Prompt siap tempel akan tampil di sini...\r\n\r\n" +
            "Tips: Klik tombol '🏫 Kop' di atas untuk mengatur Logo Dinas, Logo Sekolah, dan Kepala Surat sebelum mengunduh Word (.docx).";
        editorSurface.Controls.Add(_contentEditor);
        container.Controls.Add(editorSurface, 0, 1);

        card.Controls.Add(container);
        return card;
    }

    private static void AddFormRow(TableLayoutPanel panel, string labelText, Control input)
    {
        panel.Controls.Add(new Label
        {
            Text = labelText,
            AutoSize = true,
            ForeColor = UbuntuTheme.TextPrimary,
            Font = UbuntuTheme.FontCaptionBold,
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
            ? "Sekolah belum diatur"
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
        _apiStatusBadge.Text = hasKey
            ? "● API Key Gemini Aktif"
            : "○ Mode Prompt & Offline";
        _apiStatusBadge.ForeColor = hasKey
            ? ColorTranslator.FromHtml("#1B7A3E")
            : UbuntuTheme.PrimaryBrand;
    }

    private void InferPhaseFromClassroom()
    {
        var text = _classroomBox.Text.Trim();
        if (text.Contains('1') || text.Contains('2'))
        {
            _phaseBox.SelectedIndex = 0;
        }
        else if (text.Contains('3') || text.Contains('4'))
        {
            _phaseBox.SelectedIndex = 1;
        }
        else if (text.Contains('5') || text.Contains('6'))
        {
            _phaseBox.SelectedIndex = 2;
        }
    }

    private bool TryBuildRequest(out LessonPlanDraftRequest request)
    {
        var topic = _topicBox.Text.Trim();
        if (topic.Length == 0)
        {
            MessageBox.Show(
                FindForm(),
                "Isi Topik / Materi Pokok terlebih dahulu sebelum menyusun modul ajar atau prompt.",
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
        var focus = _pedagogyFocusBox.SelectedItem?.ToString() ?? "Deep Learning + CTL";

        var combinedNotes = string.IsNullOrWhiteSpace(_localContextBox.Text)
            ? $"Fokus Pedagogi: {focus}."
            : $"Fokus Pedagogi: {focus}. Konteks Lokal & Media Nyata: {_localContextBox.Text.Trim()}";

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
            combinedNotes);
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
                "API Key Gemini belum diatur.\r\n\r\n" +
                "• Pilih YES untuk memasukkan API Key Gemini sekarang.\r\n" +
                "• Pilih NO untuk menyalin Master Prompt (Deep Learning + CTL) agar bisa ditempel langsung ke ChatGPT / Gemini Web.",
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
                CopyPromptToClipboard();
                return;
            }
        }

        try
        {
            SetGeneratingState(true);
            var generated = await _assistService.GenerateWithGeminiAsync(apiKey, request);
            _currentPlanId = 0;
            _contentEditor.Text = generated;
            _editorStatusLabel.Text = $"Modul siap ({request.SubjectName} — {request.ClassroomName})";
        }
        catch (Exception exception)
        {
            var fallbackChoice = MessageBox.Show(
                FindForm(),
                $"{exception.Message}\r\n\r\nIngin langsung menyalin Master Prompt (Deep Learning + CTL) ke Clipboard agar bisa digunakan di browser?",
                "Koneksi Gemini AI terkendala",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (fallbackChoice == DialogResult.Yes)
            {
                CopyPromptToClipboard();
            }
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
        _copyPromptButton.Enabled = !generating;
        _generateOfflineButton.Enabled = !generating;
        _generateAiButton.Text = generating
            ? "⏳ Menyusun Modul Deep Learning..."
            : "✨ Susun Otomatis dengan Gemini AI";
    }

    private void GenerateOfflineTemplate()
    {
        if (!TryBuildRequest(out var request))
        {
            return;
        }

        _currentPlanId = 0;
        _contentEditor.Text = _assistService.BuildOfflineTemplate(request);
        _editorStatusLabel.Text = $"Kerangka offline siap ({request.SubjectName} — {request.ClassroomName})";
    }

    private void PreviewPromptInEditor()
    {
        if (!TryBuildRequest(out var request))
        {
            return;
        }

        _currentPlanId = 0;
        _contentEditor.Text = _assistService.BuildPrompt(request);
        _editorStatusLabel.Text = $"Pratinjau Prompt siap ({request.SubjectName} — {request.Topic})";
    }

    private void CopyPromptToClipboard()
    {
        if (!TryBuildRequest(out var request))
        {
            return;
        }

        var prompt = _assistService.BuildPrompt(request);
        Clipboard.SetText(prompt);
        _contentEditor.Text = prompt;
        _editorStatusLabel.Text = $"Master Prompt tersalin ({request.Topic})";

        MessageBox.Show(
            FindForm(),
            "Master Prompt (Deep Learning + Contextual Teaching & Learning) sudah disalin ke Clipboard dan ditampilkan di editor!\r\n\r\n" +
            "Silakan tempelkan (Ctrl + V) ke ChatGPT, Claude, DeepSeek, atau Gemini Web kapan saja.",
            "Master Prompt Disalin",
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
            _editorStatusLabel.Text = $"Tersimpan • {record.SubjectName} ({record.ClassroomName})";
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
                $"File Word berhasil dibuat lengkap dengan Kop & Logo Sekolah:\r\n{dialog.FileName}",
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
            "Isi editor berhasil disalin ke Clipboard.",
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
        _editorStatusLabel.Text = $"Membuka arsip • {record.SubjectName} ({record.ClassroomName})";
    }

    private void StartNewDraft()
    {
        _currentPlanId = 0;
        _topicBox.Clear();
        _localContextBox.Clear();
        _objectivesBox.Clear();
        _contentEditor.Clear();
        _editorStatusLabel.Text = "Draf baru • Isi formulir di kiri lalu susun modul.";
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
            Height = 230,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = UbuntuTheme.PrimaryBackground
        };

        var description = new Label
        {
            Text = "Masukkan API Key dari Google AI Studio (Gemini) untuk menyusun Modul Ajar otomatis.\r\nJika koneksi Google dibatasi, Anda tetap bisa menyalin Master Prompt Deep Learning & CTL.",
            Left = 18,
            Top = 16,
            Width = 410,
            Height = 52,
            ForeColor = UbuntuTheme.TextSecondary,
            Font = UbuntuTheme.FontCaption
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
            AutoSize = true,
            Font = UbuntuTheme.FontCaption
        };
        showCheck.CheckedChanged += (_, _) => keyInput.UseSystemPasswordChar = !showCheck.Checked;

        var saveBtn = new Button
        {
            Text = "Simpan",
            DialogResult = DialogResult.OK,
            Left = 258,
            Top = 144,
            Width = 82,
            Height = 32
        };
        UbuntuTheme.StyleAubergineButton(saveBtn);

        var cancelBtn = new Button
        {
            Text = "Batal",
            DialogResult = DialogResult.Cancel,
            Left = 346,
            Top = 144,
            Width = 82,
            Height = 32
        };
        UbuntuTheme.StyleSecondaryButton(cancelBtn);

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

    private sealed class ArchiveDisplayItem
    {
        public ArchiveDisplayItem(LessonPlanRecord record)
        {
            Record = record;
            Label = $"[{record.ClassroomName}] {record.SubjectName} — {record.Topic}";
        }

        public LessonPlanRecord Record { get; }
        public string Label { get; }
    }
}