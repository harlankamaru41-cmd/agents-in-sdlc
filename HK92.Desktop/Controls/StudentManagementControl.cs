using System.Drawing;
using System.Windows.Forms;
using HK92.Desktop.Data;
using HK92.Desktop.Models;
using Microsoft.Data.Sqlite;

namespace HK92.Desktop.Controls;

public sealed class StudentManagementControl : UserControl
{
    private static readonly Color Aubergine = Color.FromArgb(119, 33, 111);
    private static readonly Color DangerRed = Color.FromArgb(192, 57, 43);
    private static readonly Color SecondaryButtonBg = Color.FromArgb(247, 246, 244);
    private static readonly Color SecondaryButtonBorder = Color.FromArgb(214, 210, 206);
    private static readonly Color TextColor = Color.FromArgb(51, 51, 51);
    private static readonly Color MutedTextColor = Color.FromArgb(112, 107, 103);

    private readonly StudentRepository _repository;
    private readonly AcademicRepository _academic;
    private readonly Action _onChanged;
    private readonly TextBox _searchBox = new();
    private readonly CheckBox _showArchived = new();
    private readonly DataGridView _grid = new();

    public StudentManagementControl(
        StudentRepository repository,
        AcademicRepository academic,
        Action onChanged)
    {
        _repository = repository;
        _academic = academic;
        _onChanged = onChanged;
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        Padding = new Padding(22);
        BuildLayout();
        RefreshStudents();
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
            Text = "Data Siswa",
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = TextColor,
            Font = new Font("Segoe UI", 16F, FontStyle.Bold)
        });
        heading.Controls.Add(new Label
        {
            Text = "Kelola identitas siswa. Anda dapat mengubah, mengarsipkan, atau menghapus data siswa yang ganda/tidak sesuai.",
            Location = new Point(0, 37),
            AutoSize = true,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 9F)
        });
        layout.Controls.Add(heading, 0, 0);

        var toolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = Padding.Empty,
            Margin = Padding.Empty
        };
        _searchBox.Width = 220;
        _searchBox.Height = 34;
        _searchBox.PlaceholderText = "Cari nama, nomor induk, atau NISN";
        _searchBox.TextChanged += (_, _) => RefreshStudents();
        toolbar.Controls.Add(_searchBox);

        _showArchived.Text = "Tampilkan siswa arsip";
        _showArchived.AutoSize = true;
        _showArchived.Margin = new Padding(10, 8, 10, 0);
        _showArchived.CheckedChanged += (_, _) => RefreshStudents();
        toolbar.Controls.Add(_showArchived);

        var addButton = new Button
        {
            Text = "+ Tambah siswa",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(140, 34),
            Padding = new Padding(12, 0, 12, 0),
            BackColor = Aubergine,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(6, 0, 0, 0)
        };
        addButton.FlatAppearance.BorderSize = 0;
        addButton.Click += (_, _) => OpenStudentDialog(null);
        toolbar.Controls.Add(addButton);

        var importButton = CreateSecondaryButton("Impor file", 96);
        importButton.Click += ImportButtonClick;
        toolbar.Controls.Add(importButton);

        var exportButton = CreateSecondaryButton("Ekspor", 86);
        exportButton.Click += ExportButtonClick;
        toolbar.Controls.Add(exportButton);

        var cleanupButton = new Button
        {
            Text = "Bersihkan Data Kacau",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new Size(155, 34),
            Padding = new Padding(10, 0, 10, 0),
            BackColor = Color.FromArgb(253, 236, 234),
            ForeColor = DangerRed,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Margin = new Padding(8, 0, 0, 0)
        };
        cleanupButton.FlatAppearance.BorderColor = Color.FromArgb(230, 176, 170);
        cleanupButton.FlatAppearance.BorderSize = 1;
        cleanupButton.Click += CleanupCorruptedClick;
        toolbar.Controls.Add(cleanupButton);

        layout.Controls.Add(toolbar, 0, 1);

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
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "FullName",
            HeaderText = "Nama siswa",
            DataPropertyName = nameof(Student.FullName),
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
            FillWeight = 42
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "StudentNumber",
            HeaderText = "Nomor induk",
            DataPropertyName = nameof(Student.StudentNumber),
            Width = 110
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Nisn",
            HeaderText = "NISN",
            DataPropertyName = nameof(Student.Nisn),
            Width = 115
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "ClassroomName",
            HeaderText = "Kelas aktif",
            DataPropertyName = nameof(Student.ClassroomName),
            Width = 95
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Status",
            HeaderText = "Status",
            DataPropertyName = nameof(Student.IsActive),
            Width = 80
        });
        _grid.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "Edit",
            HeaderText = "",
            Text = "Ubah",
            UseColumnTextForButtonValue = true,
            Width = 62
        });
        _grid.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "Archive",
            HeaderText = "",
            Width = 92
        });
        _grid.Columns.Add(new DataGridViewButtonColumn
        {
            Name = "Delete",
            HeaderText = "",
            Text = "Hapus",
            UseColumnTextForButtonValue = true,
            Width = 68,
            DefaultCellStyle = new DataGridViewCellStyle
            {
                ForeColor = DangerRed,
                SelectionForeColor = DangerRed,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            }
        });

        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0 && _grid.Columns[e.ColumnIndex].Name == "Status"
                && _grid.Rows[e.RowIndex].DataBoundItem is Student student)
            {
                e.Value = student.IsActive ? "Aktif" : "Diarsipkan";
                e.FormattingApplied = true;
            }
            else if (e.RowIndex >= 0 && _grid.Columns[e.ColumnIndex].Name == "Archive"
                && _grid.Rows[e.RowIndex].DataBoundItem is Student stArchive)
            {
                e.Value = stArchive.IsActive ? "Arsipkan" : "Aktifkan";
                e.FormattingApplied = true;
            }
        };

        _grid.CellContentClick += GridCellContentClick;
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _grid.Rows[e.RowIndex].DataBoundItem is Student student)
            {
                OpenStudentDialog(student);
            }
        };

        GridStyleHelper.ApplyStandardStyle(_grid);
        layout.Controls.Add(_grid, 0, 2);
        Controls.Add(layout);
    }

    private static Button CreateSecondaryButton(string text, int width)
    {
        var button = new Button
        {
            Text = text,
            Width = width,
            Height = 34,
            BackColor = SecondaryButtonBg,
            ForeColor = TextColor,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Margin = new Padding(8, 0, 0, 0)
        };
        button.FlatAppearance.BorderColor = SecondaryButtonBorder;
        button.FlatAppearance.BorderSize = 1;
        return button;
    }

    private void ImportButtonClick(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Pilih File Data Siswa",
            Filter = "Semua File Didukung|*.xlsx;*.docx;*.pdf|Excel (*.xlsx)|*.xlsx|Word (*.docx)|*.docx|PDF (*.pdf)|*.pdf"
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var activePeriodId = _academic.GetActivePeriod()?.Id;
            var importedStudents = StudentFileService.ImportFromFile(dialog.FileName, _academic);

            if (importedStudents.Count == 0)
            {
                MessageBox.Show(
                    FindForm(),
                    "Tidak ada data siswa yang terbaca dari file tersebut. Pastikan urutan kolom adalah: Nama Siswa | Nomor Induk | NISN | Kelas.",
                    "Data kosong",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            int savedCount = 0;
            int skippedDuplicates = 0;

            foreach (var student in importedStudents)
            {
                try
                {
                    _repository.Save(student, activePeriodId);
                    savedCount++;
                }
                catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
                {
                    skippedDuplicates++;
                }
            }

            RefreshStudents();
            _onChanged();

            var summary = skippedDuplicates > 0
                ? $"Berhasil mengimpor {savedCount} siswa.\n{skippedDuplicates} data dilewati karena Nomor Induk atau NISN sudah terdaftar."
                : $"Berhasil mengimpor {savedCount} data siswa.";

            if (activePeriodId is null && importedStudents.Any(s => s.ClassroomId is not null))
            {
                summary += "\n\nCatatan: Periode akademik aktif belum diatur di menu Pengaturan, sehingga penempatan kelas belum tersimpan.";
            }

            MessageBox.Show(
                FindForm(),
                summary,
                "Impor selesai",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (SqliteException ex)
        {
            ShowDatabaseError(ex);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                FindForm(),
                $"Gagal membaca file:\n{ex.Message}",
                "Kesalahan impor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void ExportButtonClick(object? sender, EventArgs e)
    {
        var students = _repository.GetAll(
            _searchBox.Text,
            _showArchived.Checked,
            _academic.GetActivePeriod()?.Id).ToList();

        using var dialog = new SaveFileDialog
        {
            Title = "Simpan Data Siswa",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx|Dokumen PDF (*.pdf)|*.pdf",
            FileName = $"Data-Siswa-{DateTime.Now:yyyyMMdd}"
        };

        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            if (Path.GetExtension(dialog.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                StudentFileService.ExportToPdf(dialog.FileName, students);
            }
            else
            {
                StudentFileService.ExportToExcel(dialog.FileName, students, _academic.GetClassrooms());
            }

            var message = students.Count == 0
                ? "Template Excel data siswa (Kelas 1 - Kelas 6) berhasil dibuat."
                : $"Berhasil mengekspor {students.Count} data siswa.";

            MessageBox.Show(
                FindForm(),
                message,
                "Ekspor berhasil",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                FindForm(),
                $"Gagal mengekspor file:\n{ex.Message}",
                "Kesalahan ekspor",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private void CleanupCorruptedClick(object? sender, EventArgs e)
    {
        var confirm = MessageBox.Show(
            FindForm(),
            "Fitur ini akan menghapus otomatis:\n" +
            "• Baris bukan siswa (seperti 'Total: 32 Siswa...', nama sekolah, kota/tanggal)\n" +
            "• Baris hasil impor yang kacau ('Nama + NISN + Agama + Kelas Aktif')\n" +
            "• Nama siswa ganda (mempertahankan data yang paling lengkap)\n\n" +
            "Lanjutkan pembersihan data siswa sekarang?",
            "Konfirmasi Bersihkan Data Siswa",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
            return;

        try
        {
            int removed = _repository.CleanupCorruptedAndDuplicateStudents();
            RefreshStudents();
            _onChanged();

            MessageBox.Show(
                FindForm(),
                removed > 0
                    ? $"Berhasil membersihkan {removed} baris data kacau / ganda!"
                    : "Tidak ditemukan data kacau atau duplikat lagi.",
                "Pembersihan Selesai",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (SqliteException ex)
        {
            ShowDatabaseError(ex);
        }
    }

    private void GridCellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].DataBoundItem is not Student student)
        {
            return;
        }

        switch (_grid.Columns[e.ColumnIndex].Name)
        {
            case "Edit":
                OpenStudentDialog(student);
                break;
            case "Archive":
                SetStudentActive(student, !student.IsActive);
                break;
            case "Delete":
                DeleteStudentPermanent(student);
                break;
        }
    }

    private void OpenStudentDialog(Student? student)
    {
        var activePeriod = _academic.GetActivePeriod();
        using var dialog = new StudentDialog(
            student,
            _academic.GetClassrooms(),
            activePeriod is not null);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
        {
            return;
        }

        try
        {
            _repository.Save(dialog.Student, activePeriod?.Id);
            RefreshStudents();
            _onChanged();
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 19)
        {
            MessageBox.Show(
                FindForm(),
                "Nomor induk atau NISN tersebut sudah digunakan oleh siswa lain.",
                "Data duplikat",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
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
                "Data siswa tidak ditemukan",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void SetStudentActive(Student student, bool isActive)
    {
        var action = isActive ? "mengaktifkan kembali" : "mengarsipkan";
        var answer = MessageBox.Show(
            FindForm(),
            $"Yakin ingin {action} data {student.FullName}?",
            "Konfirmasi",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        try
        {
            _repository.SetActive(student.Id, isActive);
            RefreshStudents();
            _onChanged();
        }
        catch (SqliteException exception)
        {
            ShowDatabaseError(exception);
        }
    }

    private void DeleteStudentPermanent(Student student)
    {
        var answer = MessageBox.Show(
            FindForm(),
            $"Hapus permanen data siswa '{student.FullName}'?\n\nData ini akan dihapus dari daftar siswa dan penempatan kelas.",
            "Konfirmasi Hapus Siswa",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (answer != DialogResult.Yes)
            return;

        try
        {
            _repository.DeletePermanent(student.Id);
            RefreshStudents();
            _onChanged();
        }
        catch (SqliteException exception)
        {
            ShowDatabaseError(exception);
        }
    }

    private void RefreshStudents()
    {
        _grid.DataSource = _repository.GetAll(
            _searchBox.Text,
            _showArchived.Checked,
            _academic.GetActivePeriod()?.Id).ToList();
    }

    private void ShowDatabaseError(SqliteException exception)
    {
        MessageBox.Show(
            FindForm(),
            $"Operasi database gagal: {exception.Message}",
            "Kesalahan penyimpanan",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}