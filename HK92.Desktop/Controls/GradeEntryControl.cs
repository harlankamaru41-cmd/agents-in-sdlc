using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Controls;

public sealed class GradeEntryControl : UserControl
{
    private static readonly Color Aubergine = Color.FromArgb(119, 33, 111);
    private static readonly Color TextColor = Color.FromArgb(51, 51, 51);
    private static readonly Color MutedTextColor = Color.FromArgb(112, 107, 103);

    private readonly AcademicRepository _academic;
    private readonly GradeRepository _grades;
    private readonly GradeComponent _component;
    private readonly Action _onChanged;
    private readonly Action _openStudents;
    private readonly Action _openSettings;
    private readonly ComboBox _classroom = new();
    private readonly ComboBox _subject = new();
    private readonly DateTimePicker _meetingMonth = new();
    private readonly DataGridView _grid = new();
    private readonly Button _saveButton = new();
    private readonly Label _periodLabel = new();
    private readonly Label _gridStatus = new();
    private readonly LinkLabel _setupLink = new();
    private readonly AcademicPeriod? _period;
    private IReadOnlyList<LessonMeeting> _meetings = [];
    private Action? _setupAction;
    private LookupItem? _lastSelectedSubject;

    public GradeEntryControl(
        AcademicRepository academic,
        GradeRepository grades,
        GradeComponent component,
        Action onChanged,
        Action openStudents,
        Action openSettings)
    {
        _academic = academic;
        _grades = grades;
        _component = component;
        _onChanged = onChanged;
        _openStudents = openStudents;
        _openSettings = openSettings;
        _period = academic.GetActivePeriod();
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Padding = new Padding(22);
        BuildLayout();
        LoadOptions();
        RefreshRows();
    }

    private bool IsDailyInput => _component == GradeComponent.DailyAverage;

    private void BuildLayout()
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));

        var heading = new Panel { Dock = DockStyle.Fill };
        heading.Controls.Add(new Label
        {
            Text = $"Input {_component switch
            {
                GradeComponent.DailyAverage => "Nilai Harian",
                GradeComponent.EarlySummative => "Sumatif Awal",
                _ => "Sumatif Akhir"
            }}",
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 16F, FontStyle.Bold)
        });
        heading.Controls.Add(_periodLabel);
        _periodLabel.Location = new Point(0, 38);
        _periodLabel.AutoSize = true;
        _periodLabel.ForeColor = MutedTextColor;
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
        _classroom.Width = 190;
        _classroom.Margin = new Padding(0, 4, 10, 0);
        _classroom.SelectedIndexChanged += (_, _) => RefreshRows();

        _subject.DropDownStyle = ComboBoxStyle.DropDown;
        _subject.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        _subject.AutoCompleteSource = AutoCompleteSource.ListItems;
        _subject.Width = 240;
        _subject.Margin = new Padding(0, 4, 10, 0);
        _subject.SelectedIndexChanged += (_, _) =>
        {
            if (_subject.SelectedItem is LookupItem selected)
            {
                _lastSelectedSubject = selected;
            }
            RefreshRows();
        };
        _subject.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                CommitSubjectSearch();
            }
        };
        _subject.Leave += (_, _) => CommitSubjectSearch();

        filters.Controls.Add(_classroom);
        filters.Controls.Add(_subject);

        if (IsDailyInput)
        {
            _meetingMonth.Format = DateTimePickerFormat.Custom;
            _meetingMonth.CustomFormat = "MMMM yyyy";
            _meetingMonth.ShowUpDown = true;
            _meetingMonth.Width = 150;
            _meetingMonth.Margin = new Padding(0, 4, 8, 0);
            _meetingMonth.ValueChanged += (_, _) => RefreshRows();
            filters.Controls.Add(_meetingMonth);

            var calendar = new Button
            {
                Text = "Atur tanggal pertemuan",
                Width = 170,
                Height = 32,
                Cursor = Cursors.Hand
            };
            calendar.Click += (_, _) => EditMeetingCalendar();
            filters.Controls.Add(calendar);
        }
        else
        {
            var refresh = new Button
            {
                Text = "Muat ulang",
                Width = 100,
                Height = 32,
                Cursor = Cursors.Hand
            };
            refresh.Click += (_, _) => RefreshRows();
            filters.Controls.Add(refresh);
        }
        layout.Controls.Add(filters, 0, 1);

        ConfigureGrid();
        layout.Controls.Add(_grid, 0, 2);

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = Padding.Empty
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _gridStatus.Text = IsDailyInput
            ? "NH dihitung otomatis dari nilai pertemuan yang sudah diisi."
            : "Nilai harus berada pada rentang 0–100.";
        _gridStatus.Dock = DockStyle.Fill;
        _gridStatus.TextAlign = ContentAlignment.MiddleLeft;
        _gridStatus.ForeColor = MutedTextColor;
        footer.Controls.Add(_gridStatus, 0, 0);
        _setupLink.Text = "Tempatkan siswa di Data Siswa";
        _setupLink.Dock = DockStyle.Fill;
        _setupLink.TextAlign = ContentAlignment.MiddleCenter;
        _setupLink.Visible = false;
        _setupLink.LinkClicked += (_, _) => _setupAction?.Invoke();
        footer.Controls.Add(_setupLink, 1, 0);
        _saveButton.Text = "Simpan nilai";
        _saveButton.Dock = DockStyle.Fill;
        _saveButton.BackColor = Aubergine;
        _saveButton.ForeColor = Color.White;
        _saveButton.FlatStyle = FlatStyle.Flat;
        _saveButton.Cursor = Cursors.Hand;
        _saveButton.FlatAppearance.BorderSize = 0;
        _saveButton.Enabled = false;
        _saveButton.Click += SaveScores;
        footer.Controls.Add(_saveButton, 2, 0);
        layout.Controls.Add(footer, 0, 3);
        Controls.Add(layout);
    }

    private void ConfigureGrid()
    {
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
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            SelectionBackColor = Color.FromArgb(247, 246, 244),
            SelectionForeColor = TextColor
        };
        _grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            Font = new Font("Segoe UI", 9.5F),
            SelectionBackColor = Color.FromArgb(242, 231, 241),
            SelectionForeColor = TextColor,
            Padding = new Padding(6)
        };
        _grid.EnableHeadersVisualStyles = false;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
    }

    private void LoadOptions()
    {
        _periodLabel.Text = _period is null
            ? "Periode aktif belum diatur. Atur tahun ajaran dan semester terlebih dahulu."
            : $"Tahun ajaran {_period.AcademicYear} • Semester {_period.Semester}";
        var classrooms = _academic.GetClassrooms().ToList();
        _classroom.DataSource = classrooms;
        _classroom.DisplayMember = nameof(LookupItem.Name);
        _classroom.ValueMember = nameof(LookupItem.Id);
        var subjects = _academic.GetSubjects().ToList();
        _subject.DataSource = subjects;
        _subject.DisplayMember = nameof(LookupItem.Name);
        _subject.ValueMember = nameof(LookupItem.Id);
        _lastSelectedSubject = _subject.SelectedItem as LookupItem;
        var canEnterGrades = _period is not null;
        _classroom.Enabled = canEnterGrades;
        _subject.Enabled = canEnterGrades;
    }

    private void CommitSubjectSearch()
    {
        if (_subject.DataSource is not IReadOnlyList<LookupItem> subjects || subjects.Count == 0)
        {
            return;
        }

        if (_subject.SelectedItem is LookupItem current)
        {
            _lastSelectedSubject = current;
            return;
        }

        var typed = _subject.Text.Trim();
        if (typed.Length > 0)
        {
            var match = subjects.FirstOrDefault(s => s.Name.Equals(typed, StringComparison.OrdinalIgnoreCase))
                ?? subjects.FirstOrDefault(s => s.Name.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                ?? subjects.FirstOrDefault(s => s.Name.Contains(typed, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
            {
                _subject.SelectedItem = match;
                _lastSelectedSubject = match;
                return;
            }
        }

        if (_lastSelectedSubject is not null && subjects.Contains(_lastSelectedSubject))
        {
            _subject.SelectedItem = _lastSelectedSubject;
        }
        else
        {
            _subject.SelectedIndex = 0;
        }
    }

    private void RefreshRows()
    {
        _grid.Rows.Clear();
        _grid.Columns.Clear();
        AddColumn("FullName", "Nama siswa", 180, true);
        AddColumn("StudentNumber", "Nomor induk", 110, true);
        _saveButton.Enabled = false;
        SetContextMessage("Pilih kelas dan mata pelajaran.");

        if (_period is null)
        {
            SetContextMessage("Periode aktif belum diatur.", "Buka Pengaturan", _openSettings);
            return;
        }

        if (_academic.GetClassrooms().Count == 0 || _academic.GetSubjects().Count == 0)
        {
            SetContextMessage("Daftarkan kelas dan mata pelajaran terlebih dahulu.", "Buka Pengaturan", _openSettings);
            return;
        }

        if (_classroom.SelectedValue is not int classroomId
            || _subject.SelectedValue is not int subjectId)
        {
            return;
        }

        if (IsDailyInput)
        {
            _meetings = _grades.GetLessonMeetings(
                _period.Id,
                classroomId,
                subjectId,
                _meetingMonth.Value.Year,
                _meetingMonth.Value.Month);
            var activeMeetings = _meetings.Where(meeting => meeting.IsTeachingDay).ToList();
            foreach (var meeting in activeMeetings)
            {
                var column = new DataGridViewTextBoxColumn
                {
                    Name = MeetingColumnName(meeting.Id),
                    HeaderText = meeting.MeetingDate.ToString("d MMM", CultureInfo.CurrentCulture),
                    ToolTipText = meeting.MeetingDate.ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture),
                    Width = 90,
                    ReadOnly = false,
                    DefaultCellStyle = new DataGridViewCellStyle { Format = "0.##" }
                };
                _grid.Columns.Add(column);
            }

            AddColumn("DailyAverage", "NH", 85, true, "0.##");
            AddColumn("DailyFormula", "Ket. / rumus rata-rata", 280, true);
            AddColumn("EarlySummative", "Sumatif awal", 110, true, "0.##");
            AddColumn("FinalSummative", "Sumatif akhir", 110, true, "0.##");
            AddColumn("FinalScore", "Nilai akhir", 100, true, "0.##");
            AddColumn("Status", "Ketuntasan", 120, true);

            var dailyRows = _grades.GetDailyRows(_period.Id, classroomId, subjectId, activeMeetings);
            var gradeByStudent = _grades.GetRows(_period.Id, classroomId, subjectId)
                .ToDictionary(grade => grade.StudentId);
            foreach (var dailyRow in dailyRows)
            {
                gradeByStudent.TryGetValue(dailyRow.StudentId, out var grade);
                var values = new List<object>
                {
                    dailyRow.FullName,
                    dailyRow.StudentNumber is null ? DBNull.Value : dailyRow.StudentNumber
                };
                values.AddRange(activeMeetings.Select(meeting =>
                    CellValue(dailyRow.MeetingScores.GetValueOrDefault(meeting.MeetingDate))));
                values.Add(CellValue(dailyRow.Average));
                values.Add(dailyRow.Formula);
                values.Add(CellValue(grade?.EarlySummative));
                values.Add(CellValue(grade?.FinalSummative));
                values.Add(CellValue(grade?.FinalScore));
                values.Add(grade?.Status ?? "Belum lengkap");
                var rowIndex = _grid.Rows.Add(values.ToArray());
                _grid.Rows[rowIndex].Tag = dailyRow.StudentId;
            }

            if (dailyRows.Count == 0)
            {
                SetContextMessage(
                    "Belum ada siswa ditempatkan pada kelas ini untuk periode aktif.",
                    "Tempatkan siswa di Data Siswa",
                    _openStudents);
            }
            else if (activeMeetings.Count == 0)
            {
                SetContextMessage("Belum ada tanggal pertemuan aktif pada bulan ini.");
            }
            else
            {
                _gridStatus.Text = "NH dihitung otomatis dari nilai pertemuan yang sudah diisi.";
                _saveButton.Enabled = true;
            }
        }
        else
        {
            AddColumn("DailyAverage", "NH", 100, true, "0.##");
            AddComponentColumn("EarlySummative", "Sumatif awal", GradeComponent.EarlySummative);
            AddComponentColumn("FinalSummative", "Sumatif akhir", GradeComponent.FinalSummative);
            if (_component == GradeComponent.DailyAverage)
            {
                AddComponentColumn("DailyAverage", "Rata-rata harian", GradeComponent.DailyAverage);
            }
            AddColumn("FinalScore", "Nilai akhir", 110, true, "0.##");
            AddColumn("Status", "Ketuntasan", 130, true);

            foreach (var grade in _grades.GetRows(_period.Id, classroomId, subjectId))
            {
                var rowIndex = _grid.Rows.Add(
                    grade.FullName,
                    grade.StudentNumber is null ? DBNull.Value : grade.StudentNumber,
                    CellValue(grade.DailyAverage),
                    CellValue(grade.EarlySummative),
                    CellValue(grade.FinalSummative),
                    CellValue(grade.FinalScore),
                    grade.Status);
                _grid.Rows[rowIndex].Tag = grade.StudentId;
            }

            if (_grid.Rows.Count == 0)
            {
                SetContextMessage(
                    "Belum ada siswa ditempatkan pada kelas ini untuk periode aktif.",
                    "Tempatkan siswa di Data Siswa",
                    _openStudents);
            }
            else
            {
                _gridStatus.Text = "Nilai harus berada pada rentang 0–100.";
                _saveButton.Enabled = true;
            }
        }
    }

    private void SetContextMessage(string message, string? linkText = null, Action? action = null)
    {
        _gridStatus.Text = message;
        _setupLink.Text = linkText ?? string.Empty;
        _setupLink.Visible = action is not null;
        _setupAction = action;
    }

    private void AddComponentColumn(string name, string title, GradeComponent component)
    {
        AddColumn(
            name,
            title,
            120,
            component != _component,
            "0.##");
    }

    private void AddColumn(string name, string title, int width, bool readOnly, string? format = null)
    {
        var column = new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = title,
            Width = width,
            ReadOnly = readOnly
        };
        if (format is not null)
        {
            column.DefaultCellStyle = new DataGridViewCellStyle { Format = format };
        }
        _grid.Columns.Add(column);
    }

    private void EditMeetingCalendar()
    {
        if (_period is null
            || _classroom.SelectedValue is not int classroomId
            || _subject.SelectedValue is not int subjectId)
        {
            return;
        }

        try
        {
            var meetings = _grades.GetLessonMeetings(
                _period.Id,
                classroomId,
                subjectId,
                _meetingMonth.Value.Year,
                _meetingMonth.Value.Month);
            using var dialog = new MeetingCalendarDialog(
                meetings,
                _meetingMonth.Value.Year,
                _meetingMonth.Value.Month);
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            {
                return;
            }

            _grades.SaveLessonMeetingPlan(
                _period.Id,
                classroomId,
                subjectId,
                _meetingMonth.Value.Year,
                _meetingMonth.Value.Month,
                dialog.SelectedDates);
            RefreshRows();
        }
        catch (SqliteException exception)
        {
            ShowDatabaseError(exception);
        }
    }

    private void SaveScores(object? sender, EventArgs e)
    {
        if (_period is null
            || _classroom.SelectedValue is not int classroomId
            || _subject.SelectedValue is not int subjectId)
        {
            MessageBox.Show(
                FindForm(),
                "Pilih periode aktif, kelas, dan mata pelajaran sebelum menyimpan nilai.",
                "Data belum lengkap",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        _grid.EndEdit();
        try
        {
            if (IsDailyInput)
            {
                if (!SaveDailyScores(classroomId, subjectId))
                {
                    return;
                }
            }
            else if (!SaveSummativeScores(classroomId, subjectId))
            {
                return;
            }

            RefreshRows();
            _onChanged();
            MessageBox.Show(
                FindForm(),
                "Nilai berhasil disimpan.",
                "Tersimpan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (SqliteException exception)
        {
            ShowDatabaseError(exception);
        }
        catch (InvalidOperationException exception)
        {
            MessageBox.Show(
                FindForm(),
                exception.Message,
                "Data pertemuan tidak valid",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private bool SaveDailyScores(int classroomId, int subjectId)
    {
        var activeMeetings = _meetings.Where(meeting => meeting.IsTeachingDay).ToList();
        if (activeMeetings.Count == 0)
        {
            MessageBox.Show(
                FindForm(),
                "Belum ada tanggal pertemuan aktif untuk bulan ini. Atur kalender pertemuan terlebih dahulu.",
                "Tidak ada pertemuan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }

        var scoresByDate = activeMeetings.ToDictionary(
            meeting => meeting.MeetingDate,
            _ => new List<(int StudentId, decimal? Score)>());
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is not int studentId)
            {
                continue;
            }

            foreach (var meeting in activeMeetings)
            {
                if (!TryReadScore(row, MeetingColumnName(meeting.Id), out var score))
                {
                    return false;
                }
                scoresByDate[meeting.MeetingDate].Add((studentId, score));
            }
        }

        _grades.SaveDailyScores(
            _period!.Id,
            classroomId,
            subjectId,
            scoresByDate.ToDictionary(
                entry => entry.Key,
                entry => (IReadOnlyList<(int StudentId, decimal? Score)>)entry.Value));
        return true;
    }

    private bool SaveSummativeScores(int classroomId, int subjectId)
    {
        var scores = new List<(int StudentId, decimal? Score)>();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.Tag is not int studentId)
            {
                continue;
            }

            if (!TryReadScore(row, ComponentColumnName(), out var score))
            {
                return false;
            }
            scores.Add((studentId, score));
        }

        _grades.SaveScores(_period!.Id, classroomId, subjectId, _component, scores);
        return true;
    }

    private bool TryReadScore(DataGridViewRow row, string columnName, out decimal? score)
    {
        var rawValue = row.Cells[columnName].Value?.ToString();
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            score = null;
            return true;
        }

        if (decimal.TryParse(rawValue, NumberStyles.Number, CultureInfo.CurrentCulture, out var parsed)
            && parsed is >= 0 and <= 100)
        {
            score = parsed;
            return true;
        }

        MessageBox.Show(
            FindForm(),
            $"Nilai untuk {row.Cells["FullName"].Value} harus berupa angka 0–100.",
            "Nilai tidak valid",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        _grid.CurrentCell = row.Cells[columnName];
        score = null;
        return false;
    }

    private void ShowDatabaseError(SqliteException exception)
    {
        MessageBox.Show(
            FindForm(),
            $"Operasi nilai gagal: {exception.Message}",
            "Kesalahan penyimpanan",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }

    private string ComponentColumnName() => _component switch
    {
        GradeComponent.DailyAverage => "DailyAverage",
        GradeComponent.EarlySummative => "EarlySummative",
        GradeComponent.FinalSummative => "FinalSummative",
        _ => throw new ArgumentOutOfRangeException()
    };

    private static string MeetingColumnName(int id) => $"Meeting_{id}";

    private static object CellValue(decimal? value) => value is decimal score ? score : DBNull.Value;
}