using System.Drawing.Drawing2D;

namespace Unarchived.App.Controls;

/// <summary>Shared drawing helpers for the rounded and pill shapes in the wireframes.</summary>
internal static class Drawing
{
    /// <summary>A rounded rectangle. A radius of half the height gives a pill.</summary>
    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Smooth(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
    }

    /// <summary>The nearest real background behind a control (for painting outside rounded corners).</summary>
    public static Color BackgroundBehind(Control control)
    {
        for (Control? c = control.Parent; c is not null; c = c.Parent)
        {
            if (c.BackColor.A == 255)
                return c.BackColor;
        }
        return Theming.ThemeManager.Current.Background;
    }

    public static void FillPill(Graphics g, RectangleF r, Color fill, Color? border = null, float radius = -1)
    {
        using var path = RoundedRect(r, radius < 0 ? r.Height / 2 : radius);
        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);
        if (border is Color b)
        {
            using var pen = new Pen(b, 1f);
            g.DrawPath(pen, path);
        }
    }

    public static void CenterText(Graphics g, string text, Font font, Color color, Rectangle bounds,
        TextFormatFlags extra = TextFormatFlags.Default)
    {
        TextRenderer.DrawText(g, text, font, bounds, color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
            | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | extra);
    }

    /// <summary>Scales a design size (at 96 DPI) to the control's current DPI.</summary>
    public static int Scale(Control c, int value) => Theming.UiScale.Px(c, value);

    /// <summary>Draws an image at an opacity from 0 (invisible) to 1 (solid), for cross-fades.</summary>
    public static void DrawFaded(Graphics g, Image image, Rectangle dest, float opacity)
    {
        if (opacity >= 0.999f)
        {
            g.DrawImage(image, dest);
            return;
        }
        if (opacity <= 0.001f)
            return;
        using var attributes = Faded(opacity);
        g.DrawImage(image, dest, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
    }

    /// <summary>Image attributes that draw at the given opacity.</summary>
    public static System.Drawing.Imaging.ImageAttributes Faded(float opacity)
    {
        var matrix = new System.Drawing.Imaging.ColorMatrix { Matrix33 = Math.Clamp(opacity, 0f, 1f) };
        var attributes = new System.Drawing.Imaging.ImageAttributes();
        attributes.SetColorMatrix(matrix);
        return attributes;
    }
}
