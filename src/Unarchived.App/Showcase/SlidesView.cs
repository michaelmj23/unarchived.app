using Unarchived.App.Controls;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Services;

namespace Unarchived.App.Showcase;

/// <summary>
/// The Showcase slides: progress bar, "Exhibit | 4 / 12", the photo in a 4:3 frame, caption card,
/// heart button (Exhibit mode with Visitor favorites on), previous/next arrows, and a filmstrip.
/// Plays one exhibit or every exhibit ("Showcase everything"); colors, captions and hearts follow
/// the exhibit of the photo on screen.
/// </summary>
public sealed class SlidesView : Control
{
    private readonly GalleryService _service;
    private readonly SlideshowPlayer<Photo> _player;
    private readonly Func<Photo?, Exhibit?> _exhibitOf;
    private readonly string? _title;
    private readonly Dictionary<Exhibit, ShowcaseColors> _colors = [];
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 200 };
    private Rectangle _prev, _next, _heart, _close;
    private readonly List<Rectangle> _film = [];
    private int _hover = -1;
    private string? _toast;
    private DateTime _toastUntil;

    /// <param name="exhibitOf">The exhibit each photo belongs to.</param>
    /// <param name="title">"All exhibits" for Showcase everything; null for a single exhibit.</param>
    public SlidesView(GalleryService service, SlideshowPlayer<Photo> player, Func<Photo?, Exhibit?> exhibitOf, string? title = null)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        _service = service;
        _player = player;
        _exhibitOf = exhibitOf;
        _title = title;
        TabStop = true;
        AccessibleRole = AccessibleRole.Graphic;
        _tick.Tick += (_, _) =>
        {
            // Redraw while the heart cooldown or a message is counting down.
            if (_service.HeartCooldownRemaining is not null || _toast is not null)
                Invalidate();
        };
        _tick.Start();
        Disposed += (_, _) => _tick.Dispose();
        UpdateAccessibleName();
    }

    /// <summary>Next was pressed on the last photo.</summary>
    public event EventHandler? PastEnd;

    public event EventHandler? CloseRequested;

    public bool HeartsAvailable => !_service.IsOwnerMode && _exhibitOf(_player.Current)?.VisitorFavorites == true;

    public SlideshowPlayer<Photo> Player => _player;

    /// <summary>Shows "Playing by itself" with how to take over (the attract loop).</summary>
    public bool AutoplayHint { get; set; }

    /// <summary>The colors for a photo's exhibit (theme accent; ambient backdrop or theme background).</summary>
    public ShowcaseColors ColorsFor(Photo? photo)
    {
        Exhibit? exhibit = _exhibitOf(photo);
        if (exhibit is null)
            return new ShowcaseColors(ExhibitTheme.Default, ambientBackdrop: false);
        if (!_colors.TryGetValue(exhibit, out ShowcaseColors? colors))
        {
            colors = new ShowcaseColors(_service.ResolveTheme(exhibit), exhibit.AmbientBackdrop);
            _colors[exhibit] = colors;
        }
        return colors;
    }

    /// <summary>Back to the first photo (the self-playing showcase loops).</summary>
    public void Restart() => Step(() => _player.Restart());

    public void Next()
    {
        if (_player.IsAtLast)
        {
            PastEnd?.Invoke(this, EventArgs.Empty);
            return;
        }
        Step(() => _player.Next());
    }

    public void Previous() => Step(() => _player.Previous());

    public void ShowLast() => Step(() => _player.GoTo(_player.Count - 1));

    /// <summary>Goes straight to a photo, without a fade (the start screen fades to the slides itself).</summary>
    public void JumpTo(int index)
    {
        _player.GoTo(index);
        Changed();
    }

    /// <summary>Hearts the current photo (Exhibit mode only; the service enforces every rule).</summary>
    public void Heart()
    {
        if (!HeartsAvailable || _player.Current is not Photo photo)
            return;
        try
        {
            _service.AddHeart(photo);
        }
        catch (Core.Rules.RuleViolationException ex)
        {
            ShowToast(ex.Message);
        }
        Invalidate();
    }

    // ---- Cross-fade between photos ----

    private Animated? _fade;
    private Photo? _fromPhoto;
    private Color _fromBackground;
    private int _fromIndex;

    private Animated Fade => _fade ??= new Animated(this, 1f);

    /// <summary>Moves to another photo, fading from the one on screen (and its background) to the new one.</summary>
    private void Step(Action move)
    {
        Photo? before = _player.Current;
        Color background = CurrentBackground;
        int index = _player.Index;
        move();
        if (!ReferenceEquals(before, _player.Current))
        {
            _fromPhoto = before;
            _fromBackground = background;
            _fromIndex = index;
            Fade.Set(0f);
            Fade.To(1f, Motion.Slow, () => _fromPhoto = null);
        }
        Changed();
    }

    private void Changed()
    {
        ImageCache.PrefetchAround(_player);
        UpdateAccessibleName();
        Invalidate();
        Parent?.Invalidate();
        BackgroundChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The background color changes with the photo when Ambient backdrop is on.</summary>
    public event EventHandler? BackgroundChanged;

    public Color CurrentBackground => ColorsFor(_player.Current).BackgroundFor(_player.Current);

    private void UpdateAccessibleName()
    {
        Photo? p = _player.Current;
        AccessibleName = p is null ? "Showcase" : $"{p.Title}, photo {_player.PositionText}";
    }

    private void ShowToast(string message)
    {
        _toast = message;
        _toastUntil = DateTime.Now.AddSeconds(2.5);
    }

    // ---- Input ----

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hover = _prev.Contains(e.Location) ? 1 : _next.Contains(e.Location) ? 2 : _heart.Contains(e.Location) ? 3
            : _close.Contains(e.Location) ? 4 : _film.FindIndex(r => r.Contains(e.Location)) is int f and >= 0 ? 10 + f : -1;
        if (hover != _hover)
        {
            _hover = hover;
            Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        Focus();
        if (_prev.Contains(e.Location))
            Previous();
        else if (_next.Contains(e.Location))
            Next();
        else if (_heart.Contains(e.Location))
            Heart();
        else if (_close.Contains(e.Location))
            CloseRequested?.Invoke(this, EventArgs.Empty);
        else if (_film.FindIndex(r => r.Contains(e.Location)) is int i and >= 0)
        {
            Step(() => _player.GoTo(i));
        }
        base.OnMouseClick(e);
    }

    // ---- Painting ----

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Photo? photo = _player.Current;
        Exhibit? exhibit = _exhibitOf(photo);
        ShowcaseColors colors = ColorsFor(photo);
        float fade = Fade.Value;
        bool fading = _fromPhoto is not null && fade < 1f;
        Color bg = colors.BackgroundFor(photo);
        if (fading)
            bg = Palette.Mix(_fromBackground, bg, fade);
        Color text = ShowcaseColors.TextOn(bg);
        Color muted = ShowcaseColors.MutedOn(bg);
        Color accent = colors.VisibleAccentOn(bg);
        g.Clear(bg);
        Drawing.Smooth(g);
        int u = Theming.UiScale.Px(this, 1);
        int margin = 48 * u;

        // Progress bar: one segment per photo, up to the current one highlighted.
        int count = Math.Max(1, _player.Count);
        int gap = count > 40 ? 2 * u : 6 * u;
        float seg = (Width - margin * 2 - gap * (count - 1)) / (float)count;
        for (int i = 0; i < count; i++)
        {
            var r = new RectangleF(margin + i * (seg + gap), 18 * u, seg, 4 * u);
            Color off = Palette.Mix(bg, text, 0.22);
            bool forward = !fading || _fromIndex < _player.Index;
            if (i == _player.Index && fading && forward && i > _fromIndex)
            {
                // The new segment fills from left to right as the photo fades in.
                Drawing.FillPill(g, r, off);
                if (fade > 0.02f)
                    Drawing.FillPill(g, new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * fade), r.Height), accent);
                continue;
            }
            Drawing.FillPill(g, r, i <= _player.Index ? accent : off);
        }

        // Header.
        string header = _title is null
            ? $"{exhibit?.Name}  |  {_player.PositionText}"
            : $"{_title}  \u00B7  {exhibit?.Name}  |  {_player.PositionText}";
        TextRenderer.DrawText(g, header, Fonts.Body,
            new Rectangle(margin, 32 * u, Width / 2, 26 * u), text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        _close = new Rectangle(Width - margin - 30 * u, 30 * u, 30 * u, 30 * u);
        TextRenderer.DrawText(g, "Esc to exit", Fonts.Small, new Rectangle(_close.X - 110 * u, _close.Y, 100 * u, _close.Height), muted,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        RoundGlyph(g, _close, "✕", _hover == 4, text, bg);

        if (AutoplayHint)
        {
            const string hint = "Playing by itself  ·  Press any key or click to take over";
            Size size = TextRenderer.MeasureText(hint, Fonts.Small);
            var pill = new Rectangle((Width - size.Width) / 2 - 14 * u, 30 * u, size.Width + 28 * u, size.Height + 10 * u);
            Drawing.FillPill(g, pill, Palette.Mix(bg, text, 0.12));
            Drawing.CenterText(g, hint, Fonts.Small, text, pill);
        }

        // Photo.
        int filmHeight = 92 * u;
        var area = new Rectangle(margin + 90 * u, 76 * u, Width - (margin + 90 * u) * 2, Height - 76 * u - filmHeight - 40 * u);
        Rectangle frame = PhotoPainter.FourByThree(area);
        Image? image = photo is null ? null : ImageCache.Get(photo.FilePath, ImageCache.Display);
        Color frameColor = Palette.Mix(bg, Color.Black, 0.15);
        if (fading)
        {
            Image? fromImage = ImageCache.Get(_fromPhoto!.FilePath, ImageCache.Display);
            PhotoPainter.Draw(g, frame, fromImage, _fromPhoto.Rotation, frameColor, 14 * u);
        }
        PhotoPainter.Draw(g, frame, image, photo?.Rotation ?? 0, frameColor, 14 * u, opacity: fading ? fade : 1f);

        // Arrows.
        int arrow = 48 * u;
        _prev = new Rectangle(frame.X - arrow - 36 * u, frame.Y + frame.Height / 2 - arrow / 2, arrow, arrow);
        _next = new Rectangle(frame.Right + 36 * u, _prev.Y, arrow, arrow);
        RoundGlyph(g, _prev, "‹", _hover == 1, text, bg);
        RoundGlyph(g, _next, "›", _hover == 2, text, bg);

        // Caption card.
        if (photo is not null && exhibit?.ShowCaptions == true)
        {
            string caption = photo.GetCaptionText();
            Size titleSize = TextRenderer.MeasureText(photo.Title, Fonts.Label);
            Size capSize = caption.Length == 0 ? Size.Empty : TextRenderer.MeasureText(caption, Fonts.Small);
            int w = Math.Min(frame.Width / 2, Math.Max(titleSize.Width, capSize.Width) + 36 * u);
            int h = 18 * u + titleSize.Height + (caption.Length == 0 ? 0 : capSize.Height + 4 * u);
            var card = new Rectangle(frame.X + 16 * u, frame.Bottom - h - 16 * u, w, h);
            Drawing.FillPill(g, card, Color.FromArgb(245, 255, 255, 255), radius: 12 * u);
            TextRenderer.DrawText(g, photo.Title, Fonts.Label, new Rectangle(card.X + 16 * u, card.Y + 9 * u, card.Width - 24 * u, titleSize.Height),
                Color.FromArgb(30, 31, 34), TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            if (caption.Length > 0)
            {
                TextRenderer.DrawText(g, caption, Fonts.Small, new Rectangle(card.X + 16 * u, card.Y + 13 * u + titleSize.Height, card.Width - 24 * u, capSize.Height),
                    Color.FromArgb(100, 100, 106), TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            }
        }

        // Heart button: Exhibit mode with Visitor favorites on. Never in Owner mode.
        _heart = Rectangle.Empty;
        if (photo is not null && HeartsAvailable)
        {
            TimeSpan? cooldown = _service.HeartCooldownRemaining;
            string label = cooldown is TimeSpan left
                ? $"❤ {photo.Hearts.Count}  ·  {Math.Ceiling(left.TotalSeconds):0}s"
                : $"❤ {photo.Hearts.Count}";
            Size size = TextRenderer.MeasureText(label, Fonts.Label);
            _heart = new Rectangle(frame.Right - size.Width - 52 * u, frame.Bottom - 56 * u, size.Width + 36 * u, 40 * u);
            Color fill = cooldown is null ? Color.White : Color.FromArgb(225, 230, 230, 232);
            if (_hover == 3 && cooldown is null)
                fill = Color.FromArgb(255, 244, 244, 246);
            Drawing.FillPill(g, _heart, fill);
            TextRenderer.DrawText(g, label, Fonts.Label, _heart, cooldown is null ? Color.FromArgb(214, 54, 64) : Color.FromArgb(130, 130, 136),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (Focused && ShowFocusCues)
            {
                using var pen = new Pen(accent, 2f);
                using var path = Drawing.RoundedRect(Rectangle.Inflate(_heart, 3, 3), (_heart.Height + 6) / 2);
                g.DrawPath(pen, path);
            }
        }

        // Toast for refused hearts ("Wait a moment before hearting again.").
        if (_toast is not null)
        {
            if (DateTime.Now > _toastUntil)
            {
                _toast = null;
            }
            else
            {
                Size size = TextRenderer.MeasureText(_toast, Fonts.Body);
                var r = new Rectangle(frame.X + (frame.Width - size.Width - 32 * u) / 2, frame.Y + 16 * u, size.Width + 32 * u, size.Height + 16 * u);
                Drawing.FillPill(g, r, Color.FromArgb(235, 30, 31, 34));
                Drawing.CenterText(g, _toast, Fonts.Body, Color.White, r);
            }
        }

        DrawFilmstrip(g, new Rectangle(margin, Height - filmHeight - 16 * u, Width - margin * 2, filmHeight), accent, bg);
    }

    private void DrawFilmstrip(Graphics g, Rectangle area, Color accent, Color bg)
    {
        _film.Clear();
        int u = Theming.UiScale.Px(this, 1);
        int h = area.Height - 12 * u;
        int w = h * 4 / 3;
        int gap = 12 * u;
        int perRow = Math.Max(1, (area.Width + gap) / (w + gap));
        // Keep the current photo in view: start the strip so it is centered where possible.
        int first = Math.Clamp(_player.Index - perRow / 2, 0, Math.Max(0, _player.Count - perRow));
        int shown = Math.Min(perRow, _player.Count - first);
        int total = shown * w + (shown - 1) * gap;
        int x = area.X + (area.Width - total) / 2;

        for (int i = 0; i < _player.Count; i++)
        {
            if (i < first || i >= first + shown)
            {
                _film.Add(Rectangle.Empty);
                continue;
            }
            var r = new Rectangle(x + (i - first) * (w + gap), area.Y + 6 * u, w, h);
            _film.Add(r);
            Photo p = _player.Items[i];
            Image? thumb = ImageCache.GetOrQueue(p.FilePath, ImageCache.Thumbnail, this, out bool loading);
            PhotoPainter.Draw(g, r, thumb, p.Rotation, Palette.Mix(bg, Color.Black, 0.15), 8 * u, loading ? "" : "File not found");
            bool selected = i == _player.Index;
            if (selected || _hover == 10 + i)
            {
                using var pen = new Pen(selected ? accent : ShowcaseColors.MutedOn(bg), selected ? 3f * u : 1.5f * u);
                using var path = Drawing.RoundedRect(Rectangle.Inflate(r, 2 * u, 2 * u), 10 * u);
                g.DrawPath(pen, path);
            }
        }
    }

    private static void RoundGlyph(Graphics g, Rectangle r, string glyph, bool hover, Color text, Color bg)
    {
        using var brush = new SolidBrush(Palette.Mix(bg, text, hover ? 0.28 : 0.14));
        g.FillEllipse(brush, r);
        using var font = new Font("Segoe UI", r.Height * 0.42f, GraphicsUnit.Pixel);
        Drawing.CenterText(g, glyph, font, text, r);
    }
}
