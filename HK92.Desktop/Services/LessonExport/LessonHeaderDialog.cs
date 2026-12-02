using System.Drawing;
using System.Windows.Forms;
using HK92.Desktop.Models;
using HK92.Desktop.Theme;

namespace HK92.Desktop.Services.LessonExport;

public sealed class LessonHeaderDialog : Form
{
    private readonly TextBox _dinasBox = new();
    private readonly TextBox _schoolNameBox = new();
    private readonly TextBox _addressBox = new();
    private readonly TextBox _leftLogoBox = new();
    private readonly TextBox _rightLogoBox = new();
    private readonly PictureBox _leftPreview = new();
    private readonly PictureBox _rightPreview = new();

    public LessonHeaderDialog(SchoolProfile? fallbackSchool = null)
    {
        Text = "Pengaturan Kop & Logo Modul Ajar (Word)";
        Width = 580;
        Height = 455;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = UbuntuTheme.PrimaryBackground;

        var current = LessonHeaderStorage.Load(fallbackSchool);
        BuildUi(current);
    }

    private void BuildUi(LessonHeaderSettings current)
    {
        var card = new RoundedCardPanel
        {
            Dock = DockStyle.Fill,
            CornerRadius = 14,
            CardColor = Color.White,
            OuterBackColor = UbuntuTheme.PrimaryBackground,
            Padding = new Padding(18),
            Margin = new Padding(12)
        };

        var root = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

        var lblHeader = new Label
        {
            Text = "🏫 Kop Surat & Logo Ekspor Modul Ajar (.docx)",
            Location = new Point(0, 0),
            AutoSize = true,
            ForeColor = UbuntuTheme.TextPrimary,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold)
        };
        var lblSub = new Label
        {
            Text = "Pengaturan ini tersimpan otomatis dan khusus digunakan pada kepala dokumen Word Modul Ajar.",
            Location = new Point(0, 26),
            AutoSize = true,
            ForeColor = UbuntuTheme.TextSecondary,
            Font = UbuntuTheme.FontCaption
        };
        root.Controls.Add(lblHeader);
        root.Controls.Add(lblSub);

        int y = 58;
        AddLabeledInput(root, "Baris 1 — Nama Pemerintah / Dinas Pendidikan:", _dinasBox, current.DinasTitle, ref y);
        AddLabeledInput(root, "Baris 2 — Nama Satuan Pendidikan (Sekolah):", _schoolNameBox, current.SchoolName, ref y);
        AddLabeledInput(root, "Baris 3 — Alamat Lengkap Sekolah / Kontak:", _addressBox, current.SchoolAddress, ref y);

        // Baris Logo Kiri & Kanan
        AddLogoPickerRow(root, "Logo Kiri (Dinas / Kabupaten):", _leftLogoBox, _leftPreview, current.LeftLogoPath, ref y);
        AddLogoPickerRow(root, "Logo Kanan (Logo Sekolah):", _rightLogoBox, _rightPreview, current.RightLogoPath, ref y);

        var saveBtn = new Button
        {
            Text = "Simpan Kop & Logo",
            Location = new Point(286, y + 8),
            Width = 142,
            Height = 34
        };
        UbuntuTheme.StyleAubergineButton(saveBtn);
        saveBtn.Click += (_, _) =>
        {
            LessonHeaderStorage.Save(new LessonHeaderSettings
            {
                DinasTitle = _dinasBox.Text.Trim(),
                SchoolName = _schoolNameBox.Text.Trim(),
                SchoolAddress = _addressBox.Text.Trim(),
                LeftLogoPath = _leftLogoBox.Text.Trim(),
                RightLogoPath = _rightLogoBox.Text.Trim()
            });
            DialogResult = DialogResult.OK;
            Close();
        };

        var cancelBtn = new Button
        {
            Text = "Batal",
            DialogResult = DialogResult.Cancel,
            Location = new Point(436, y + 8),
            Width = 82,
            Height = 34
        };
        UbuntuTheme.StyleSecondaryButton(cancelBtn);

        root.Controls.Add(saveBtn);
        root.Controls.Add(cancelBtn);
        AcceptButton = saveBtn;
        CancelButton = cancelBtn;

        card.Controls.Add(root);
        Controls.Add(card);
    }

    private static void AddLabeledInput(Panel parent, string caption, TextBox box, string initialValue, ref int y)
    {
        parent.Controls.Add(new Label
        {
            Text = caption,
            Location = new Point(0, y),
            AutoSize = true,
            ForeColor = UbuntuTheme.TextPrimary,
            Font = UbuntuTheme.FontCaptionBold
        });
        y += 19;

        box.Text = initialValue;
        box.Location = new Point(0, y);
        box.Width = 518;
        box.Font = UbuntuTheme.FontBody;
        parent.Controls.Add(box);
        y += 32;
    }

    private void AddLogoPickerRow(
        Panel parent,
        string caption,
        TextBox pathBox,
        PictureBox preview,
        string initialPath,
        ref int y)
    {
        parent.Controls.Add(new Label
        {
            Text = caption,
            Location = new Point(0, y),
            AutoSize = true,
            ForeColor = UbuntuTheme.TextPrimary,
            Font = UbuntuTheme.FontCaptionBold
        });
        y += 19;

        preview.Location = new Point(0, y - 2);
        preview.Size = new Size(34, 34);
        preview.SizeMode = PictureBoxSizeMode.Zoom;
        preview.BorderStyle = BorderStyle.FixedSingle;
        preview.BackColor = UbuntuTheme.PrimaryBackground;
        LoadPreviewImage(preview, initialPath);

        pathBox.Text = initialPath;
        pathBox.Location = new Point(42, y + 3);
        pathBox.Width = 330;
        pathBox.Font = UbuntuTheme.FontCaption;
        pathBox.PlaceholderText = "Pilih file gambar (.png / .jpg)...";

        var browseBtn = new Button
        {
            Text = "Pilih...",
            Location = new Point(378, y + 2),
            Width = 72,
            Height = 26
        };
        UbuntuTheme.StyleSecondaryButton(browseBtn);
        browseBtn.Click += (_, _) =>
        {
            using var ofd = new OpenFileDialog
            {
                Title = caption,
                Filter = "File Gambar (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                pathBox.Text = ofd.FileName;
                LoadPreviewImage(preview, ofd.FileName);
            }
        };

        var clearBtn = new Button
        {
            Text = "Hapus",
            Location = new Point(454, y + 2),
            Width = 64,
            Height = 26
        };
        UbuntuTheme.StyleSecondaryButton(clearBtn);
        clearBtn.Click += (_, _) =>
        {
            pathBox.Clear();
            preview.Image?.Dispose();
            preview.Image = null;
        };

        parent.Controls.AddRange([preview, pathBox, browseBtn, clearBtn]);
        y += 42;
    }

    private static void LoadPreviewImage(PictureBox box, string? path)
    {
        try
        {
            box.Image?.Dispose();
            box.Image = null;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                using var fs = File.OpenRead(path);
                box.Image = Image.FromStream(fs);
            }
        }
        catch
        {
            box.Image = null;
        }
    }
}