using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using HK92.Desktop.Models;

namespace HK92.Desktop.Controls;

internal sealed class MeetingCalendarDialog : Form
{
    private readonly CheckedListBox _dates = new();

    public MeetingCalendarDialog(IReadOnlyList<LessonMeeting> meetings, int year, int month)
    {
        Text = "Kalender pertemuan";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(420, 540);
        Font = new Font("Segoe UI", 10F);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 1,
            RowCount = 3
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 72));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.Controls.Add(new Label
        {
            Text = $"Pilih tanggal pembelajaran {new DateTime(year, month, 1).ToString("MMMM yyyy", CultureInfo.CurrentCulture)}.\r\nJumat, Sabtu, dan Minggu tidak ditampilkan.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(51, 51, 51)
        }, 0, 0);

        _dates.Dock = DockStyle.Fill;
        _dates.CheckOnClick = true;
        _dates.DisplayMember = nameof(MeetingDateOption.Label);
        foreach (var meeting in meetings)
        {
            _dates.Items.Add(
                new MeetingDateOption(meeting.MeetingDate),
                meeting.IsTeachingDay);
        }
        layout.Controls.Add(_dates, 0, 1);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        var save = new Button { Text = "Simpan kalender", Width = 140, Height = 34 };
        save.Click += (_, _) =>
        {
            SelectedDates = _dates.CheckedItems
                .Cast<MeetingDateOption>()
                .Select(option => option.Date)
                .ToHashSet();
            DialogResult = DialogResult.OK;
            Close();
        };
        var cancel = new Button { Text = "Batal", Width = 90, Height = 34, DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons, 0, 2);
        Controls.Add(layout);
        AcceptButton = save;
        CancelButton = cancel;
    }

    public IReadOnlySet<DateOnly> SelectedDates { get; private set; } = new HashSet<DateOnly>();

    private sealed record MeetingDateOption(DateOnly Date)
    {
        public string Label => Date.ToDateTime(TimeOnly.MinValue)
            .ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture);
    }
}
