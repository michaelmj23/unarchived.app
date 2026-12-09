using Unarchived.App.Controls;
using Unarchived.App.Imaging;
using Unarchived.Core.Models;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>
/// Full-screen photo viewer: black background, the photo fitted in a 4:3 frame with its saved
/// rotation. Left/right buttons and arrow keys move through the exhibit; Esc closes. Fit only, no zoom.
/// </summary>
public sealed class PhotoViewerForm : Form
{
    private readonly string _exhibitName;
    private readonly SlideshowPlayer<Photo> _player;
    private readonly Func<Photo, bool> _isMissing;
    private Rectangle _prev, _next, _close;
    private int _hover;

    public PhotoViewerForm(string exhibitName, IReadOnlyList<Photo> photos, int startIndex, Func<Photo, bool> isMissing)
    {
        _exhibitName = exhibitName;
        _player = new SlideshowPlayer<Photo>(photos);
        _player.GoTo(startIndex);
        _isMissing = isMissing;

        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Text = "Photo viewer";
        FormBorderStyle = FormBorderStyle.None;
        WindowState = FormWindowState.Maximized;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.FromArgb(14, 14, 16);
        KeyPreview = true;
        AccessibleName = "Photo viewer";
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        switch (e.KeyCode)
        {
            case Keys.Escape:
                Close();
                break;
            case Keys.Left:
                Step(() => _player.Previous());
                break;
            case Keys.Right:
                Step(() => _player.Next());
                break;
        }
        base.OnKeyDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hover = _prev.Contains(e.Location) ? 1 : _next.Contains(e.Location) ? 2 : _close.Contains(e.Location) ? 3 : 0;
        if (hover != _hover)
        {
            _hover = hover;
            Cursor = hover > 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (_close.Contains(e.Location))
            Close();
        else if (_prev.Contains(e.Location))
            Step(() => _player.Previous());
        else if (_next.Contains(e.Location))
            Step(() => _player.Next());
        Invalidate();
        base.OnMouseClick(e);
    }

    private Theming.Animated? _fade;
    private Photo? _fromPhoto;

    private Theming.Animated Fade => _fade ??= new Theming.Animated(this, 1f);

    /// <summary>Moves to another photo, fading from the one on screen.</summary>
    private void Step(Action move)
    {
        Photo? before = _player.Current;
        move();
        if (!ReferenceEquals(before, _player.Current))
        {
            _fromPhoto = before;
            Fade.Set(0f);
            Fade.To(1f, Theming.Motion.Normal, () => _fromPhoto = null);
        }
        ImageCache.PrefetchAround(_player);
        Invalidate();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ImageCache.PrefetchAround(_player);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        Drawing.Smooth(g);
        int u = Theming.UiScale.Px(this, 1);
        Color text = Color.FromArgb(235, 235, 238);
        Color muted = Color.FromArgb(160, 160, 168);

        // Header.
        Photo? photo = _player.Current;
        string header = photo is null ? _exhibitName : $"{photo.Title}  |  {_exhibitName}  |  {_player.PositionText}";
        TextRenderer.DrawText(g, header, Theming.Fonts.Body, new Rectangle(40 * u, 24 * u, Width - 300 * u, 30 * u), text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        _close = new Rectangle(Width - 60 * u, 22 * u, 34 * u, 34 * u);
        TextRenderer.DrawText(g, "Esc to close", Theming.Fonts.Small, new Rectangle(_close.X - 110 * u, _close.Y, 100 * u, _close.Height), muted,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        DrawRoundButton(g, _close, "✕", _hover == 3);

        // Photo.
        var area = new Rectangle(120 * u, 80 * u, Width - 240 * u, Height - 140 * u);
        Rectangle frame = PhotoPainter.FourByThree(area);
        Image? image = photo is null || _isMissing(photo) ? null : ImageCache.Get(photo.FilePath, ImageCache.Display);
        bool fading = _fromPhoto is not null && Fade.Value < 1f;
        if (fading)
        {
            Image? fromImage = _isMissing(_fromPhoto!) ? null : ImageCache.Get(_fromPhoto!.FilePath, ImageCache.Display);
            PhotoPainter.Draw(g, frame, fromImage, _fromPhoto!.Rotation, Color.FromArgb(24, 24, 27), 8 * u);
        }
        PhotoPainter.Draw(g, frame, image, photo?.Rotation ?? 0, Color.FromArgb(24, 24, 27), 8 * u,
            photo is null ? "No photos" : "File not found", opacity: fading ? Fade.Value : 1f);

        // Arrows.
        int size = 48 * u;
        _prev = new Rectangle(40 * u, Height / 2 - size / 2, size, size);
        _next = new Rectangle(Width - 40 * u - size, Height / 2 - size / 2, size, size);
        if (_player.Count > 1)
        {
            DrawRoundButton(g, _prev, "‹", _hover == 1);
            DrawRoundButton(g, _next, "›", _hover == 2);
        }
        else
        {
            _prev = _next = Rectangle.Empty;
        }
    }

    private static void DrawRoundButton(Graphics g, Rectangle r, string glyph, bool hover)
    {
        using var brush = new SolidBrush(hover ? Color.FromArgb(80, 80, 88) : Color.FromArgb(52, 52, 58));
        g.FillEllipse(brush, r);
        using var font = new Font("Segoe UI", r.Height * 0.42f, GraphicsUnit.Pixel);
        Drawing.CenterText(g, glyph, font, Color.White, r);
    }
}
