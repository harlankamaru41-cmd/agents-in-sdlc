using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace HK92.Desktop.Theme;

public class RoundedCardPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 16;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color CardColor { get; set; } = Color.White;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = ColorTranslator.FromHtml("#EFE2CC");

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color OuterBackColor { get; set; } = UbuntuTheme.PrimaryBackground;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowShadow { get; set; } = true;

    public RoundedCardPanel()
    {
        DoubleBuffered = true;
        BackColor = UbuntuTheme.PrimaryBackground;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var bgBrush = new SolidBrush(OuterBackColor);
        e.Graphics.FillRectangle(bgBrush, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var shadowOffset = ShowShadow ? 3 : 0;
        var cardRect = new Rectangle(0, 0, Width - 1 - shadowOffset, Height - 1 - shadowOffset);
        if (cardRect.Width <= 4 || cardRect.Height <= 4) return;

        if (ShowShadow)
        {
            var shadowRect = new Rectangle(2, 3, cardRect.Width, cardRect.Height);
            using var shadowPath = UbuntuTheme.CreateRoundedPath(shadowRect, CornerRadius);
            using var shadowBrush = new SolidBrush(Color.FromArgb(16, 41, 41, 41));
            g.FillPath(shadowBrush, shadowPath);
        }

        using var path = UbuntuTheme.CreateRoundedPath(cardRect, CornerRadius);
        using var fillBrush = new SolidBrush(CardColor);
        using var borderPen = new Pen(BorderColor, 1F);
        g.FillPath(fillBrush, path);
        g.DrawPath(borderPen, path);
    }
}

public sealed class RoundedActionButton : Control
{
    private bool _isHovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 12;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color FillColor { get; set; } = UbuntuTheme.PrimaryBrand;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverColor { get; set; } = UbuntuTheme.PrimaryBrandHover;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color OuterBackColor { get; set; } = UbuntuTheme.PrimaryBackground;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.Transparent;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ContentAlignment TextAlignment { get; set; } = ContentAlignment.MiddleCenter;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int LeftPadding { get; set; } = 14;

    public RoundedActionButton()
    {
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        ForeColor = Color.White;
        Font = UbuntuTheme.FontBodyBold;
        BackColor = UbuntuTheme.PrimaryBackground;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var bgBrush = new SolidBrush(OuterBackColor);
        e.Graphics.FillRectangle(bgBrush, ClientRectangle);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _isHovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _isHovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        if (rect.Width <= 4 || rect.Height <= 4) return;

        using var path = UbuntuTheme.CreateRoundedPath(rect, CornerRadius);
        using var brush = new SolidBrush(_isHovered ? HoverColor : FillColor);
        g.FillPath(brush, path);

        if (BorderColor != Color.Transparent)
        {
            using var pen = new Pen(BorderColor, 1F);
            g.DrawPath(pen, path);
        }

        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        var textRect = rect;
        if (TextAlignment == ContentAlignment.MiddleLeft)
        {
            flags |= TextFormatFlags.Left;
            textRect = new Rectangle(LeftPadding, 0, Math.Max(10, Width - LeftPadding - 10), Height);
        }
        else
        {
            flags |= TextFormatFlags.HorizontalCenter;
        }

        TextRenderer.DrawText(g, Text, Font, textRect, ForeColor, flags);
    }
}

public sealed class LauncherTileCard : RoundedCardPanel
{
    private bool _isHovered;

    public LauncherTileCard(string icon, string title, string subtitle, bool highlighted, Action onClick)
    {
        CornerRadius = 14;
        ShowShadow = false;
        Cursor = Cursors.Hand;
        Margin = new Padding(6);
        OuterBackColor = Color.White;
        CardColor = highlighted ? UbuntuTheme.PrimaryBrand : UbuntuTheme.PrimaryBackground;
        BorderColor = highlighted ? UbuntuTheme.PrimaryBrand : ColorTranslator.FromHtml("#EAD9BC");

        var titleColor = highlighted ? Color.White : UbuntuTheme.TextPrimary;
        var subColor = highlighted ? Color.FromArgb(255, 234, 224) : UbuntuTheme.TextSecondary;
        var badgeColor = highlighted ? Color.FromArgb(204, 64, 18) : UbuntuTheme.SecondaryBackground;

        var iconBadge = new RoundedActionButton
        {
            Text = icon,
            Location = new Point(14, 16),
            Size = new Size(36, 36),
            CornerRadius = 10,
            OuterBackColor = CardColor,
            FillColor = badgeColor,
            HoverColor = badgeColor,
            ForeColor = titleColor,
            Font = new Font("Segoe UI", 12.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };

        var lblTitle = new Label
        {
            Text = title.Replace("&", "&&"),
            Location = new Point(58, 13),
            Size = new Size(210, 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoEllipsis = true,
            BackColor = CardColor,
            ForeColor = titleColor,
            Font = UbuntuTheme.FontBodyBold,
            Cursor = Cursors.Hand
        };

        var lblSub = new Label
        {
            Text = subtitle.Replace("&", "&&"),
            Location = new Point(58, 35),
            Size = new Size(210, 18),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            AutoEllipsis = true,
            BackColor = CardColor,
            ForeColor = subColor,
            Font = UbuntuTheme.FontCaption,
            Cursor = Cursors.Hand
        };

        Controls.Add(iconBadge);
        Controls.Add(lblTitle);
        Controls.Add(lblSub);

        void BindEvents(Control c)
        {
            c.Click += (_, _) => onClick();
            c.MouseEnter += (_, _) =>
            {
                _isHovered = true;
                CardColor = highlighted ? UbuntuTheme.PrimaryBrandHover : ColorTranslator.FromHtml("#FFFDF9");
                iconBadge.OuterBackColor = CardColor;
                lblTitle.BackColor = CardColor;
                lblSub.BackColor = CardColor;
                iconBadge.Invalidate();
                Invalidate();
            };
            c.MouseLeave += (_, _) =>
            {
                if (_isHovered && !ClientRectangle.Contains(PointToClient(Cursor.Position)))
                {
                    _isHovered = false;
                    CardColor = highlighted ? UbuntuTheme.PrimaryBrand : UbuntuTheme.PrimaryBackground;
                    iconBadge.OuterBackColor = CardColor;
                    lblTitle.BackColor = CardColor;
                    lblSub.BackColor = CardColor;
                    iconBadge.Invalidate();
                    Invalidate();
                }
            };
        }

        BindEvents(this);
        BindEvents(iconBadge);
        BindEvents(lblTitle);
        BindEvents(lblSub);
    }
}