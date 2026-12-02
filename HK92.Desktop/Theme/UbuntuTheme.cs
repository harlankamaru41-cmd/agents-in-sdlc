using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HK92.Desktop.Theme;

public static class UbuntuTheme
{
    // Palet Warna Utama Ubuntu Modern (Sesuai Blueprint UI HK92)
    public static readonly Color PrimaryBackground = ColorTranslator.FromHtml("#FFF7E8");   // Warm Cream
    public static readonly Color SecondaryBackground = ColorTranslator.FromHtml("#FFF1D6"); // Soft Cream (Card/Panel)
    public static readonly Color PrimaryBrand = ColorTranslator.FromHtml("#E95420");        // Ubuntu Orange
    public static readonly Color PrimaryBrandHover = ColorTranslator.FromHtml("#D14312");   // Ubuntu Orange Hover
    public static readonly Color SecondaryBrand = ColorTranslator.FromHtml("#772953");      // Aubergine (Sidebar/Header)
    public static readonly Color SecondaryBrandHover = ColorTranslator.FromHtml("#5E2041"); // Aubergine Hover
    public static readonly Color TextPrimary = ColorTranslator.FromHtml("#292929");         // Dark Charcoal
    public static readonly Color TextSecondary = ColorTranslator.FromHtml("#777777");       // Muted Gray
    public static readonly Color CardBorder = ColorTranslator.FromHtml("#EAD9BC");        // Soft Warm Border
    public static readonly Color SurfaceWhite = ColorTranslator.FromHtml("#FFFFFF");        // Clean Input Surface

    // Tipografi Standar
    public static Font FontTitle => new("Segoe UI", 14F, FontStyle.Bold);
    public static Font FontSection => new("Segoe UI", 10.5F, FontStyle.Bold);
    public static Font FontBody => new("Segoe UI", 9.5F, FontStyle.Regular);
    public static Font FontBodyBold => new("Segoe UI", 9.5F, FontStyle.Bold);
    public static Font FontCaption => new("Segoe UI", 8.5F, FontStyle.Regular);
    public static readonly Font FontCaptionBold = new("Segoe UI", 8.5F, FontStyle.Bold);

    public static void StylePrimaryButton(Button button)
    {
        button.BackColor = PrimaryBrand;
        button.ForeColor = Color.White;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = PrimaryBrandHover;
        button.Font = FontBodyBold;
        button.Cursor = Cursors.Hand;
    }

    public static void StyleSecondaryButton(Button button)
    {
        button.BackColor = SecondaryBackground;
        button.ForeColor = TextPrimary;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = CardBorder;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.MouseOverBackColor = ColorTranslator.FromHtml("#F7E4C1");
        button.Font = FontBody;
        button.Cursor = Cursors.Hand;
    }

    public static void StyleAubergineButton(Button button)
    {
        button.BackColor = SecondaryBrand;
        button.ForeColor = Color.White;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = SecondaryBrandHover;
        button.Font = FontBodyBold;
        button.Cursor = Cursors.Hand;
    }

    public static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Max(2, radius * 2);
        var arc = new Rectangle(bounds.Location, new Size(diameter, diameter));

        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();

        return path;
    }
}