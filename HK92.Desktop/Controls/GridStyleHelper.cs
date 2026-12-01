using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace HK92.Desktop.Controls;

internal static class GridStyleHelper
{
    private static readonly ConditionalWeakTable<DataGridView, object> RegisteredGrids = new();

    /// <summary>
    /// Memindai seluruh kontrol dan sub-menu secara otomatis agar setiap DataGridView
    /// mendapatkan tinggi baris dan ukuran kolom tombol yang rapi.
    /// </summary>
    public static void ApplyToAllGrids(Control root, int rowHeight = 40)
    {
        AttachRecursive(root, rowHeight);
    }

    private static void AttachRecursive(Control parent, int rowHeight)
    {
        if (parent is DataGridView grid)
        {
            ApplyStandardStyle(grid, rowHeight);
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

    public static void ApplyStandardStyle(DataGridView grid, int rowHeight = 40)
    {
        grid.RowTemplate.Height = rowHeight;
        if (grid.ColumnHeadersHeight < 42)
        {
            grid.ColumnHeadersHeight = 42;
        }

        void RefreshGridLayout()
        {
            foreach (DataGridViewColumn col in grid.Columns)
            {
                if (col is DataGridViewButtonColumn)
                {
                    col.DefaultCellStyle.Padding = new Padding(4, 3, 4, 3);
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;

                    if (col.Width < 90)
                    {
                        col.Width = 90;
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