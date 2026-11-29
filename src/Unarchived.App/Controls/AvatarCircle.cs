using System.Drawing.Drawing2D;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

/// <summary>A round avatar: the profile photo, or initials on a tinted circle.</summary>
public class AvatarCircle : Control, IThemedControl
{
    private string _initials = "?";
    private string? _imagePath;

    public AvatarCircle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Size = new Size(56, 56);
    }

    public void SetAvatar(string initials, string? imagePath)
    {
        _initials = initials;
        _imagePath = imagePath;
        AccessibleName = $"Avatar {initials}";
        Invalidate();
    }

    public void ApplyTheme(Palette palette) => Invalidate();

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);

        int d = Math.Min(Width, Height) - 1;
        var circle = new Rectangle((Width - d) / 2, (Height - d) / 2, d, d);
        Image? image = ImageCache.Get(_imagePath, ImageCache.Thumbnail);

        if (image is null)
        {
            using var fill = new SolidBrush(p.IsDark ? Color.FromArgb(182, 211, 242) : Color.FromArgb(184, 213, 242));
            g.FillEllipse(fill, circle);
            float size = Math.Max(8f, d / 3.2f);
            using var font = new Font("Segoe UI Semibold", size, GraphicsUnit.Pixel);
            Drawing.CenterText(g, _initials, font, Color.FromArgb(31, 78, 140), circle);
            return;
        }

        using var path = new GraphicsPath();
        path.AddEllipse(circle);
        GraphicsState state = g.Save();
        g.SetClip(path);
        // Cover the circle (crop to square) so faces fill it.
        double scale = Math.Max((double)circle.Width / image.Width, (double)circle.Height / image.Height);
        float w = (float)(image.Width * scale), h = (float)(image.Height * scale);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(image, circle.X + (circle.Width - w) / 2, circle.Y + (circle.Height - h) / 2, w, h);
        g.Restore(state);
    }
}
