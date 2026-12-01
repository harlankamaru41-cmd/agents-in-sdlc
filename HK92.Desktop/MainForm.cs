using System.Drawing;
using System.Windows.Forms;
using HK92.Desktop.Controls;
using HK92.Desktop.Data;
using HK92.Desktop.Models;

namespace HK92.Desktop;

public sealed class MainForm : Form
{
    private static readonly Color SidebarColor = Color.FromArgb(44, 0, 30);
    private static readonly Color Aubergine = Color.FromArgb(119, 33, 111);
    private static readonly Color Orange = Color.FromArgb(233, 84, 32);
    private static readonly Color CanvasColor = Color.FromArgb(247, 246, 244);
    private static readonly Color TextColor = Color.FromArgb(51, 51, 51);
    private static readonly Color MutedTextColor = Color.FromArgb(112, 107, 103);

    private readonly StudentRepository _students;
    private readonly AcademicRepository _academic;
    private readonly GradeRepository _grades;
    private readonly LessonPlanRepository _lessonPlans;
    private readonly Dictionary<string, Button> _navigationButtons = new(StringComparer.Ordinal);
    private readonly Label _pageTitle = new();
    private readonly Label _periodTitle = new();
    private readonly Panel _pageBody = new();

    public MainForm(
        StudentRepository students,
        AcademicRepository academic,
        GradeRepository grades,
        LessonPlanRepository lessonPlans)
    {
        _students = students;
        _academic = academic;
        _grades = grades;
        _lessonPlans = lessonPlans;
        Text = "HK92 — Pengolahan Nilai Akademik";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1000, 680);
        Size = new Size(1280, 820);
        BackColor = CanvasColor;
        Font = new Font("Segoe UI", 10F, FontStyle.Regular);

        var shell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.Controls.Add(CreateSidebar(), 0, 0);
        shell.Controls.Add(CreateWorkspace(), 1, 0);
        Controls.Add(shell);

        NavigateTo("Dashboard");
    }

    private Control CreateSidebar()
    {
        var sidebar = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = SidebarColor,
            Padding = new Padding(18, 16, 18, 12)
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        var brand = new Panel { Dock = DockStyle.Fill };
        var logoRow = new FlowLayoutPanel
        {
            Location = new Point(0, 0),
            Height = 40,
            AutoSize = true,
            WrapContents = false,
            Margin = Padding.Empty
        };
        logoRow.Controls.Add(new Label
        {
            Text = "HK",
            AutoSize = true,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 24F, FontStyle.Bold),
            Margin = Padding.Empty
        });
        logoRow.Controls.Add(new Label
        {
            Text = "92",
            AutoSize = true,
            ForeColor = Orange,
            Font = new Font("Segoe UI", 24F, FontStyle.Bold),
            Margin = Padding.Empty
        });
        brand.Controls.Add(logoRow);
        brand.Controls.Add(new Label
        {
            Text = "Pengolahan Nilai Akademik",
            Location = new Point(0, 47),
            AutoSize = true,
            ForeColor = Color.FromArgb(215, 205, 212),
            Font = new Font("Segoe UI", 9F)
        });
        brand.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = Aubergine });
        layout.Controls.Add(brand, 0, 0);

        var navigation = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = SidebarColor,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        string[] menuItems =
        [
            "Dashboard",
            "Data Siswa",
            "Nilai Harian",
            "Sumatif Awal",
            "Sumatif Akhir",
            "Import Data",
            "Rekap Nilai",
            "Cetak / Download",
            "Teacher Assist",
            "Pengaturan"
        ];

        foreach (var item in menuItems)
        {
            var button = new Button
            {
                Text = item,
                Size = new Size(200, 42),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0),
                FlatStyle = FlatStyle.Flat,
                BackColor = SidebarColor,
                ForeColor = Color.White,
                UseVisualStyleBackColor = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 0, 6),
                Font = new Font("Segoe UI", 10F)
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(63, 15, 49);
            button.Click += (_, _) => NavigateTo(item);
            _navigationButtons.Add(item, button);
            navigation.Controls.Add(button);
        }

        layout.Controls.Add(navigation, 0, 1);
        layout.Controls.Add(new Label
        {
            Text = "MODE OFFLINE",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(174, 167, 159),
            Font = new Font("Segoe UI", 8F, FontStyle.Bold)
        }, 0, 2);
        sidebar.Controls.Add(layout);
        return sidebar;
    }

    private Control CreateWorkspace()
    {
        var workspace = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = CanvasColor,
            Margin = Padding.Empty
        };
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.White,
            Padding = new Padding(28, 12, 28, 8),
            Margin = Padding.Empty
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        _pageTitle.Dock = DockStyle.Fill;
        _pageTitle.TextAlign = ContentAlignment.MiddleLeft;
        _pageTitle.ForeColor = TextColor;
        _pageTitle.Font = new Font("Segoe UI", 19F, FontStyle.Bold);
        header.Controls.Add(_pageTitle, 0, 0);
        _periodTitle.Dock = DockStyle.Fill;
        _periodTitle.TextAlign = ContentAlignment.MiddleLeft;
        _periodTitle.ForeColor = MutedTextColor;
        _periodTitle.Font = new Font("Segoe UI", 9F);
        header.Controls.Add(_periodTitle, 0, 1);

        _pageBody.Dock = DockStyle.Fill;
        _pageBody.BackColor = CanvasColor;
        _pageBody.Padding = new Padding(28);
        _pageBody.AutoScroll = true;
        workspace.Controls.Add(header, 0, 0);
        workspace.Controls.Add(_pageBody, 0, 1);
        return workspace;
    }

    private void NavigateTo(string page)
    {
        _pageTitle.Text = page;
        UpdatePeriodTitle();
        foreach (var entry in _navigationButtons)
        {
            var selected = entry.Key == page;
            entry.Value.BackColor = selected ? Aubergine : SidebarColor;
            entry.Value.FlatAppearance.MouseOverBackColor = selected ? Aubergine : Color.FromArgb(63, 15, 49);
        }

        while (_pageBody.Controls.Count > 0)
        {
            var control = _pageBody.Controls[0];
            _pageBody.Controls.RemoveAt(0);
            control.Dispose();
        }

        _pageBody.Padding = new Padding(page is "Import Data" or "Teacher Assist" ? 12 : 28);
        _pageBody.Controls.Add(page switch
        {
            "Dashboard" => CreateDashboard(),
            "Data Siswa" => new StudentManagementControl(_students, _academic, RefreshDashboard),
            "Nilai Harian" => new GradeEntryControl(
                _academic,
                _grades,
                GradeComponent.DailyAverage,
                RefreshDashboard,
                () => NavigateTo("Data Siswa"),
                () => NavigateTo("Pengaturan")),
            "Sumatif Awal" => new GradeEntryControl(
                _academic,
                _grades,
                GradeComponent.EarlySummative,
                RefreshDashboard,
                () => NavigateTo("Data Siswa"),
                () => NavigateTo("Pengaturan")),
            "Sumatif Akhir" => new GradeEntryControl(
                _academic,
                _grades,
                GradeComponent.FinalSummative,
                RefreshDashboard,
                () => NavigateTo("Data Siswa"),
                () => NavigateTo("Pengaturan")),
            "Import Data" => new ImportExportControl(_students, _academic, _grades, RefreshDashboard),
            "Rekap Nilai" => new GradeReportControl(_academic, _grades),
            "Cetak / Download" => new PrintExportControl(_students, _academic, _grades),
            "Teacher Assist" => new TeacherAssistControl(_academic, _lessonPlans),
            "Pengaturan" => new SettingsControl(_academic, RefreshDashboard),
            _ => CreatePlaceholder(page)
        });
    }

    private void RefreshDashboard()
    {
        UpdatePeriodTitle();
        if (_pageTitle.Text == "Dashboard")
        {
            NavigateTo("Dashboard");
        }
    }

    private void UpdatePeriodTitle()
    {
        var period = _academic.GetActivePeriod();
        _periodTitle.Text = period is null
            ? "Tahun ajaran: Belum diatur     •     Semester: Belum diatur"
            : $"Tahun ajaran: {period.AcademicYear}     •     Semester: {period.Semester}";
    }

    private Control CreateDashboard()
    {
        var dashboard = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = CanvasColor,
            Margin = Padding.Empty
        };
        dashboard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        dashboard.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));
        dashboard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var metrics = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            BackColor = CanvasColor,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        var period = _academic.GetActivePeriod();
        var subjectCount = _academic.CountSubjects();
        var progress = period is null ? new GradeProgress(0, 0) : _grades.GetProgress(period.Id, subjectCount);
        metrics.Controls.Add(CreateMetricCard("DATA SISWA", _students.CountActive().ToString(), "Siswa aktif"));
        metrics.Controls.Add(CreateMetricCard("MATA PELAJARAN", subjectCount.ToString(), "Terdaftar"));
        metrics.Controls.Add(CreateMetricCard(
            "NILAI TERISI",
            period is null ? "—" : progress.Filled.ToString(),
            period is null ? "Atur periode aktif" : "Komponen nilai"));
        metrics.Controls.Add(CreateMetricCard(
            "NILAI BELUM DIISI",
            period is null ? "—" : Math.Max(0, progress.Total - progress.Filled).ToString(),
            period is null ? "Atur periode aktif" : "Komponen nilai"));
        dashboard.Controls.Add(metrics, 0, 0);

        var setup = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(24),
            Margin = new Padding(0, 8, 0, 0)
        };
        setup.Controls.Add(new Label
        {
            Text = "Mulai dari Pengaturan",
            Location = new Point(24, 22),
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 15F, FontStyle.Bold)
        });
        setup.Controls.Add(new Label
        {
            Text = "Lengkapi identitas sekolah, kelas, mata pelajaran, dan tahun ajaran sebelum mulai mengelola nilai.",
            Location = new Point(24, 60),
            MaximumSize = new Size(720, 0),
            AutoSize = true,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 10F)
        });
        var actions = new FlowLayoutPanel
        {
            Location = new Point(24, 108),
            AutoSize = true,
            WrapContents = false
        };
        var openSettings = new Button
        {
            Text = "Buka pengaturan",
            Size = new Size(160, 38),
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 10, 0)
        };
        openSettings.FlatAppearance.BorderSize = 0;
        openSettings.Click += (_, _) => NavigateTo("Pengaturan");
        actions.Controls.Add(openSettings);
        var openStudents = new Button
        {
            Text = "Kelola data siswa",
            Size = new Size(170, 38),
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        openStudents.FlatAppearance.BorderSize = 0;
        openStudents.Click += (_, _) => NavigateTo("Data Siswa");
        actions.Controls.Add(openStudents);
        setup.Controls.Add(actions);
        dashboard.Controls.Add(setup, 0, 1);
        return dashboard;
    }

    private static Control CreateMetricCard(string caption, string value, string detail)
    {
        var card = new Panel
        {
            Size = new Size(168, 130),
            BackColor = Color.White,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 14, 12)
        };
        card.Controls.Add(new Label
        {
            Text = caption,
            Location = new Point(14, 13),
            AutoSize = true,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold)
        });
        card.Controls.Add(new Label
        {
            Text = value,
            Location = new Point(14, 40),
            AutoSize = true,
            ForeColor = Aubergine,
            Font = new Font("Segoe UI", 23F, FontStyle.Bold)
        });
        card.Controls.Add(new Label
        {
            Text = detail,
            Location = new Point(14, 96),
            AutoSize = true,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 8F)
        });
        return card;
    }

    private static Control CreatePlaceholder(string page)
    {
        var placeholder = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(24)
        };
        placeholder.Controls.Add(new Label
        {
            Text = page,
            Location = new Point(24, 22),
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 15F, FontStyle.Bold)
        });
        placeholder.Controls.Add(new Label
        {
            Text = $"{GetPageDescription(page)}\r\n\r\nFitur ini belum tersedia.",
            Location = new Point(24, 60),
            MaximumSize = new Size(720, 0),
            AutoSize = true,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 10F)
        });
        return placeholder;
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        GridStyleHelper.ApplyToAllGrids(this);
    }

    private static string GetPageDescription(string page) => page switch
    {
        "Nilai Harian" => "Input nilai harian siswa per mata pelajaran dan periode.",
        "Sumatif Awal" => "Input nilai sumatif awal siswa per mata pelajaran dan periode.",
        "Sumatif Akhir" => "Input nilai sumatif akhir siswa per mata pelajaran dan periode.",
        "Import Data" => "Impor nilai dari Excel dengan validasi dan pratinjau sebelum penyimpanan.",
        "Rekap Nilai" => "Hitung nilai akhir dari komponen dan tampilkan status ketuntasan.",
        "Cetak / Download" => "Pratinjau dan ekspor rekap nilai untuk dicetak atau diunduh.",
        "Teacher Assist" => "Susun Modul Ajar Kurikulum Merdeka otomatis berbasis AI maupun offline, lengkap dengan arsip lokal dan ekspor Word.",
        "Pengaturan" => "Atur identitas sekolah, kelas, mata pelajaran, periode akademik, bobot, dan batas ketuntasan.",
        _ => "Menu ini disiapkan untuk pengembangan berikutnya."
    };
}