using Unarchived.App.Imaging;
using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

/// <summary>Shows one photo in a 4:3 frame (letterboxed, rotated as saved), with an optional corner tag.</summary>
public class PhotoFrame : Control, IThemedControl
{
    private string? _path;
    private int _rotation;

    public PhotoFrame()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
    }

    /// <summary>Longest side to load: <see cref="ImageCache.Thumbnail"/> or <see cref="ImageCache.Display"/>.</summary>
    public int ImageSize { get; set; } = ImageCache.Thumbnail;

    public int Radius { get; set; } = 14;

    /// <summary>Text for a small pill in the top-left corner (like the photo type).</summary>
    public string? CornerTag { get; set; }

    /// <summary>Text for a small pill in the bottom-right corner (like a heart count).</summary>
    public string? BottomRightTag { get; set; }

    /// <summary>The letterbox color. Defaults to the palette's alternate surface.</summary>
    public Color? FrameColor { get; set; }

    /// <summary>The placeholder text when the file is gone.</summary>
    public string MissingText { get; set; } = "File not found";

    private Animated? _fade;
    private string? _fromPath;
    private int _fromRotation;

    private Animated Fade => _fade ??= new Animated(this, 1f);

    /// <summary>Shows a photo, cross-fading from the one shown before (Most loved, Rotate in Photo details).</summary>
    public void SetPhoto(string? path, int rotation)
    {
        bool changed = path != _path || rotation != _rotation;
        if (changed && _path is not null)
        {
            _fromPath = _path;
            _fromRotation = _rotation;
            Fade.Set(0f);
            Fade.To(1f, Motion.Normal, () => _fromPath = null);
        }
        _path = path;
        _rotation = rotation;
        Invalidate();
    }

    public void ApplyTheme(Palette palette) => Invalidate();

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);

        Rectangle frame = PhotoPainter.FourByThree(ClientRectangle);
        Image? image = _path is null ? null : ImageCache.Get(_path, ImageSize);
        bool fading = _fromPath is not null && Fade.Value < 1f;
        if (fading)
        {
            PhotoPainter.Draw(g, frame, ImageCache.Get(_fromPath, ImageSize), _fromRotation, FrameColor ?? p.SurfaceAlt,
                Drawing.Scale(this, Radius), MissingText);
        }
        PhotoPainter.Draw(g, frame, image, _rotation, FrameColor ?? p.SurfaceAlt, Drawing.Scale(this, Radius),
            _path is null ? "No photo" : MissingText, opacity: fading ? Fade.Value : 1f);

        if (CornerTag is not null)
            DrawTag(g, CornerTag, new Point(frame.X + Drawing.Scale(this, 12), frame.Y + Drawing.Scale(this, 12)), alignRight: false, bottom: false);
        if (BottomRightTag is not null)
            DrawTag(g, BottomRightTag, new Point(frame.Right - Drawing.Scale(this, 12), frame.Bottom - Drawing.Scale(this, 12)), alignRight: true, bottom: true);
    }

    private void DrawTag(Graphics g, string text, Point anchor, bool alignRight, bool bottom)
    {
        Size size = TextRenderer.MeasureText(text, Fonts.SmallBold);
        int w = size.Width + Drawing.Scale(this, 16);
        int h = size.Height + Drawing.Scale(this, 8);
        int x = alignRight ? anchor.X - w : anchor.X;
        int y = bottom ? anchor.Y - h : anchor.Y;
        var r = new Rectangle(x, y, w, h);
        Drawing.FillPill(g, r, Color.FromArgb(235, 255, 255, 255));
        Drawing.CenterText(g, text, Fonts.SmallBold, Color.FromArgb(30, 31, 34), r);
    }
}
