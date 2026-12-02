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
        private readonly P5ProjectReportRequest _info;
        private readonly P5ReportExportService _exporter = new();
        private readonly List<P5PhotoItem> _photos = new();
        private readonly ComboBox _cboPhase = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230 };
        private readonly TextBox _txtClass = new() { Width = 140 };
        private readonly ComboBox _cboTheme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 390 };
        private readonly TextBox _txtTitle = new() { Width = 390 };
        private readonly CheckedListBox _chkDims = new() { Height = 90, Width = 390, CheckOnClick = true };
        private readonly TextBox _txtNarr = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 95, Width = 390 };
        private readonly TextBox _txtRefl = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, Width = 390 };
        private readonly ListBox _lstPhotos = new() { Height = 70, Width = 280 };

        public P5ProjectDialog(P5ProjectReportRequest? initialInfo = null)
        {
            _info = initialInfo ?? new P5ProjectReportRequest();
            Text = "Generator Laporan Projek P5 (Kurikulum Merdeka)";
            Size = new Size(620, 640);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BuildUi();
            LoadData();
        }

        private void BuildUi()
        {
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2, AutoScroll = true };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var phaseRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            phaseRow.Controls.AddRange(new Control[] { _cboPhase, new Label { Text = "Kelas:", AutoSize = true, Padding = new Padding(6, 6, 4, 0) }, _txtClass });

            AddRow(grid, "Fase & Kelas:", phaseRow);
            AddRow(grid, "Tema Projek P5:", _cboTheme);
            AddRow(grid, "Judul Projek:", _txtTitle);
            AddRow(grid, "Dimensi P5:", _chkDims);
            AddRow(grid, "Pelaksanaan:", _txtNarr);
            AddRow(grid, "Refleksi:", _txtRefl);

            var photoRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            var btnPanel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true };
            var btnAdd = new Button { Text = "+ Tambah Foto", Width = 100, Height = 28 };
            var btnClear = new Button { Text = "Hapus Foto", Width = 100, Height = 28 };
            btnAdd.Click += OnAddPhotos;
            btnClear.Click += (_, _) => { _photos.Clear(); _lstPhotos.Items.Clear(); };
            btnPanel.Controls.AddRange(new Control[] { btnAdd, btnClear });
            photoRow.Controls.AddRange(new Control[] { _lstPhotos, btnPanel });
            AddRow(grid, "Dokumentasi Foto:", photoRow);

            var bottom = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(8, 6, 14, 6) };
            var btnExport = new Button { Text = "Ekspor Word (.docx)", Width = 145, Height = 30, BackColor = Color.FromArgb(25, 118, 210), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            var btnClose = new Button { Text = "Tutup", Width = 85, Height = 30 };
            btnExport.Click += OnExport;
            btnClose.Click += (_, _) => Close();
            bottom.Controls.AddRange(new Control[] { btnExport, btnClose });

            Controls.Add(grid);
            Controls.Add(bottom);
        }

        private static void AddRow(TableLayoutPanel grid, string label, Control ctrl)
        {
            int r = grid.RowCount++;
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(new Label { Text = label, AutoSize = true, Padding = new Padding(0, 6, 6, 6), Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold) }, 0, r);
            ctrl.Margin = new Padding(0, 2, 0, 6);
            grid.Controls.Add(ctrl, 1, r);
        }

        private void LoadData()
        {
            _cboPhase.Items.AddRange(P5ReferenceData.Phases.ToArray());
            _cboTheme.Items.AddRange(P5ReferenceData.Themes.ToArray());
            _chkDims.Items.AddRange(P5ReferenceData.Dimensions.ToArray());
            _cboPhase.SelectedIndex = 1;
            _cboTheme.SelectedIndex = 0;
            _txtClass.Text = _info.ClassName;
            _txtTitle.Text = _info.ProjectTitle;
            _txtNarr.Text = "1. Tahap Pengenalan: Guru mengenalkan tema projek kepada peserta didik.\n2. Tahap Kontekstualisasi: Peserta didik mengamati lingkungan sekitar.\n3. Tahap Aksi: Peserta didik membuat karya projek secara berkelompok.\n4. Tahap Refleksi: Peserta didik mempresentasikan hasil karya.";
        }

        private void OnAddPhotos(object? sender, EventArgs e)
        {
            using var dlg = new OpenFileDialog { Title = "Pilih Foto Dokumentasi P5", Filter = "Gambar (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png", Multiselect = true };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            foreach (var f in dlg.FileNames)
            {
                _photos.Add(new P5PhotoItem { FilePath = f, Caption = $"Dokumentasi P5 - {Path.GetFileNameWithoutExtension(f)}" });
                _lstPhotos.Items.Add(Path.GetFileName(f));
            }
        }

        private void OnExport(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_txtTitle.Text)) { MessageBox.Show(this, "Judul Projek P5 wajib diisi.", "Validasi", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var dims = _chkDims.CheckedItems.Cast<string>().ToList();
            _info.Phase = _cboPhase.SelectedItem?.ToString() ?? "Fase B";
            _info.ClassName = _txtClass.Text.Trim();
            _info.Theme = _cboTheme.SelectedItem?.ToString() ?? string.Empty;
            _info.ProjectTitle = _txtTitle.Text.Trim();
            _info.Dimensions = dims.Count > 0 ? string.Join(", ", dims) : "Bergotong Royong, Kreatif";
            _info.ActivityNarrative = _txtNarr.Text.Trim();
            _info.ReflectionNotes = _txtRefl.Text.Trim();
            _info.Photos = new List<P5PhotoItem>(_photos);

            using var sfd = new SaveFileDialog { Title = "Simpan Laporan P5", Filter = "Word (*.docx)|*.docx", FileName = $"Laporan_P5_{DateTime.Now:yyyyMMdd_HHmm}.docx" };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;
            _exporter.ExportToWord(_info, sfd.FileName);
            MessageBox.Show(this, "Laporan Projek P5 berhasil diekspor ke Word!", "Sukses", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Process.Start(new ProcessStartInfo(sfd.FileName) { UseShellExecute = true });
        }
    }
}
