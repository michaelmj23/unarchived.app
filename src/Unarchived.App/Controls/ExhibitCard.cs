using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Services;

namespace Unarchived.App.Controls;

/// <summary>
/// A Home card: 4:3 cover, exhibit name, "N photos | N hearts", up to three tags, and a Start
/// showcase button. Home cards are not themed by the exhibit's theme.
/// </summary>
public sealed class ExhibitCard : Control, IThemedControl
{
    private const int Pad = 12;
    private readonly PillButton _start;
    private ExhibitSummary _summary;
    private Animated? _hoverFade;

    private Animated HoverFade => _hoverFade ??= new Animated(this);

    public ExhibitCard(ExhibitSummary summary)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
        Font = Fonts.Body;
        Margin = new Padding(0, 0, 20, 20);
        _summary = summary;

        _start = new PillButton { Text = "Start showcase", Style = PillStyle.Primary, Height = 34 };
        _start.Click += (_, _) => StartShowcaseClicked?.Invoke(this, EventArgs.Empty);
        Controls.Add(_start);
        Update(summary);
    }

    /// <summary>The card body was clicked or Enter was pressed.</summary>
    public event EventHandler? Opened;

    public event EventHandler? StartShowcaseClicked;

    public ExhibitSummary Summary => _summary;

    public void Update(ExhibitSummary summary)
    {
        _summary = summary;
        AccessibleName = $"{summary.Exhibit.Name}, {summary.CountsText}";
        _start.Enabled = summary.CanShowcase;
        DisabledTips.Set(_start, summary.ShowcaseBlockedReason);
        Invalidate();
    }

    /// <summary>Sets the width and works out the height from the 4:3 cover.</summary>
    public void SetWidth(int width)
    {
        int pad = Drawing.Scale(this, Pad);
        int cover = (width - pad * 2) * 3 / 4;
        int text = Drawing.Scale(this, 24) + Drawing.Scale(this, 20) + Drawing.Scale(this, 30);
        int button = Drawing.Scale(this, 34);
        Size = new Size(width, pad + cover + Drawing.Scale(this, 10) + text + button + pad);
        _start.SetBounds(pad, Height - pad - button, width - pad * 2, button);
    }

    public void ApplyTheme(Palette palette) => Invalidate();

    protected override void OnMouseEnter(EventArgs e)
    {
        HoverFade.To(1f, Motion.Fast);
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        HoverFade.To(0f, Motion.Fast);
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        Focus();
        if (e.Button == MouseButtons.Left)
            Opened?.Invoke(this, EventArgs.Empty);
        base.OnMouseClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter)
        {
            Opened?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
        else if ((e.KeyCode == Keys.Apps || (e.KeyCode == Keys.F10 && e.Shift)) && ContextMenuStrip is not null)
        {
            ContextMenuStrip.Show(this, new Point(Width / 2, Height / 3));
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);

        int pad = Drawing.Scale(this, Pad);
        var card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color border = Focused && ShowFocusCues ? p.Accent : Palette.Mix(p.Border, p.MutedText, HoverFade.Value);
        Drawing.FillPill(g, card, p.Surface, border, Drawing.Scale(this, 14));

        var cover = new Rectangle(pad, pad, Width - pad * 2, (Width - pad * 2) * 3 / 4);
        var photo = _summary.CoverPhoto;
        bool loading = false;
        Image? image = photo is null ? null : ImageCache.GetOrQueue(photo.FilePath, ImageCache.Thumbnail, this, out loading);
        PhotoPainter.Draw(g, cover, image, photo?.Rotation ?? 0, p.SurfaceAlt, Drawing.Scale(this, 10),
            loading ? "" : _summary.PhotoCount == 0 ? "No photos yet" : "File not found");

        int y = cover.Bottom + Drawing.Scale(this, 10);
        var nameRect = new Rectangle(pad, y, Width - pad * 2, Drawing.Scale(this, 24));
        TextRenderer.DrawText(g, _summary.Exhibit.Name, Fonts.Label, nameRect, p.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        y = nameRect.Bottom;

        // Owner mode counts include missing photos, so say how many are missing; visitors never see them.
        bool countsIncludeMissing = _summary.PhotoCount == _summary.Exhibit.Photos.Count;
        string counts = _summary.CountsText
            + (_summary.MissingCount > 0 && countsIncludeMissing ? $" | {_summary.MissingCount} not found" : "");
        TextRenderer.DrawText(g, counts, Fonts.Small, new Rectangle(pad, y, Width - pad * 2, Drawing.Scale(this, 20)), p.MutedText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        y += Drawing.Scale(this, 22);

        int x = pad;
        foreach (string tag in _summary.TopTags)
        {
            string text = "#" + tag;
            Size size = TextRenderer.MeasureText(text, Fonts.Small);
            var chip = new Rectangle(x, y, size.Width + Drawing.Scale(this, 14), size.Height + Drawing.Scale(this, 6));
            if (chip.Right > Width - pad)
                break;
            Drawing.FillPill(g, chip, p.Selection, p.Accent);
            Drawing.CenterText(g, text, Fonts.Small, p.SelectionText, chip);
            x = chip.Right + Drawing.Scale(this, 6);
        }
    }
}
