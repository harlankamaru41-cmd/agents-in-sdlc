using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Controls;

public sealed class SettingsControl : UserControl
{
    private readonly AcademicRepository _academic;
    private readonly Action _onChanged;
    private readonly TextBox _schoolName = new();
    private readonly TextBox _address = new();
    private readonly TextBox _teacherName = new();
    private readonly TextBox _teacherNip = new();
    private readonly TextBox _principalName = new();
    private readonly TextBox _principalNip = new();
    private readonly TextBox _academicYear = new();
    private readonly ComboBox _semester = new();
    private readonly TextBox _dailyWeight = new();
    private readonly TextBox _earlyWeight = new();
    private readonly TextBox _finalWeight = new();
    private readonly TextBox _passingScore = new();
    private readonly TextBox _classroomSearch = new();
    private readonly TextBox _subjectSearch = new();
    private readonly ListBox _classrooms = new();
    private readonly ListBox _subjects = new();

    public SettingsControl(AcademicRepository academic, Action onChanged)
    {
        _academic = academic;
        _onChanged = onChanged;
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Padding = new Padding(18);
        BuildLayout();
        LoadConfiguration();
        RefreshLookups();
    }

    private void BuildLayout()
    {
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var profileTab = new TabPage("Profil & Periode") { BackColor = Color.White, Padding = new Padding(14) };
        var listsTab = new TabPage("Kelas & Mata Pelajaran") { BackColor = Color.White, Padding = new Padding(14) };
        profileTab.Controls.Add(CreateProfilePage());
        listsTab.Controls.Add(CreateLookupPage());
        tabs.TabPages.Add(profileTab);
        tabs.TabPages.Add(listsTab);
        Controls.Add(tabs);
    }

    private Control CreateProfilePage()
    {
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var layout = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 4,
            RowCount = 7,
            Dock = DockStyle.Top,
            Padding = new Padding(0, 0, 10, 0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        for (var row = 0; row < 5; row++)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        }
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));

        AddField(layout, "Nama sekolah", _schoolName, 0, 0, 3);
        AddField(layout, "Alamat", _address, 1, 0, 3);
        _address.Multiline = true;
        _address.Height = 48;
        AddField(layout, "Guru mapel", _teacherName, 2, 0);
        AddField(layout, "NIP guru", _teacherNip, 2, 2);
        AddField(layout, "Kepala sekolah", _principalName, 3, 0);
        AddField(layout, "NIP kepala sekolah", _principalNip, 3, 2);
        AddField(layout, "Tahun ajaran", _academicYear, 4, 0);
        _semester.DropDownStyle = ComboBoxStyle.DropDownList;
        _semester.Items.AddRange(["Ganjil", "Genap"]);
        AddField(layout, "Semester aktif", _semester, 4, 2);

        var weights = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            Margin = new Padding(0, 4, 0, 0)
        };
        for (var column = 0; column < 4; column++)
        {
            weights.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        }
        AddCompactField(weights, "Bobot harian (%)", _dailyWeight, 0);
        AddCompactField(weights, "Bobot sumatif awal (%)", _earlyWeight, 1);
        AddCompactField(weights, "Bobot sumatif akhir (%)", _finalWeight, 2);
        AddCompactField(weights, "Batas ketuntasan", _passingScore, 3);
        _dailyWeight.PlaceholderText = "Contoh: 40";
        _earlyWeight.PlaceholderText = "Contoh: 20";
        _finalWeight.PlaceholderText = "Contoh: 40";
        _passingScore.PlaceholderText = "Contoh: 75";
        layout.Controls.Add(weights, 0, 5);
        layout.SetColumnSpan(weights, 4);

        var note = new Label
        {
            Text = "Bobot wajib berjumlah 100%. Angka contoh bukan nilai baku; sesuaikan dengan kebijakan sekolah. Perubahan periode aktif tidak menghapus data periode sebelumnya.",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(112, 107, 103),
            TextAlign = ContentAlignment.MiddleLeft,
            MaximumSize = new Size(800, 0)
        };
        layout.Controls.Add(note, 0, 6);
        layout.SetColumnSpan(note, 3);
        var save = new Button
        {
            Text = "Simpan pengaturan",
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(119, 33, 111),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(8, 8, 0, 8)
        };
        save.FlatAppearance.BorderSize = 0;
        save.Click += SaveConfiguration;
        layout.Controls.Add(save, 3, 6);
        scroll.Controls.Add(layout);
        return scroll;
    }

    private Control CreateLookupPage()
    {
        var split = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(4)
        };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.Controls.Add(
            CreateLookupManager(
                "Kelas",
                "Contoh: Kelas 1, VII-A, X IPA 1",
                _classroomSearch,
                _classrooms,
                _academic.AddClassroom,
                () => EditSelectedLookup(_classrooms, "Kelas", _academic.UpdateClassroom),
                () => DeleteSelectedLookup(_classrooms, "Kelas", _academic.DeleteClassroom, _academic.SetClassroomActive)),
            0,
            0);
        split.Controls.Add(
            CreateLookupManager(
                "Mata pelajaran",
                "Contoh: Penjas, Mulok, Kokurikuler",
                _subjectSearch,
                _subjects,
                _academic.AddSubject,
                () => EditSelectedLookup(_subjects, "Mata pelajaran", _academic.UpdateSubject),
                () => DeleteSelectedLookup(_subjects, "Mata pelajaran", _academic.DeleteSubject, _academic.SetSubjectActive)),
            1,
            0);
        return split;
    }

    private Control CreateLookupManager(
        string title,
        string inputPlaceholder,
        TextBox searchBox,
        ListBox list,
        Action<string> addItem,
        Action editSelected,
        Action deleteSelected)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(8)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));

        panel.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 51, 51)
        }, 0, 0);

        searchBox.Dock = DockStyle.Fill;
        searchBox.PlaceholderText = $"Cari {title.ToLowerInvariant()}...";
        searchBox.TextChanged += (_, _) => RefreshLookups();
        panel.Controls.Add(searchBox, 0, 1);

        list.Dock = DockStyle.Fill;
        list.MouseDoubleClick += (_, e) =>
        {
            if (list.IndexFromPoint(e.Location) != ListBox.NoMatches)
            {
                editSelected();
            }
        };
        list.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right)
            {
                var index = list.IndexFromPoint(e.Location);
                if (index != ListBox.NoMatches)
                {
                    list.SelectedIndex = index;
                }
            }
        };
        list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.F2)
            {
                e.SuppressKeyPress = true;
                editSelected();
            }
            else if (e.KeyCode == Keys.Delete)
            {
                e.SuppressKeyPress = true;
                deleteSelected();
            }
        };

        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.Add("Ubah Nama", null, (_, _) => editSelected());
        contextMenu.Items.Add("Hapus", null, (_, _) => deleteSelected());
        list.ContextMenuStrip = contextMenu;

        panel.Controls.Add(list, 0, 2);

        var addRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(0, 6, 0, 0),
            Margin = Padding.Empty
        };
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        addRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));

        var input = new TextBox
        {
            Dock = DockStyle.Fill,
            PlaceholderText = inputPlaceholder
        };
        var add = new Button
        {
            Text = "Tambah",
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 0, 0, 2),
            BackColor = Color.FromArgb(119, 33, 111),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        add.FlatAppearance.BorderSize = 0;

        void SubmitNewItem()
        {
            try
            {
                addItem(input.Text);
                input.Clear();
                searchBox.Clear();
                RefreshLookups();
                _onChanged();
            }
            catch (SqliteException exception) when (exception.SqliteErrorCode == 19)
            {
                MessageBox.Show(
                    FindForm(),
                    $"{title} tersebut sudah terdaftar.",
                    "Data duplikat",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch (InvalidOperationException exception)
            {
                MessageBox.Show(
                    FindForm(),
                    exception.Message,
                    "Data duplikat",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch (ArgumentException exception)
            {
                MessageBox.Show(FindForm(), exception.Message, "Data belum lengkap", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        add.Click += (_, _) => SubmitNewItem();
        input.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SubmitNewItem();
            }
        };

        addRow.Controls.Add(input, 0, 0);
        addRow.Controls.Add(add, 1, 0);
        panel.Controls.Add(addRow, 0, 3);

        var actionRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(0, 6, 0, 0),
            Margin = Padding.Empty
        };
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        actionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        var editButton = new Button
        {
            Text = "Ubah Nama",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 4, 0),
            BackColor = Color.FromArgb(240, 240, 240),
            ForeColor = Color.FromArgb(51, 51, 51),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        editButton.FlatAppearance.BorderColor = Color.FromArgb(190, 190, 190);
        editButton.Click += (_, _) => editSelected();

        var deleteButton = new Button
        {
            Text = "Hapus",
            Dock = DockStyle.Fill,
            Margin = new Padding(4, 0, 0, 0),
            BackColor = Color.FromArgb(253, 237, 237),
            ForeColor = Color.FromArgb(168, 36, 36),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        deleteButton.FlatAppearance.BorderColor = Color.FromArgb(230, 180, 180);
        deleteButton.Click += (_, _) => deleteSelected();

        actionRow.Controls.Add(editButton, 0, 0);
        actionRow.Controls.Add(deleteButton, 1, 0);
        panel.Controls.Add(actionRow, 0, 4);

        return panel;
    }

    private void EditSelectedLookup(ListBox list, string label, Action<int, string> updateAction)
    {
        if (list.SelectedItem is not LookupItem selected)
        {
            MessageBox.Show(
                FindForm(),
                $"Klik salah satu {label.ToLowerInvariant()} pada daftar terlebih dahulu.",
                "Belum ada pilihan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        var updatedName = PromptRenameLookup(label, selected.Name);
        if (updatedName is null)
        {
            return;
        }

        try
        {
            updateAction(selected.Id, updatedName);
            RefreshLookups();
            _onChanged();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            MessageBox.Show(FindForm(), exception.Message, "Gagal mengubah", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void DeleteSelectedLookup(
        ListBox list,
        string label,
        Func<int, bool> deleteAction,
        Action<int, bool> setActiveAction)
    {
        if (list.SelectedItem is not LookupItem selected)
        {
            MessageBox.Show(
                FindForm(),
                $"Klik salah satu {label.ToLowerInvariant()} pada daftar terlebih dahulu.",
                "Belum ada pilihan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        var confirm = MessageBox.Show(
            FindForm(),
            $"Hapus {label.ToLowerInvariant()} '{selected.Name}'?",
            "Konfirmasi hapus",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
        {
            return;
        }

        if (deleteAction(selected.Id))
        {
            RefreshLookups();
            _onChanged();
            return;
        }

        var hideConfirm = MessageBox.Show(
            FindForm(),
            $"{label} '{selected.Name}' sudah memiliki data siswa, nilai, atau pertemuan sehingga tidak dapat dihapus permanen.\r\n\r\nApakah Anda ingin menonaktifkannya (menyembunyikannya dari daftar pilihan)?",
            $"{label} sedang digunakan",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (hideConfirm == DialogResult.Yes)
        {
            setActiveAction(selected.Id, false);
            RefreshLookups();
            _onChanged();
        }
    }

    private string? PromptRenameLookup(string label, string currentName)
    {
        using var dialog = new Form
        {
            Text = $"Ubah Nama {label}",
            Width = 380,
            Height = 175,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            BackColor = Color.White
        };

        var caption = new Label
        {
            Text = $"Nama {label.ToLowerInvariant()} baru:",
            Left = 16,
            Top = 16,
            Width = 330
        };
        var input = new TextBox
        {
            Text = currentName,
            Left = 16,
            Top = 42,
            Width = 330
        };
        input.SelectAll();

        var saveButton = new Button
        {
            Text = "Simpan",
            DialogResult = DialogResult.OK,
            Left = 176,
            Top = 84,
            Width = 80,
            Height = 30,
            BackColor = Color.FromArgb(119, 33, 111),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        saveButton.FlatAppearance.BorderSize = 0;

        var cancelButton = new Button
        {
            Text = "Batal",
            DialogResult = DialogResult.Cancel,
            Left = 266,
            Top = 84,
            Width = 80,
            Height = 30
        };

        dialog.Controls.AddRange([caption, input, saveButton, cancelButton]);
        dialog.AcceptButton = saveButton;
        dialog.CancelButton = cancelButton;

        return dialog.ShowDialog(FindForm()) == DialogResult.OK ? input.Text : null;
    }

    private static void AddField(
        TableLayoutPanel layout,
        string label,
        Control input,
        int row,
        int labelColumn,
        int columnSpan = 1)
    {
        layout.Controls.Add(new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, labelColumn, row);
        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(3, 12, 12, 8);
        layout.Controls.Add(input, labelColumn + 1, row);
        layout.SetColumnSpan(input, columnSpan);
    }

    private static void AddCompactField(TableLayoutPanel layout, string label, TextBox input, int column)
    {
        var group = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(4)
        };
        group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        group.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        group.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        group.Controls.Add(new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        input.Dock = DockStyle.Fill;
        group.Controls.Add(input, 0, 1);
        layout.Controls.Add(group, column, 0);
    }

    private void LoadConfiguration()
    {
        var profile = _academic.GetSchoolProfile();
        _schoolName.Text = profile.SchoolName;
        _address.Text = profile.Address;
        _teacherName.Text = profile.TeacherName;
        _teacherNip.Text = profile.TeacherNip;
        _principalName.Text = profile.PrincipalName;
        _principalNip.Text = profile.PrincipalNip;

        var activePeriod = _academic.GetActivePeriod();
        if (activePeriod is null)
        {
            _semester.SelectedItem = "Ganjil";
            return;
        }

        _academicYear.Text = activePeriod.AcademicYear;
        _semester.SelectedItem = activePeriod.Semester;
        var grading = _academic.GetGradingSettings(activePeriod.Id);
        if (grading is null)
        {
            return;
        }

        _dailyWeight.Text = grading.DailyWeight.ToString(CultureInfo.CurrentCulture);
        _earlyWeight.Text = grading.EarlySummativeWeight.ToString(CultureInfo.CurrentCulture);
        _finalWeight.Text = grading.FinalSummativeWeight.ToString(CultureInfo.CurrentCulture);
        _passingScore.Text = grading.PassingScore.ToString(CultureInfo.CurrentCulture);
    }

    private void SaveConfiguration(object? sender, EventArgs e)
    {
        if (!TryReadDecimal(_dailyWeight, "Bobot harian", out var daily)
            || !TryReadDecimal(_earlyWeight, "Bobot sumatif awal", out var early)
            || !TryReadDecimal(_finalWeight, "Bobot sumatif akhir", out var final)
            || !TryReadDecimal(_passingScore, "Batas ketuntasan", out var passing))
        {
            return;
        }

        if (daily < 0 || early < 0 || final < 0 || passing is < 0 or > 100)
        {
            ShowValidationError("Bobot tidak boleh negatif dan batas ketuntasan harus berada pada rentang 0–100.");
            return;
        }
        if (daily + early + final != 100)
        {
            ShowValidationError("Jumlah bobot harian, sumatif awal, dan sumatif akhir harus tepat 100%.");
            return;
        }
        if (_semester.SelectedItem is not string semester)
        {
            ShowValidationError("Pilih semester aktif.");
            return;
        }
        if (string.IsNullOrWhiteSpace(_academicYear.Text))
        {
            ShowValidationError("Tahun ajaran wajib diisi.");
            _academicYear.Focus();
            return;
        }

        try
        {
            _academic.SaveConfiguration(
                new SchoolProfile(
                    _schoolName.Text,
                    _address.Text,
                    _teacherName.Text,
                    _teacherNip.Text,
                    _principalName.Text,
                    _principalNip.Text),
                _academicYear.Text,
                semester,
                new GradingSettings(daily, early, final, passing));
            _onChanged();
            MessageBox.Show(
                FindForm(),
                "Profil, periode aktif, dan aturan penilaian berhasil disimpan.",
                "Pengaturan tersimpan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (SqliteException exception)
        {
            MessageBox.Show(
                FindForm(),
                $"Pengaturan gagal disimpan: {exception.Message}",
                "Kesalahan penyimpanan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private bool TryReadDecimal(TextBox input, string label, out decimal value)
    {
        if (decimal.TryParse(input.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out value))
        {
            return true;
        }

        ShowValidationError($"Masukkan angka yang valid untuk {label}.");
        input.Focus();
        return false;
    }

    private void ShowValidationError(string message)
    {
        MessageBox.Show(FindForm(), message, "Periksa pengaturan", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void RefreshLookups()
    {
        _classrooms.DataSource = _academic.SearchClassrooms(_classroomSearch.Text).ToList();
        _classrooms.DisplayMember = nameof(LookupItem.Name);

        _subjects.DataSource = _academic.SearchSubjects(_subjectSearch.Text).ToList();
        _subjects.DisplayMember = nameof(LookupItem.Name);
    }
}