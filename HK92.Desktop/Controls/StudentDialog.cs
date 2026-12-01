using System.Drawing;
using System.Windows.Forms;
using HK92.Desktop.Models;

namespace HK92.Desktop.Controls;

internal sealed class StudentDialog : Form
{
    private readonly Student _original;
    private readonly TextBox _fullName = new();
    private readonly TextBox _studentNumber = new();
    private readonly TextBox _nisn = new();
    private readonly ComboBox _classroom = new();
    private readonly bool _hasActivePeriod;

    public StudentDialog(Student? student, IReadOnlyList<LookupItem> classrooms, bool hasActivePeriod)
    {
        _original = student ?? new Student(0, string.Empty, null, null, true);
        _hasActivePeriod = hasActivePeriod;
        Text = student is null ? "Tambah siswa" : "Ubah data siswa";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(460, 350);
        Font = new Font("Segoe UI", 10F);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            ColumnCount = 2,
            RowCount = 6
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        AddField(layout, "Nama siswa *", _fullName, 0);
        AddField(layout, "Nomor induk", _studentNumber, 1);
        AddField(layout, "NISN", _nisn, 2);
        var classOptions = new List<LookupItem> { new(0, "Belum ditempatkan") };
        classOptions.AddRange(classrooms);
        _classroom.DropDownStyle = ComboBoxStyle.DropDownList;
        _classroom.DataSource = classOptions;
        _classroom.DisplayMember = nameof(LookupItem.Name);
        _classroom.ValueMember = nameof(LookupItem.Id);
        _classroom.Enabled = hasActivePeriod;
        AddField(layout, "Kelas", _classroom, 3);
        if (!hasActivePeriod)
        {
            _classroom.AccessibleDescription = "Atur periode aktif sebelum menempatkan siswa di kelas.";
        }

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        var save = new Button { Text = "Simpan", Width = 90, Height = 34, DialogResult = DialogResult.None };
        save.Click += SaveClick;
        var cancel = new Button { Text = "Batal", Width = 90, Height = 34, DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 1, 5);
        Controls.Add(layout);

        _fullName.Text = _original.FullName;
        _studentNumber.Text = _original.StudentNumber ?? string.Empty;
        _nisn.Text = _original.Nisn ?? string.Empty;
        if (_original.ClassroomId is int classroomId && classOptions.Any(item => item.Id == classroomId))
        {
            _classroom.SelectedValue = classroomId;
        }
        AcceptButton = save;
        CancelButton = cancel;
    }

    public Student Student => _original with
    {
        FullName = _fullName.Text.Trim(),
        StudentNumber = Normalize(_studentNumber.Text),
        Nisn = Normalize(_nisn.Text),
        ClassroomId = _hasActivePeriod && _classroom.SelectedValue is int classId && classId != 0 ? classId : null,
        ClassroomName = _hasActivePeriod ? (_classroom.SelectedItem as LookupItem)?.Name : null
    };

    private static void AddField(TableLayoutPanel layout, string label, Control input, int row)
    {
        layout.Controls.Add(new Label
        {
            Text = label,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, row);
        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(3, 8, 3, 8);
        layout.Controls.Add(input, 1, row);
    }

    private void SaveClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_fullName.Text))
        {
            MessageBox.Show(
                this,
                "Nama siswa wajib diisi.",
                "Data belum lengkap",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            _fullName.Focus();
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private static string? Normalize(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
