using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using HK92.Desktop.Controls;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using HK92.Desktop.Services;
using HK92.Desktop.Theme;

namespace HK92.Desktop;

public sealed class MainForm : Form
{
    private readonly StudentRepository _students;
    private readonly AcademicRepository _academic;
    private readonly GradeRepository _grades;
    private readonly LessonPlanRepository _lessonPlans;
    private readonly Dictionary<string, RoundedActionButton> _navigationButtons = new(StringComparer.Ordinal);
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
        MinimumSize = new Size(1060, 700);
        Size = new Size(1280, 820);
        BackColor = UbuntuTheme.PrimaryBackground;
        Font = UbuntuTheme.FontBody;

        var shell = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty
        };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 254));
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
            BackColor = UbuntuTheme.SecondaryBrand,
            Padding = new Padding(18, 20, 18, 14)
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
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));

        var brand = new Panel { Dock = DockStyle.Fill };
        var logoRow = new FlowLayoutPanel
        {
            Location = new Point(2, 0),
            Height = 42,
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
            ForeColor = UbuntuTheme.PrimaryBrand,
            Font = new Font("Segoe UI", 24F, FontStyle.Bold),
            Margin = Padding.Empty
        });
        brand.Controls.Add(logoRow);
        brand.Controls.Add(new Label
        {
            Text = "Kurikulum Merdeka • Guru SD",
            Location = new Point(4, 47),
            AutoSize = true,
            ForeColor = Color.FromArgb(236, 224, 232),
            Font = new Font("Segoe UI", 9F)
        });
        brand.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 2, BackColor = UbuntuTheme.PrimaryBrand });
        layout.Controls.Add(brand, 0, 0);

        var navigation = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = UbuntuTheme.SecondaryBrand,
            Margin = Padding.Empty,
            Padding = new Padding(0, 12, 0, 0)
        };

        (string Key, string Label)[] menuItems =
        [
            ("Dashboard", "🏠  Dashboard"),
            ("Data Siswa", "👥  Data Siswa"),
            ("Nilai Harian", "📝  Nilai Harian"),
            ("Sumatif Awal", "📊  Sumatif Awal"),
            ("Sumatif Akhir", "🎯  Sumatif Akhir"),
            ("Input Rapor", "📋  Input Rapor"),
            ("Import Data", "📥  Import Data"),
            ("Rekap Nilai", "📈  Rekap Nilai"),
            ("Cetak / Download", "🖨️  Cetak / Download"),
            ("Teacher Assist", "✨  Teacher Assist"),
            ("Dapodik", "🔄  Dapodik & e-Rapor"),
            ("Pengaturan", "⚙️  Pengaturan")
        ];

        foreach (var item in menuItems)
        {
            var button = new RoundedActionButton
            {
                Text = item.Label,
                Size = new Size(202, 42),
                CornerRadius = 11,
                TextAlignment = ContentAlignment.MiddleLeft,
                LeftPadding = 14,
                OuterBackColor = UbuntuTheme.SecondaryBrand,
                FillColor = UbuntuTheme.SecondaryBrand,
                HoverColor = UbuntuTheme.SecondaryBrandHover,
                ForeColor = Color.White,
                Margin = new Padding(0, 0, 0, 6),
                Font = UbuntuTheme.FontBody
            };
            button.Click += (_, _) => NavigateTo(item.Key);
            _navigationButtons.Add(item.Key, button);
            navigation.Controls.Add(button);
        }

        layout.Controls.Add(navigation, 0, 1);
        layout.Controls.Add(new Label
        {
            Text = "● UBUNTU DESKTOP EDITION",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(228, 206, 220),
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
            BackColor = UbuntuTheme.PrimaryBackground,
            Margin = Padding.Empty
        };
        workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

                var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2,
            BackColor = UbuntuTheme.PrimaryBackground,
            Padding = new Padding(28, 18, 28, 4),
            Margin = Padding.Empty
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 182));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 40));

        _pageTitle.Dock = DockStyle.Fill;
        _pageTitle.TextAlign = ContentAlignment.MiddleLeft;
        _pageTitle.ForeColor = UbuntuTheme.TextPrimary;
        _pageTitle.Font = new Font("Segoe UI", 20F, FontStyle.Bold);
        header.Controls.Add(_pageTitle, 0, 0);

        var cloudBackupBtn = new RoundedActionButton
        {
            Text = "☁️  Backup Drive",
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            FillColor = Color.FromArgb(25, 118, 210),
            HoverColor = Color.FromArgb(21, 101, 192),
            Margin = new Padding(0, 8, 10, 8)
        };
        cloudBackupBtn.Click += async (_, _) =>
        {
            cloudBackupBtn.Enabled = false;
            var prevText = cloudBackupBtn.Text;
            cloudBackupBtn.Text = "⏳  Mengunggah...";
            try
            {
                var driveService = new GoogleDriveSyncService();
                var res = await driveService.BackupDatabaseAsync();
                MessageBox.Show(
                    res.Message,
                    res.Success ? "Backup Google Drive Berhasil" : "Backup Google Drive Gagal",
                    MessageBoxButtons.OK,
                    res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Terjadi kesalahan saat koneksi ke Google Drive:\n{ex.Message}",
                    "Error Google Drive",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                cloudBackupBtn.Text = prevText;
                cloudBackupBtn.Enabled = true;
            }
        };
        header.Controls.Add(cloudBackupBtn, 1, 0);
        header.SetRowSpan(cloudBackupBtn, 2);

        var quickMenuBtn = new RoundedActionButton
        {
            Text = "☰   Menu Cepat",
            Dock = DockStyle.Fill,
            CornerRadius = 12,
            FillColor = UbuntuTheme.PrimaryBrand,
            HoverColor = UbuntuTheme.PrimaryBrandHover,
            Margin = new Padding(0, 8, 0, 8)
        };
        quickMenuBtn.Click += (_, _) => ShowQuickLauncherPopup(quickMenuBtn);
        header.Controls.Add(quickMenuBtn, 2, 0);
        header.SetRowSpan(quickMenuBtn, 2);

        _periodTitle.Dock = DockStyle.Fill;
        _periodTitle.TextAlign = ContentAlignment.MiddleLeft;
        _periodTitle.ForeColor = UbuntuTheme.TextSecondary;
        _periodTitle.Font = new Font("Segoe UI", 9.5F);
        header.Controls.Add(_periodTitle, 0, 1);

        _pageBody.Dock = DockStyle.Fill;
        _pageBody.BackColor = UbuntuTheme.PrimaryBackground;
        _pageBody.Padding = new Padding(28, 10, 28, 24);
        _pageBody.AutoScroll = true;
        workspace.Controls.Add(header, 0, 0);
        workspace.Controls.Add(_pageBody, 0, 1);
        return workspace;
    }

    private void NavigateTo(string page)
    {
        _pageTitle.Text = page == "Input Rapor" ? "Input Nilai Rapor Langsung (Leger)" : page;
        UpdatePeriodTitle();
        foreach (var entry in _navigationButtons)
        {
            var selected = entry.Key == page;
            entry.Value.FillColor = selected ? UbuntuTheme.PrimaryBrand : UbuntuTheme.SecondaryBrand;
            entry.Value.HoverColor = selected ? UbuntuTheme.PrimaryBrandHover : UbuntuTheme.SecondaryBrandHover;
            entry.Value.Font = selected ? UbuntuTheme.FontBodyBold : UbuntuTheme.FontBody;
            entry.Value.Invalidate();
        }

        while (_pageBody.Controls.Count > 0)
        {
            var control = _pageBody.Controls[0];
            _pageBody.Controls.RemoveAt(0);
            control.Dispose();
        }

        _pageBody.Padding = page is "Import Data" or "Teacher Assist" or "Input Rapor" or "Dapodik"
            ? new Padding(14, 8, 14, 14)
            : new Padding(28, 10, 28, 24);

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
            "Input Rapor" => new DirectReportInputControl(),
            "Import Data" => new ImportExportControl(_students, _academic, _grades, RefreshDashboard),
            "Rekap Nilai" => new GradeReportControl(_academic, _grades),
            "Cetak / Download" => new PrintExportControl(_students, _academic, _grades),
            "Teacher Assist" => new TeacherAssistControl(_academic, _lessonPlans),
            "Dapodik" => new DapodikSyncControl(RefreshDashboard),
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
            ? "Tahun ajaran: Belum diatur   •   Semester: Belum diatur"
            : $"Tahun ajaran: {period.AcademicYear}   •   Semester: {period.Semester}";
    }

    private Control CreateDashboard()
    {
        var dashboard = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UbuntuTheme.PrimaryBackground,
            Margin = Padding.Empty
        };
        dashboard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        dashboard.RowStyles.Add(new RowStyle(SizeType.Absolute, 148));
        dashboard.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var metricsGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = UbuntuTheme.PrimaryBackground,
            Margin = Padding.Empty
        };
        for (var i = 0; i < 4; i++)
        {
            metricsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        }
        metricsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var period = _academic.GetActivePeriod();
        var subjectCount = _academic.CountSubjects();
        var progress = period is null ? new GradeProgress(0, 0) : _grades.GetProgress(period.Id, subjectCount);

        metricsGrid.Controls.Add(CreateMetricCard(
            "DATA SISWA",
            _students.CountActive().ToString(),
            "Siswa aktif terdaftar",
            new Padding(0, 0, 8, 8)), 0, 0);

        metricsGrid.Controls.Add(CreateMetricCard(
            "MATA PELAJARAN",
            subjectCount.ToString(),
            "Mapel Kurikulum Merdeka",
            new Padding(6, 0, 6, 8)), 1, 0);

        metricsGrid.Controls.Add(CreateMetricCard(
            "NILAI TERISI",
            period is null ? "—" : progress.Filled.ToString(),
            period is null ? "Atur periode aktif" : "Komponen selesai",
            new Padding(6, 0, 6, 8)), 2, 0);

        metricsGrid.Controls.Add(CreateMetricCard(
            "BELUM DIISI",
            period is null ? "—" : Math.Max(0, progress.Total - progress.Filled).ToString(),
            period is null ? "Atur periode aktif" : "Menunggu input",
            new Padding(8, 0, 0, 8)), 3, 0);

        dashboard.Controls.Add(metricsGrid, 0, 0);

        var launcherContainer = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            CornerRadius = 18,
            Padding = new Padding(24, 20, 24, 20),
            Margin = new Padding(0, 10, 0, 0)
        };

        var inner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent
        };
        inner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        inner.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        inner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        inner.Controls.Add(new Label
        {
            Text = "Pusat Akses Cepat Guru",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            ForeColor = UbuntuTheme.TextPrimary,
            Font = new Font("Segoe UI", 14.5F, FontStyle.Bold)
        }, 0, 0);

        inner.Controls.Add(new Label
        {
            Text = "Pilih modul kerja di bawah ini atau gunakan tombol 'Menu Cepat' di kanan atas untuk berpindah layar.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent,
            ForeColor = UbuntuTheme.TextSecondary,
            Font = UbuntuTheme.FontBody
        }, 0, 1);

        var grid3x3 = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 3,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 10, 0, 0)
        };
        for (var c = 0; c < 3; c++) grid3x3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3333F));
        for (var r = 0; r < 3; r++) grid3x3.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3333F));

        (string Icon, string Title, string Sub, string Target, bool Highlight)[] tiles =
        [
            ("👥", "Data Siswa", "Biodata siswa & kontak wali", "Data Siswa", false),
            ("📝", "Nilai Harian", "Penilaian formatif harian", "Nilai Harian", false),
            ("📊", "Sumatif Awal", "Asesmen diagnostik awal", "Sumatif Awal", false),
            ("🎯", "Sumatif Akhir", "Penilaian akhir materi", "Sumatif Akhir", false),
            ("📋", "Input Rapor", "Leger nilai & deskripsi otomatis", "Input Rapor", true),
            ("📈", "Rekap Nilai", "Nilai akhir, KKTP & WA wali", "Rekap Nilai", false),
            ("🖨️", "Cetak / Rapor", "Ekspor rekap & dokumen rapor", "Cetak / Download", false),
            ("✨", "Teacher Assist & P5", "Modul Ajar AI & Laporan P5", "Teacher Assist", true),
            ("⚙️", "Pengaturan", "Profil sekolah, mapel & KKTP", "Pengaturan", false)
        ];

        for (var idx = 0; idx < tiles.Length; idx++)
        {
            var t = tiles[idx];
            var card = new LauncherTileCard(t.Icon, t.Title, t.Sub, t.Highlight, () => NavigateTo(t.Target))
            {
                Dock = DockStyle.Fill
            };
            grid3x3.Controls.Add(card, idx % 3, idx / 3);
        }

        inner.Controls.Add(grid3x3, 0, 2);
        launcherContainer.Controls.Add(inner);
        dashboard.Controls.Add(launcherContainer, 0, 1);
        return dashboard;
    }

    private void ShowQuickLauncherPopup(Control anchor)
    {
        var menu = new ContextMenuStrip
        {
            BackColor = Color.White,
            ForeColor = UbuntuTheme.TextPrimary,
            Font = UbuntuTheme.FontBody,
            ShowImageMargin = false
        };

        (string Label, string Target)[] items =
        [
            ("🏠  Dashboard Utama", "Dashboard"),
            ("👥  Data Siswa", "Data Siswa"),
            ("📝  Nilai Harian", "Nilai Harian"),
            ("📊  Sumatif Awal", "Sumatif Awal"),
            ("🎯  Sumatif Akhir", "Sumatif Akhir"),
            ("📋  Input Nilai Rapor Langsung", "Input Rapor"),
            ("📥  Import Data Excel", "Import Data"),
            ("📈  Rekap Nilai & WA Wali", "Rekap Nilai"),
            ("🖨️  Cetak / Download", "Cetak / Download"),
            ("✨  Teacher Assist (Modul Ajar & P5)", "Teacher Assist"),
            ("⚙️  Pengaturan Sekolah & KKTP", "Pengaturan")
        ];

        foreach (var item in items)
        {
            var menuItem = new ToolStripMenuItem(item.Label)
            {
                Padding = new Padding(10, 7, 18, 7)
            };
            menuItem.Click += (_, _) => NavigateTo(item.Target);
            menu.Items.Add(menuItem);
        }

        menu.Show(anchor, new Point(0, anchor.Height + 6));
    }

    private static Control CreateMetricCard(string caption, string value, string detail, Padding margin)
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            CornerRadius = 16,
            Margin = margin
        };

        card.Controls.Add(new Label
        {
            Text = caption,
            Location = new Point(18, 15),
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = UbuntuTheme.TextSecondary,
            Font = new Font("Segoe UI", 8F, FontStyle.Bold)
        });
        card.Controls.Add(new Label
        {
            Text = value,
            Location = new Point(18, 40),
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = UbuntuTheme.PrimaryBrand,
            Font = new Font("Segoe UI", 24F, FontStyle.Bold)
        });
        card.Controls.Add(new Label
        {
            Text = detail,
            Location = new Point(18, 98),
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = UbuntuTheme.TextSecondary,
            Font = new Font("Segoe UI", 8.25F)
        });
        return card;
    }

    private static Control CreatePlaceholder(string page)
    {
        var placeholder = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CardColor = Color.White,
            CornerRadius = 18,
            Padding = new Padding(24)
        };
        placeholder.Controls.Add(new Label
        {
            Text = page,
            Location = new Point(24, 22),
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = UbuntuTheme.TextPrimary,
            Font = new Font("Segoe UI", 15F, FontStyle.Bold)
        });
        placeholder.Controls.Add(new Label
        {
            Text = $"{GetPageDescription(page)}\r\n\r\nFitur ini belum tersedia.",
            Location = new Point(24, 60),
            MaximumSize = new Size(720, 0),
            AutoSize = true,
            BackColor = Color.Transparent,
            ForeColor = UbuntuTheme.TextSecondary,
            Font = UbuntuTheme.FontBody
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
        "Input Rapor" => "Input nilai rapor langsung dalam format leger lengkap dengan penyusunan deskripsi capaian kompetensi otomatis.",
        "Import Data" => "Impor nilai dari Excel dengan validasi dan pratinjau sebelum penyimpanan.",
        "Rekap Nilai" => "Hitung nilai akhir dari komponen dan tampilkan status ketuntasan.",
        "Cetak / Download" => "Pratinjau dan ekspor rekap nilai untuk dicetak atau diunduh.",
        "Teacher Assist" => "Susun Modul Ajar Kurikulum Merdeka otomatis berbasis AI maupun offline, lengkap dengan arsip lokal dan ekspor Word.",
        "Pengaturan" => "Atur identitas sekolah, kelas, mata pelajaran, periode akademik, bobot, dan batas ketuntasan.",
        _ => "Menu ini disiapkan untuk pengembangan berikutnya."
    };
}
