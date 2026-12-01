using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using HK92.Desktop.Models;
using HK92.Desktop.Services;

namespace HK92.Desktop.Controls
{
    public sealed class P5ProjectDialog : Form
    {
        private readonly P5ProjectReportRequest _baseInfo;
        private readonly P5ReportExportService _exportService = new();
        private readonly List<P5PhotoItem> _photos = new();

        private readonly ComboBox _cboPhase = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
        private readonly TextBox _txtClass = new() { Width = 140 };
        private readonly ComboBox _cboTheme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 400 };
        private readonly TextBox _txtTitle = new() { Width = 400 };
        private readonly CheckedListBox _chkDimensions = new() { Height = 95, Width = 400, CheckOnClick = true };
        private readonly TextBox _txtNarrative = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 100, Width = 400 };
        private readonly TextBox _txtReflection = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 65, Width = 400 };
        private readonly ListBox _lstPhotos = new() { Height = 75, Width = 290 };

        public P5ProjectDialog(P5ProjectReportRequest? initialInfo = null)
        {
            _baseInfo = initialInfo ?? new P5ProjectReportRequest();
            Text = "Generator Laporan Projek P5 (Kurikulum Merdeka)";
            Size = new Size(640, 660);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            BuildLayout();
            LoadInitialData();
        }

        private void BuildLayout()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
                ColumnCount = 2,
                AutoScroll = true
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 175));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var phaseRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            phaseRow.Controls.Add(_cboPhase);
            phaseRow.Controls.Add(new Label { Text = "Kelas:", AutoSize = true, Padding = new Padding(8, 6, 4, 0) });
            phaseRow.Controls.Add(_txtClass);

            AddRow(panel, "Fase & Kelas:", phaseRow);
            AddRow(panel, "Tema Projek P5:", _cboTheme);
            AddRow(panel, "Judul Projek:", _txtTitle);
            AddRow(panel, "Dimensi P5:", _chkDimensions);
            AddRow(panel, "Pelaksanaan Kegiatan:", _txtNarrative);
            AddRow(panel, "Refleksi & Tindak Lanjut:", _txtReflection);

            var photoPanel = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            photoPanel.Controls.Add(_lstPhotos);
            var photoBtnPanel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
            var btnAddPhoto = new Button { Text = "+ Tambah Foto", Width = 100, Height = 30 };
            var btnClearPhoto = new Button { Text = "Hapus Foto", Width = 100, Height = 30 };
            btnAddPhoto.Click += OnAddPhotos;
            btnClearPhoto.Click += (_, _) => { _photos.Clear(); RefreshPhotoList(); };
            photoBtnPanel.Controls.Add(btnAddPhoto);
            photoBtnPanel.Controls.Add(btnClearPhoto);
            photoPanel.Controls.Add(photoBtnPanel);

            AddRow(panel, "Foto Dokumentasi:", photoPanel);

            var actionPanel = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(10, 6, 14, 6) };
            var btnExport = new Button { Text = "Ekspor Word (.docx)", Width = 150, Height = 32, BackColor = Color.FromArgb(25, 118, 210), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            var btnClose = new Button { Text = "Tutup", Width = 90, Height = 32 };
            btnExport.Click += OnExportWord;
            btnClose.Click += (_, _) => Close();
            actionPanel.Controls.Add(btnExport);
            actionPanel.Controls.Add(btnClose);

            Controls.Add(panel);
            Controls.Add(actionPanel);
        }

        private static void AddRow(TableLayoutPanel panel, string labelText, Control control)
        {
            int row = panel.RowCount++;
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.Controls.Add(new Label { Text = labelText, AutoSize = true, Padding = new Padding(0, 6, 6, 6), Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold) }, 0, row);
            control.Margin = new Padding(0, 3, 0, 6);
            panel.Controls.Add(control, 1, row);
        }

        private void LoadInitialData()
        {
            _cboPhase.Items.AddRange(P5ReferenceData.Phases.ToArray());
            _cboTheme.Items.AddRange(P5ReferenceData.Themes.ToArray());
            _chkDimensions.Items.AddRange(P5ReferenceData.Dimensions.ToArray());

            _cboPhase.SelectedIndex = 1;
            _cboTheme.SelectedIndex = 0;
            _txtClass.Text = _baseInfo.ClassName;
            _txtTitle.Text = _baseInfo.ProjectTitle;
            _txtNarrative.Text = "1. Tahap Pengenalan: Guru mengenalkan tema projek kepada peserta didik.\n2. Tahap Kontekstualisasi: Peserta didik mengamati permasalahan di lingkungan sekolah.\n3. Tahap Aksi: Peserta didik bekerja sama membuat karya projek sesuai kelompok.\n4. Tahap Refleksi & Tindak Lanjut: Peserta didik mempresentasikan hasil karya.";
        }

        private void OnAddPhotos(object? sender, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Pilih Foto Dokumentasi Kegiatan P5",
                Filter = "File Gambar (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png",
                Multiselect = true
            };

            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            foreach (var file in dlg.FileNames)
            {
                _photos.Add(new P5PhotoItem
                {
                    FilePath = file,
                    Caption = $"Dokumentasi Kegiatan P5 - {Path.GetFileNameWithoutExtension(file)}"
                });
            }
            RefreshPhotoList();
        }

        private void RefreshPhotoList()
        {
            _lstPhotos.Items.Clear();
            foreach (var item in _photos)
            {
                _lstPhotos.Items.Add(Path.GetFileName(item.FilePath));
            }
        }

        private void OnExportWord(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtTitle.Text))
            {
                MessageBox.Show(this, "Judul Projek P5 wajib diisi terlebih dahulu.", "Validasi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var selectedDims = _chkDimensions.CheckedItems.Cast<string>().ToList();
            _baseInfo.Phase = _cboPhase.SelectedItem?.ToString() ?? "Fase B";
            _baseInfo.ClassName = _txtClass.Text.Trim();
            _baseInfo.Theme = _cboTheme.SelectedItem?.ToString() ?? string.Empty;
            _baseInfo.ProjectTitle = _txtTitle.Text.Trim();
            _baseInfo.Dimensions = selectedDims.Count > 0 ? string.Join(", ", selectedDims) : "Gotong Royong, Kreatif";
            _baseInfo.ActivityNarrative = _txtNarrative.Text.Trim();
            _baseInfo.ReflectionNotes = _txtReflection.Text.Trim();
            _baseInfo.Photos = new List<P5PhotoItem>(_photos);

            using var sfd = new SaveFileDialog
            {
                Title = "Simpan Laporan Projek P5",
                Filter = "Dokumen Word (*.docx)|*.docx",
                FileName = $"Laporan_P5_{DateTime.Now:yyyyMMdd_HHmm}.docx"
            };

            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            _exportService.ExportToWord(_baseInfo, sfd.FileName);
            MessageBox.Show(this, "Laporan Projek P5 berhasil diekspor ke Word!", "Sukses", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
        }
    }
}
