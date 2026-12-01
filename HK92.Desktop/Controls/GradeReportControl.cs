using System.Drawing;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;

namespace HK92.Desktop.Controls;

public sealed class GradeReportControl : UserControl
{
    private readonly AcademicRepository _academic;
    private readonly GradeRepository _grades;
    private readonly AcademicPeriod? _period;
    private readonly ComboBox _classroom = new();
    private readonly ComboBox _subject = new();
    private readonly Button _differentiationButton = new();
    private readonly Button _whatsAppButton = new();
    private readonly DataGridView _grid = new();
    private readonly Label _periodLabel = new();

    public GradeReportControl(AcademicRepository academic, GradeRepository grades)
    {
        _academic = academic;
        _grades = grades;
        _period = academic.GetActivePeriod();
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Padding = new Padding(22);
        BuildLayout();
        LoadOptions();
        RefreshRows();
    }

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var heading = new Panel { Dock = DockStyle.Fill };
        heading.Controls.Add(new Label
        {
            Text = "Rekap Nilai",
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = Color.FromArgb(51, 51, 51),
            Font = new Font("Segoe UI", 16F, FontStyle.Bold)
        });
        heading.Controls.Add(_periodLabel);
        _periodLabel.Location = new Point(0, 38);
        _periodLabel.AutoSize = true;
        _periodLabel.ForeColor = Color.FromArgb(112, 107, 103);
        _periodLabel.Font = new Font("Segoe UI", 9F);
        layout.Controls.Add(heading, 0, 0);

        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = Padding.Empty
        };
        _classroom.DropDownStyle = ComboBoxStyle.DropDownList;
        _classroom.Width = 200;
        _classroom.Margin = new Padding(0, 4, 10, 0);
        _classroom.SelectedIndexChanged += (_, _) => RefreshRows();
        _subject.DropDownStyle = ComboBoxStyle.DropDownList;
        _subject.Width = 240;
        _subject.Margin = new Padding(0, 4, 10, 0);
        _subject.SelectedIndexChanged += (_, _) => RefreshRows();

        _differentiationButton.Text = "Analisis Diagnostik & LKPD";
        _differentiationButton.AutoSize = true;
        _differentiationButton.Height = 32;
        _differentiationButton.Margin = new Padding(4, 3, 8, 0);
        _differentiationButton.BackColor = Color.FromArgb(37, 99, 235);
        _differentiationButton.ForeColor = Color.White;
        _differentiationButton.FlatStyle = FlatStyle.Flat;
        _differentiationButton.FlatAppearance.BorderSize = 0;
        _differentiationButton.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _differentiationButton.Padding = new Padding(10, 4, 10, 4);
        _differentiationButton.Click += (_, _) => OpenDifferentiationDialog();

        _whatsAppButton.Text = "Kirim Laporan WA";
        _whatsAppButton.AutoSize = true;
        _whatsAppButton.Height = 32;
        _whatsAppButton.Margin = new Padding(0, 3, 0, 0);
        _whatsAppButton.BackColor = Color.FromArgb(22, 163, 74);
        _whatsAppButton.ForeColor = Color.White;
        _whatsAppButton.FlatStyle = FlatStyle.Flat;
        _whatsAppButton.FlatAppearance.BorderSize = 0;
        _whatsAppButton.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        _whatsAppButton.Padding = new Padding(10, 4, 10, 4);
        _whatsAppButton.Click += (_, _) => OpenParentWhatsAppDialog();

        filters.Controls.Add(_classroom);
        filters.Controls.Add(_subject);
        filters.Controls.Add(_differentiationButton);
        filters.Controls.Add(_whatsAppButton);
        layout.Controls.Add(filters, 0, 1);
        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.AutoGenerateColumns = false;
        _grid.BackgroundColor = Color.White;
        _grid.BorderStyle = BorderStyle.FixedSingle;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.ColumnHeadersHeight = 42;
        _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(247, 246, 244),
            ForeColor = Color.FromArgb(51, 51, 51),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            SelectionBackColor = Color.FromArgb(247, 246, 244),
            SelectionForeColor = Color.FromArgb(51, 51, 51)
        };
        _grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            Font = new Font("Segoe UI", 9.5F),
            SelectionBackColor = Color.FromArgb(242, 231, 241),
            SelectionForeColor = Color.FromArgb(51, 51, 51),
            Padding = new Padding(6)
        };
        _grid.EnableHeadersVisualStyles = false;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        AddColumn("FullName", "Nama siswa", DataGridViewAutoSizeColumnMode.Fill, 35);
        AddColumn("StudentNumber", "Nomor induk", DataGridViewAutoSizeColumnMode.None, 125);
        AddColumn("DailyAverage", "NH", DataGridViewAutoSizeColumnMode.None, 95, "0.##");
        AddColumn("EarlySummative", "Sumatif awal", DataGridViewAutoSizeColumnMode.None, 110, "0.##");
        AddColumn("FinalSummative", "Sumatif akhir", DataGridViewAutoSizeColumnMode.None, 110, "0.##");
        AddColumn("FinalScore", "Nilai akhir", DataGridViewAutoSizeColumnMode.None, 105, "0.##");
        AddColumn("Status", "Ketuntasan", DataGridViewAutoSizeColumnMode.None, 120);
        layout.Controls.Add(_grid, 0, 2);
        Controls.Add(layout);
    }

    private void AddColumn(string name, string title, DataGridViewAutoSizeColumnMode sizing, int width, string? format = null)
    {
        var column = new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = title,
            AutoSizeMode = sizing,
            ReadOnly = true
        };
        if (sizing == DataGridViewAutoSizeColumnMode.Fill) { column.FillWeight = width; }
        else { column.Width = width; }
        if (format is not null) { column.DefaultCellStyle = new DataGridViewCellStyle { Format = format }; }
        _grid.Columns.Add(column);
    }

    private void LoadOptions()
    {
        _periodLabel.Text = _period is null ? "Periode aktif belum diatur." : $"Tahun ajaran {_period.AcademicYear} • Semester {_period.Semester}";
        _classroom.DataSource = _academic.GetClassrooms().ToList();
        _classroom.DisplayMember = nameof(LookupItem.Name);
        _classroom.ValueMember = nameof(LookupItem.Id);
        _subject.DataSource = _academic.GetSubjects().ToList();
        _subject.DisplayMember = nameof(LookupItem.Name);
        _subject.ValueMember = nameof(LookupItem.Id);
        _classroom.Enabled = _period is not null;
        _subject.Enabled = _period is not null;
        _differentiationButton.Enabled = _period is not null;
        _whatsAppButton.Enabled = _period is not null;
    }

    private void RefreshRows()
    {
        _grid.Rows.Clear();
        if (_period is null || _classroom.SelectedValue is not int classroomId || _subject.SelectedValue is not int subjectId) { return; }
        foreach (var grade in _grades.GetRows(_period.Id, classroomId, subjectId))
        {
            _grid.Rows.Add(grade.FullName, grade.StudentNumber is null ? DBNull.Value : grade.StudentNumber, CellValue(grade.DailyAverage), CellValue(grade.EarlySummative), CellValue(grade.FinalSummative), CellValue(grade.FinalScore), grade.Status);
        }
    }

    private void OpenDifferentiationDialog()
    {
        if (_period is null || _classroom.SelectedItem is not LookupItem classroom || _subject.SelectedItem is not LookupItem subject) { return; }
        var rows = _grades.GetRows(_period.Id, classroom.Id, subject.Id);
        if (rows.Count == 0) { MessageBox.Show(this, "Belum ada data nilai siswa.", "Data Kosong", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        var school = _academic.GetSchoolProfile();
        var settings = _academic.GetGradingSettings(_period.Id) ?? new GradingSettings(40m, 30m, 30m, 75m);
        using var dialog = new DifferentiationDialog(school, _period, settings, classroom.Name, subject.Name, rows);
        dialog.ShowDialog(FindForm());
    }

    private void OpenParentWhatsAppDialog()
    {
        if (_period is null || _classroom.SelectedItem is not LookupItem classroom || _subject.SelectedItem is not LookupItem subject) { return; }
        var rows = _grades.GetRows(_period.Id, classroom.Id, subject.Id);
        if (rows.Count == 0) { MessageBox.Show(this, "Belum ada data nilai siswa.", "Data Kosong", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        var selectedIndex = _grid.CurrentRow?.Index ?? 0;
        var school = _academic.GetSchoolProfile();
        var settings = _academic.GetGradingSettings(_period.Id) ?? new GradingSettings(40m, 30m, 30m, 75m);
        using var dialog = new ParentWhatsAppDialog(school, _period, settings, classroom.Name, subject.Name, rows, selectedIndex);
        dialog.ShowDialog(FindForm());
    }

    private static object CellValue(decimal? value) => value is decimal score ? score : DBNull.Value;
}
