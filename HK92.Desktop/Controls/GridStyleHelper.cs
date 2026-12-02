using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using HK92.Desktop.Theme;

namespace HK92.Desktop.Controls;

internal static class GridStyleHelper
{
    private static readonly ConditionalWeakTable<DataGridView, object> RegisteredGrids = new();

    /// <summary>
    /// Memindai seluruh kontrol dan sub-menu secara otomatis agar setiap DataGridView
    /// dan tombol di dalamnya selaras dengan tema Ubuntu Modern.
    /// </summary>
    public static void ApplyToAllGrids(Control root, int rowHeight = 42)
    {
        AttachRecursive(root, rowHeight);
    }

    private static void AttachRecursive(Control parent, int rowHeight)
    {
        if (parent is DataGridView grid)
        {
            ApplyStandardStyle(grid, rowHeight);
        }
        else if (parent is Button btn && btn.FlatStyle == FlatStyle.Flat)
        {
            // Selaraskan tombol datar lama pada halaman konten ke gaya Ubuntu
            if (btn.BackColor.R is > 100 and < 140 && btn.BackColor.B is > 90 and < 130)
            {
                UbuntuTheme.StyleAubergineButton(btn);
            }
        }

        foreach (Control child in parent.Controls)
        {
            AttachRecursive(child, rowHeight);
        }

        // Tangkap kontrol/halaman baru yang dimuat saat pengguna berpindah menu
        parent.ControlAdded += (_, e) =>
        {
            if (e.Control is not null)
            {
                AttachRecursive(e.Control, rowHeight);
            }
        };
    }

    public static void ApplyStandardStyle(DataGridView grid, int rowHeight = 42)
    {
        grid.EnableHeadersVisualStyles = false;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.GridColor = ColorTranslator.FromHtml("#EFE2CC");
        grid.RowHeadersVisible = false;

        // Header Kolom Ubuntu Aubergine
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        grid.ColumnHeadersDefaultCellStyle.BackColor = UbuntuTheme.SecondaryBrand;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = UbuntuTheme.FontBodyBold;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = UbuntuTheme.SecondaryBrand;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);

        // Baris Data Bersih & Selang-Seling Warm Cream Lembut
        grid.DefaultCellStyle.BackColor = Color.White;
        grid.DefaultCellStyle.ForeColor = UbuntuTheme.TextPrimary;
        grid.DefaultCellStyle.Font = UbuntuTheme.FontBody;
        grid.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#FDE8DF");
        grid.DefaultCellStyle.SelectionForeColor = UbuntuTheme.TextPrimary;
        grid.DefaultCellStyle.Padding = new Padding(8, 2, 8, 2);

        grid.AlternatingRowsDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#FFFDF8");
        grid.AlternatingRowsDefaultCellStyle.ForeColor = UbuntuTheme.TextPrimary;
        grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#FDE8DF");
        grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = UbuntuTheme.TextPrimary;

        grid.RowTemplate.Height = rowHeight;
        if (grid.ColumnHeadersHeight < 44)
        {
            grid.ColumnHeadersHeight = 44;
        }

        void RefreshGridLayout()
        {
            foreach (DataGridViewColumn col in grid.Columns)
            {
                if (col is DataGridViewButtonColumn btnCol)
                {
                    btnCol.FlatStyle = FlatStyle.Flat;
                    btnCol.DefaultCellStyle.Padding = new Padding(6, 4, 6, 4);
                    btnCol.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    btnCol.DefaultCellStyle.BackColor = UbuntuTheme.SecondaryBackground;
                    btnCol.DefaultCellStyle.ForeColor = UbuntuTheme.TextPrimary;
                    btnCol.DefaultCellStyle.Font = UbuntuTheme.FontBodyBold;

                    if (col.Width < 94)
                    {
                        col.Width = 94;
                    }
                }
            }

            if (grid.AutoSizeRowsMode == DataGridViewAutoSizeRowsMode.None)
            {
                foreach (DataGridViewRow row in grid.Rows)
                {
                    if (row.Height < rowHeight)
                    {
                        row.Height = rowHeight;
                    }
                }
            }
        }

        RefreshGridLayout();

        // Pastikan event hanya didaftarkan satu kali per tabel
        if (!RegisteredGrids.TryGetValue(grid, out _))
        {
            RegisteredGrids.Add(grid, new object());
            grid.ColumnAdded += (_, _) => RefreshGridLayout();
            grid.DataBindingComplete += (_, _) => RefreshGridLayout();
            grid.RowsAdded += (_, _) => RefreshGridLayout();
        }
    }
}