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
    private static readonly Color TealAction = Color.FromArgb(15, 118, 110);
    private static readonly Color WarmCream = Color.FromArgb(255, 250, 242);
    private static readonly Color CardBorder = Color.FromArgb(224, 216, 206);
    private static readonly Color TextColor = Color.FromArgb(51, 51, 51);
    private static readonly Color MutedTextColor = Color.FromArgb(112, 107, 103);

    private sealed class DailyStudentCalendarState
    {
        public int StudentId { get; init; }
        public string FullName { get; init; } = string.Empty;
        public string Nisn { get; init; } = string.Empty;
        public string ClassroomName { get; init; } = string.Empty;
        public Dictionary<DateOnly, decimal?> ScoresByDate { get; } = [];

        public string DisplayLabel
        {
            get
            {
                string nisnText = string.IsNullOrWhiteSpace(Nisn) ? "-" : Nisn;
                int filled = ScoresByDate.Values.Count(v => v.HasValue);
                string avgText = filled > 0
                    ? $"  •  NH: {ScoresByDate.Values.Where(v => v.HasValue).Average(v => v!.Value):0.#}"
                    : "";
                return $"{FullName}  |  NISN: {nisnText}  |  Kelas {ClassroomName}{avgText}";
            }
        }

        public override string ToString() => DisplayLabel;
    }

    private readonly AcademicRepository _academic;
    private readonly GradeRepository _grades;
    private readonly GradeComponent _component;
    private readonly Action _onChanged;
    private readonly Action _openStudents;
    private readonly Action _openSettings;

    private readonly ComboBox _classroom = new();
    private readonly ComboBox _subject = new();
    private readonly DateTimePicker _meetingMonth = new();

    // Tampilan Tabel Standar (untuk Sumatif Awal & Sumatif Akhir)
    private readonly DataGridView _grid = new();

    // Tampilan Kalender 1 Bulan Penuh (khusus Nilai Harian)
    private readonly TableLayoutPanel _dailyCalendarWorkspace = new();
    private readonly TextBox _txtSearchDailyStudent = new();
    private readonly ListBox _lstDailyStudents = new();
    private readonly Label _lblSelectedStudentHeader = new();
    private readonly Label _lblStudentSummaryStats = new();
    private readonly TableLayoutPanel _calendarGrid = new();
    private readonly Dictionary<DateOnly, TextBox> _calendarInputs = [];
    private readonly List<DailyStudentCalendarState> _allDailyStudents = [];
    private DailyStudentCalendarState? _activeDailyStudent;
    private bool _isBindingCalendar;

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
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));

        var heading = new Panel { Dock = DockStyle.Fill };
        heading.Controls.Add(new Label
        {
            Text = $"Input {_component switch
            {
                GradeComponent.DailyAverage => "Nilai Harian (Kalender Bulanan)",
                GradeComponent.EarlySummative => "Sumatif Awal",
                _ => "Sumatif Akhir"
            }}",
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 16F, FontStyle.Bold)
        });
        heading.Controls.Add(_periodLabel);
        _periodLabel.Location = new Point(0, 36);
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

        filters.Controls.Add(new Label
        {
            Text = "Kelas:",
            AutoSize = true,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = TextColor,
            Padding = new Padding(0, 8, 4, 0)
        });

        _classroom.DropDownStyle = ComboBoxStyle.DropDownList;
        _classroom.Width = 150;
        _classroom.Margin = new Padding(0, 4, 14, 0);
        _classroom.SelectedIndexChanged += (_, _) => RefreshRows();
        filters.Controls.Add(_classroom);

        filters.Controls.Add(new Label
        {
            Text = "Mata Pelajaran:",
            AutoSize = true,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            ForeColor = TextColor,
            Padding = new Padding(0, 8, 4, 0)
        });

        _subject.DropDownStyle = ComboBoxStyle.DropDown;
        _subject.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        _subject.AutoCompleteSource = AutoCompleteSource.ListItems;
        _subject.Width = 230;
        _subject.Margin = new Padding(0, 4, 14, 0);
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
        filters.Controls.Add(_subject);

        if (IsDailyInput)
        {
            filters.Controls.Add(new Label
            {
                Text = "Bulan:",
                AutoSize = true,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Aubergine,
                Padding = new Padding(0, 8, 4, 0)
            });

            _meetingMonth.Format = DateTimePickerFormat.Custom;
            _meetingMonth.CustomFormat = "MMMM yyyy";
            _meetingMonth.ShowUpDown = true;
            _meetingMonth.Width = 165;
            _meetingMonth.Margin = new Padding(0, 4, 10, 0);
            _meetingMonth.ValueChanged += (_, _) => RefreshRows();
            filters.Controls.Add(_meetingMonth);

            var btnPrevMonth = CreateFlatMiniButton("< Bulan Sebelumnya");
            btnPrevMonth.Click += (_, _) => _meetingMonth.Value = _meetingMonth.Value.AddMonths(-1);
            filters.Controls.Add(btnPrevMonth);

            var btnNextMonth = CreateFlatMiniButton("Bulan Berikutnya >");
            btnNextMonth.Click += (_, _) => _meetingMonth.Value = _meetingMonth.Value.AddMonths(1);
            filters.Controls.Add(btnNextMonth);
        }
        else
        {
            var refresh = CreateFlatMiniButton("Muat ulang");
            refresh.Click += (_, _) => RefreshRows();
            filters.Controls.Add(refresh);
        }

        layout.Controls.Add(filters, 0, 1);

        if (IsDailyInput)
        {
            BuildDailyCalendarWorkspace();
            layout.Controls.Add(_dailyCalendarWorkspace, 0, 2);
        }
        else
        {
            ConfigureGrid();
            layout.Controls.Add(_grid, 0, 2);
        }

        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 6, 0, 0)
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        footer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _gridStatus.Text = IsDailyInput
            ? "Pilih siswa di kiri, lalu ketik nilai harian pada kotak tanggal di kalender."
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
        _saveButton.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _saveButton.Cursor = Cursors.Hand;
        _saveButton.FlatAppearance.BorderSize = 0;
        _saveButton.Enabled = false;
        _saveButton.Click += SaveScores;
        footer.Controls.Add(_saveButton, 2, 0);

        layout.Controls.Add(footer, 0, 3);
        Controls.Add(layout);
    }

    // =========================================================================
    // TAMPILAN KALENDER 1 BULAN PENUH UNTUK INPUT NILAI HARIAN
    // =========================================================================
    private void BuildDailyCalendarWorkspace()
    {
        _dailyCalendarWorkspace.Dock = DockStyle.Fill;
        _dailyCalendarWorkspace.ColumnCount = 3;
        _dailyCalendarWorkspace.RowCount = 1;
        _dailyCalendarWorkspace.Margin = Padding.Empty;
        _dailyCalendarWorkspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
        _dailyCalendarWorkspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 14f));
        _dailyCalendarWorkspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));
        _dailyCalendarWorkspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        // --- PANEL KIRI: DAFTAR SISWA KELAS TERPILIH ---
        var leftCard = CreateBorderedCard(WarmCream);
        var leftLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(12)
        };
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var lblLeftTitle = new Label
        {
            Text = "Daftar Siswa Kelas Terpilih",
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            ForeColor = Aubergine,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        };

        _txtSearchDailyStudent.Dock = DockStyle.Top;
        _txtSearchDailyStudent.PlaceholderText = "Cari nama atau NISN siswa...";
        _txtSearchDailyStudent.Margin = new Padding(0, 0, 0, 6);
        _txtSearchDailyStudent.TextChanged += (_, _) => FilterDailyStudentList();

        _lstDailyStudents.Dock = DockStyle.Fill;
        _lstDailyStudents.BorderStyle = BorderStyle.FixedSingle;
        _lstDailyStudents.BackColor = Color.White;
        _lstDailyStudents.Font = new Font("Segoe UI", 9F);
        _lstDailyStudents.ItemHeight = 24;
        _lstDailyStudents.IntegralHeight = false;
        _lstDailyStudents.SelectedIndexChanged += (_, _) =>
        {
            if (_isBindingCalendar)
                return;

            if (_lstDailyStudents.SelectedItem is DailyStudentCalendarState chosen
                && !ReferenceEquals(chosen, _activeDailyStudent))
            {
                CommitActiveStudentCalendarInputsToMemory();
                _activeDailyStudent = chosen;
                BindSelectedStudentToCalendarCells();
            }
        };

        var navRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 6, 0, 0)
        };
        var btnPrevSt = CreateFlatMiniButton("< Siswa Sebelumnya");
        btnPrevSt.Click += (_, _) => NavigateDailyStudent(-1);
        var btnNextSt = CreateFlatMiniButton("Siswa Berikutnya >");
        btnNextSt.Click += (_, _) => NavigateDailyStudent(1);
        navRow.Controls.Add(btnPrevSt);
        navRow.Controls.Add(btnNextSt);

        var btnImportFromStudents = new Button
        {
            Text = "+ Import / Tarik Siswa dari Data Siswa",
            Dock = DockStyle.Top,
            Height = 32,
            BackColor = TealAction,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 6, 0, 0)
        };
        btnImportFromStudents.FlatAppearance.BorderSize = 0;
        btnImportFromStudents.Click += OnImportStudentsFromMasterData;

        leftLayout.Controls.Add(lblLeftTitle, 0, 0);
        leftLayout.Controls.Add(_txtSearchDailyStudent, 0, 1);
        leftLayout.Controls.Add(_lstDailyStudents, 0, 2);
        leftLayout.Controls.Add(navRow, 0, 3);
        leftLayout.Controls.Add(btnImportFromStudents, 0, 4);
        leftCard.Controls.Add(leftLayout);

        // --- PANEL KANAN: KALENDER 1 BULAN PENUH ---
        var rightCard = CreateBorderedCard(Color.White);
        var rightLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(12)
        };
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        _lblSelectedStudentHeader.Text = "Pilih siswa di panel kiri untuk mengisi kalender nilai harian";
        _lblSelectedStudentHeader.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        _lblSelectedStudentHeader.ForeColor = Aubergine;
        _lblSelectedStudentHeader.AutoSize = true;
        _lblSelectedStudentHeader.Margin = new Padding(0, 0, 0, 2);

        _lblStudentSummaryStats.Text = "Isi nilai (0–100) langsung pada kotak tanggal yang diinginkan.";
        _lblStudentSummaryStats.Font = new Font("Segoe UI", 8.8F);
        _lblStudentSummaryStats.ForeColor = MutedTextColor;
        _lblStudentSummaryStats.AutoSize = true;
        _lblStudentSummaryStats.Margin = new Padding(0, 0, 0, 8);

        _calendarGrid.Dock = DockStyle.Fill;
        _calendarGrid.Margin = Padding.Empty;
        _calendarGrid.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;

        rightLayout.Controls.Add(_lblSelectedStudentHeader, 0, 0);
        rightLayout.Controls.Add(_lblStudentSummaryStats, 0, 1);
        rightLayout.Controls.Add(_calendarGrid, 0, 2);
        rightCard.Controls.Add(rightLayout);

        _dailyCalendarWorkspace.Controls.Add(leftCard, 0, 0);
        _dailyCalendarWorkspace.Controls.Add(rightCard, 2, 0);
    }

    private void OnImportStudentsFromMasterData(object? sender, EventArgs e)
    {
        if (_period is null || _classroom.SelectedValue is not int classroomId)
            return;

        string clsName = (_classroom.SelectedItem as LookupItem)?.Name ?? "-";
        int synced = _grades.EnsureClassroomEnrollments(_period.Id, classroomId);
        RefreshRows();

        if (_allDailyStudents.Count > 0)
        {
            MessageBox.Show(
                FindForm(),
                synced > 0
                    ? $"Berhasil menarik {synced} siswa Kelas {clsName} dari Data Siswa!"
                    : $"Daftar siswa Kelas {clsName} sudah sinkron ({_allDailyStudents.Count} siswa).",
                "Sinkronisasi Data Siswa",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        else
        {
            var go = MessageBox.Show(
                FindForm(),
                $"Belum ditemukan siswa yang ditempatkan di Kelas {clsName} pada Data Siswa.\n\nApakah Anda ingin membuka menu Data Siswa untuk menetapkan kelas siswa terlebih dahulu?",
                "Siswa Kelas Belum Ditemukan",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (go == DialogResult.Yes)
                _openStudents();
        }
    }

    private void BuildCalendarMonthCells(int year, int month)
    {
        _calendarGrid.SuspendLayout();
        _calendarGrid.Controls.Clear();
        _calendarGrid.ColumnStyles.Clear();
        _calendarGrid.RowStyles.Clear();
        _calendarInputs.Clear();

        var firstDay = new DateOnly(year, month, 1);
        int daysInMonth = DateTime.DaysInMonth(year, month);
        int startOffset = ((int)firstDay.DayOfWeek + 6) % 7;
        int totalSlots = startOffset + daysInMonth;
        int weekRows = (int)Math.Ceiling(totalSlots / 7.0);

        _calendarGrid.ColumnCount = 7;
        _calendarGrid.RowCount = weekRows + 1;

        for (int c = 0; c < 7; c++)
        {
            _calendarGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 7f));
        }

        _calendarGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
        for (int r = 0; r < weekRows; r++)
        {
            _calendarGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / weekRows));
        }

        string[] dayHeaders = ["Senin", "Selasa", "Rabu", "Kamis", "Jumat", "Sabtu", "Minggu"];
        for (int c = 0; c < 7; c++)
        {
            var hdr = new Label
            {
                Text = dayHeaders[c],
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = c == 6 ? Color.DarkRed : Color.White,
                BackColor = c == 6 ? Color.FromArgb(245, 232, 232) : Aubergine,
                Margin = Padding.Empty
            };
            _calendarGrid.Controls.Add(hdr, c, 0);
        }

        int dayNum = 1;
        for (int r = 0; r < weekRows; r++)
        {
            for (int c = 0; c < 7; c++)
            {
                int slotIndex = r * 7 + c;
                if (slotIndex < startOffset || dayNum > daysInMonth)
                {
                    var emptyCell = new Panel
                    {
                        Dock = DockStyle.Fill,
                        BackColor = Color.FromArgb(248, 247, 245),
                        Margin = Padding.Empty
                    };
                    _calendarGrid.Controls.Add(emptyCell, c, r + 1);
                    continue;
                }

                var date = new DateOnly(year, month, dayNum);
                bool isSunday = date.DayOfWeek == DayOfWeek.Sunday;

                var cellPanel = new Panel
                {
                    Dock = DockStyle.Fill,
                    BackColor = isSunday ? Color.FromArgb(253, 245, 245) : Color.White,
                    Padding = new Padding(6, 4, 6, 4),
                    Margin = Padding.Empty
                };

                var lblDate = new Label
                {
                    Text = $"{dayNum} {date.ToString("MMM", new CultureInfo("id-ID"))}",
                    Dock = DockStyle.Top,
                    Height = 18,
                    Font = new Font("Segoe UI", 8.3F, FontStyle.Bold),
                    ForeColor = isSunday ? Color.IndianRed : MutedTextColor
                };

                var txtScore = new TextBox
                {
                    Dock = DockStyle.Fill,
                    TextAlign = HorizontalAlignment.Center,
                    Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                    BackColor = isSunday ? Color.FromArgb(255, 250, 250) : WarmCream,
                    ForeColor = TextColor,
                    BorderStyle = BorderStyle.FixedSingle,
                    PlaceholderText = "-"
                };

                txtScore.TextChanged += (_, _) =>
                {
                    if (_isBindingCalendar || _activeDailyStudent is null)
                        return;

                    string raw = txtScore.Text.Trim().Replace(',', '.');
                    if (string.IsNullOrEmpty(raw))
                    {
                        _activeDailyStudent.ScoresByDate[date] = null;
                        txtScore.BackColor = isSunday ? Color.FromArgb(255, 250, 250) : WarmCream;
                        UpdateActiveStudentSummaryLabel();
                    }
                    else if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed)
                             && parsed is >= 0 and <= 100)
                    {
                        _activeDailyStudent.ScoresByDate[date] = parsed;
                        txtScore.BackColor = Color.FromArgb(234, 248, 236);
                        UpdateActiveStudentSummaryLabel();
                    }
                    else
                    {
                        txtScore.BackColor = Color.FromArgb(255, 232, 232);
                    }
                };

                cellPanel.Controls.Add(txtScore);
                cellPanel.Controls.Add(lblDate);
                _calendarGrid.Controls.Add(cellPanel, c, r + 1);
                _calendarInputs[date] = txtScore;

                dayNum++;
            }
        }

        _calendarGrid.ResumeLayout();
    }

    private void BindSelectedStudentToCalendarCells()
    {
        _isBindingCalendar = true;
        try
        {
            if (_activeDailyStudent is null)
            {
                _lblSelectedStudentHeader.Text = "Belum ada siswa terpilih";
                _lblStudentSummaryStats.Text = "Pilih siswa dari daftar kelas di panel kiri atau klik tombol Import Siswa.";
                foreach (var kv in _calendarInputs)
                {
                    kv.Value.Text = string.Empty;
                    kv.Value.Enabled = false;
                }
                return;
            }

            string nisnDisplay = string.IsNullOrWhiteSpace(_activeDailyStudent.Nisn) ? "-" : _activeDailyStudent.Nisn;
            _lblSelectedStudentHeader.Text =
                $"{_activeDailyStudent.FullName}   •   NISN: {nisnDisplay}   •   Kelas {_activeDailyStudent.ClassroomName}";

            foreach (var kv in _calendarInputs)
            {
                kv.Value.Enabled = true;
                bool isSunday = kv.Key.DayOfWeek == DayOfWeek.Sunday;
                if (_activeDailyStudent.ScoresByDate.TryGetValue(kv.Key, out decimal? val) && val.HasValue)
                {
                    kv.Value.Text = val.Value.ToString("0.##", CultureInfo.CurrentCulture);
                    kv.Value.BackColor = Color.FromArgb(234, 248, 236);
                }
                else
                {
                    kv.Value.Text = string.Empty;
                    kv.Value.BackColor = isSunday ? Color.FromArgb(255, 250, 250) : WarmCream;
                }
            }

            UpdateActiveStudentSummaryLabel();
        }
        finally
        {
            _isBindingCalendar = false;
        }
    }

    private void UpdateActiveStudentSummaryLabel()
    {
        if (_activeDailyStudent is null)
            return;

        var filledScores = _activeDailyStudent.ScoresByDate.Values
            .Where(v => v.HasValue)
            .Select(v => v!.Value)
            .ToList();

        if (filledScores.Count == 0)
        {
            _lblStudentSummaryStats.Text = $"Bulan {_meetingMonth.Value:MMMM yyyy}: Belum ada nilai harian diisi.";
        }
        else
        {
            decimal avg = filledScores.Average();
            _lblStudentSummaryStats.Text =
                $"Bulan {_meetingMonth.Value:MMMM yyyy}: Terisi {filledScores.Count} hari  •  Rata-rata NH bulan ini = {avg:0.##}";
        }

        // Refresh tampilan teks ListBox tanpa memicu ulang SelectedIndexChanged
        _lstDailyStudents.Invalidate();
    }

    private void CommitActiveStudentCalendarInputsToMemory()
    {
        if (_activeDailyStudent is null)
            return;

        foreach (var kv in _calendarInputs)
        {
            string raw = kv.Value.Text.Trim().Replace(',', '.');
            if (string.IsNullOrEmpty(raw))
            {
                _activeDailyStudent.ScoresByDate[kv.Key] = null;
            }
            else if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed)
                     && parsed is >= 0 and <= 100)
            {
                _activeDailyStudent.ScoresByDate[kv.Key] = parsed;
            }
        }
    }

    private void FilterDailyStudentList(int? preferredStudentId = null)
    {
        string q = _txtSearchDailyStudent.Text.Trim();
        var filtered = string.IsNullOrWhiteSpace(q)
            ? _allDailyStudents
            : _allDailyStudents
                .Where(s => s.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                            s.Nisn.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToList();

        _isBindingCalendar = true;
        try
        {
            _lstDailyStudents.BeginUpdate();
            _lstDailyStudents.Items.Clear();
            foreach (var item in filtered)
            {
                _lstDailyStudents.Items.Add(item);
            }
            _lstDailyStudents.EndUpdate();

            if (_lstDailyStudents.Items.Count > 0)
            {
                int targetIdx = 0;
                if (preferredStudentId.HasValue)
                {
                    for (int i = 0; i < _lstDailyStudents.Items.Count; i++)
                    {
                        if (_lstDailyStudents.Items[i] is DailyStudentCalendarState st && st.StudentId == preferredStudentId.Value)
                        {
                            targetIdx = i;
                            break;
                        }
                    }
                }
                _lstDailyStudents.SelectedIndex = targetIdx;
                _activeDailyStudent = _lstDailyStudents.SelectedItem as DailyStudentCalendarState;
            }
            else
            {
                _activeDailyStudent = null;
            }
        }
        finally
        {
            _isBindingCalendar = false;
        }

        BindSelectedStudentToCalendarCells();
    }

    private void NavigateDailyStudent(int delta)
    {
        if (_lstDailyStudents.Items.Count == 0)
            return;

        CommitActiveStudentCalendarInputsToMemory();
        int next = Math.Clamp(_lstDailyStudents.SelectedIndex + delta, 0, _lstDailyStudents.Items.Count - 1);
        _lstDailyStudents.SelectedIndex = next;
    }

    // =========================================================================
    // TABEL STANDAR UNTUK SUMATIF AWAL & SUMATIF AKHIR
    // =========================================================================
    private void ConfigureGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.AutoGenerateColumns = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.BackgroundColor = Color.White;
        _grid.BorderStyle = BorderStyle.FixedSingle;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _grid.ColumnHeadersHeight = 44;
        _grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(247, 246, 244),
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            SelectionBackColor = Color.FromArgb(247, 246, 244),
            SelectionForeColor = TextColor,
            WrapMode = DataGridViewTriState.False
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

        string selectedClassName = (_classroom.SelectedItem as LookupItem)?.Name ?? "-";

        if (IsDailyInput)
        {
            int year = _meetingMonth.Value.Year;
            int month = _meetingMonth.Value.Month;

            _meetings = _grades.GetLessonMeetings(_period.Id, classroomId, subjectId, year, month);
            BuildCalendarMonthCells(year, month);

            int? keepStudentId = _activeDailyStudent?.StudentId;
            var dailyRows = _grades.GetDailyRows(_period.Id, classroomId, subjectId, _meetings);

            _allDailyStudents.Clear();
            foreach (var r in dailyRows)
            {
                var st = new DailyStudentCalendarState
                {
                    StudentId = r.StudentId,
                    FullName = r.FullName,
                    Nisn = r.StudentNumber ?? string.Empty,
                    ClassroomName = selectedClassName
                };
                foreach (var kv in r.MeetingScores)
                {
                    st.ScoresByDate[kv.Key] = kv.Value;
                }
                _allDailyStudents.Add(st);
            }

            FilterDailyStudentList(keepStudentId);

            if (_allDailyStudents.Count == 0)
            {
                SetContextMessage(
                    $"Belum ada siswa di Kelas {selectedClassName}. Klik 'Import / Tarik Siswa' atau atur kelas di Data Siswa.",
                    "Buka Data Siswa",
                    _openStudents);
            }
            else
            {
                SetContextMessage($"Menampilkan kalender {_meetingMonth.Value:MMMM yyyy} untuk {_allDailyStudents.Count} siswa Kelas {selectedClassName}.");
                _saveButton.Enabled = true;
            }
        }
        else
        {
            _grid.Rows.Clear();
            _grid.Columns.Clear();
            AddColumn("FullName", "Nama siswa", fillWeight: 28f, minimumWidth: 210, readOnly: true);
            AddColumn("StudentNumber", "NISN", fillWeight: 14f, minimumWidth: 115, readOnly: true);
            AddColumn("DailyAverage", "NH", fillWeight: 9f, minimumWidth: 75, readOnly: true, format: "0.##", alignCenter: true);
            AddComponentColumn("EarlySummative", "Sumatif awal", GradeComponent.EarlySummative, fillWeight: 13f, minimumWidth: 115);
            AddComponentColumn("FinalSummative", "Sumatif akhir", GradeComponent.FinalSummative, fillWeight: 13f, minimumWidth: 115);
            AddColumn("FinalScore", "Nilai akhir", fillWeight: 11f, minimumWidth: 95, readOnly: true, format: "0.##", alignCenter: true);
            AddColumn("Status", "Ketuntasan", fillWeight: 12f, minimumWidth: 110, readOnly: true, alignCenter: true);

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
                    $"Belum ada siswa ditempatkan pada Kelas {selectedClassName} untuk periode aktif.",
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

    private void AddComponentColumn(
        string name,
        string title,
        GradeComponent component,
        float fillWeight,
        int minimumWidth)
    {
        AddColumn(
            name,
            title,
            fillWeight,
            minimumWidth,
            component != _component,
            "0.##",
            alignCenter: true);
    }

    private void AddColumn(
        string name,
        string title,
        float fillWeight,
        int minimumWidth,
        bool readOnly,
        string? format = null,
        bool alignCenter = false)
    {
        var column = new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = title,
            FillWeight = fillWeight,
            MinimumWidth = minimumWidth,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            ReadOnly = readOnly
        };

        if (alignCenter)
        {
            column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }

        if (format is not null)
        {
            column.DefaultCellStyle.Format = format;
        }

        _grid.Columns.Add(column);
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

        try
        {
            if (IsDailyInput)
            {
                if (!SaveDailyCalendarScores(classroomId, subjectId))
                {
                    return;
                }
            }
            else
            {
                _grid.EndEdit();
                if (!SaveSummativeScores(classroomId, subjectId))
                {
                    return;
                }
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
                "Data tidak valid",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private bool SaveDailyCalendarScores(int classroomId, int subjectId)
    {
        if (_allDailyStudents.Count == 0)
            return false;

        foreach (var kv in _calendarInputs)
        {
            string raw = kv.Value.Text.Trim().Replace(',', '.');
            if (string.IsNullOrEmpty(raw))
                continue;

            if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed)
                || parsed is < 0 or > 100)
            {
                MessageBox.Show(
                    FindForm(),
                    $"Nilai pada tanggal {kv.Key:dd MMM yyyy} harus berupa angka 0–100.",
                    "Nilai tidak valid",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                kv.Value.Focus();
                return false;
            }
        }

        CommitActiveStudentCalendarInputsToMemory();

        var allDates = _calendarInputs.Keys.ToList();
        var scoresByDate = allDates.ToDictionary(
            date => date,
            _ => new List<(int StudentId, decimal? Score)>());

        foreach (var st in _allDailyStudents)
        {
            foreach (var date in allDates)
            {
                st.ScoresByDate.TryGetValue(date, out decimal? sc);
                scoresByDate[date].Add((st.StudentId, sc));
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

    private static Button CreateFlatMiniButton(string text)
    {
        var btn = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 30,
            Padding = new Padding(8, 0, 8, 0),
            BackColor = Color.FromArgb(247, 246, 244),
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 8.5F),
            Margin = new Padding(0, 3, 6, 0)
        };
        btn.FlatAppearance.BorderColor = CardBorder;
        return btn;
    }

    private static Panel CreateBorderedCard(Color bg)
    {
        var p = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = bg
        };
        p.Paint += (_, e) =>
        {
            using var pen = new Pen(CardBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
        };
        return p;
    }

    private static object CellValue(decimal? value) => value is decimal score ? score : DBNull.Value;
}