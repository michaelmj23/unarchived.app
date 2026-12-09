using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Services;

namespace Unarchived.App.Controls;

/// <summary>
/// The Profile's "Best work": ranked 4:3 tiles with the heart count, title and exhibit, up to five a
/// row. Clicking a tile (or Enter on the selected one) raises <see cref="ItemOpened"/>.
/// </summary>
public sealed class BestWorkGrid : Control, IThemedControl
{
    private const int MinTileWidth = 170;
    private const int Gap = 16;
    private const int MaxColumns = 5;

    private IReadOnlyList<BestWorkItem> _items = [];
    private int _hover = -1;
    private int _selected = -1;

    public BestWorkGrid()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.List;
        AccessibleName = "Best work";
    }

    /// <summary>The index of the tile that was opened.</summary>
    public event EventHandler<int>? ItemOpened;

    public void SetItems(IReadOnlyList<BestWorkItem> items)
    {
        _items = items;
        _selected = Math.Min(_selected, items.Count - 1);
        UpdateHeight();
        Invalidate();
    }

    public void ApplyTheme(Palette palette) => Invalidate();

    // ---- Layout ----

    private int GapPx => UiScale.Px(this, Gap);

    private int Columns => Math.Clamp((Width + GapPx) / (UiScale.Px(this, MinTileWidth) + GapPx), 1, MaxColumns);

    private int TileWidth => (Width - (Columns - 1) * GapPx) / Columns;

    private int ImageHeight => TileWidth * 3 / 4;

    private int TileHeight => ImageHeight + UiScale.Px(this, 50);

    private Rectangle TileRect(int i) =>
        new(i % Columns * (TileWidth + GapPx), i / Columns * (TileHeight + GapPx), TileWidth, TileHeight);

    private void UpdateHeight()
    {
        int rows = (_items.Count + Columns - 1) / Columns;
        int height = rows == 0 ? 0 : rows * TileHeight + (rows - 1) * GapPx;
        if (Height != height)
            Height = height;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateHeight();
    }

    private int IndexAt(Point p)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (TileRect(i).Contains(p))
                return i;
        }
        return -1;
    }

    // ---- Input ----

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hover = IndexAt(e.Location);
        if (hover != _hover)
        {
            _hover = hover;
            Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        Focus();
        int i = IndexAt(e.Location);
        if (i >= 0)
        {
            _selected = i;
            ItemOpened?.Invoke(this, i);
        }
        base.OnMouseClick(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_items.Count == 0)
            return;
        int step = e.KeyCode switch { Keys.Left => -1, Keys.Right => 1, Keys.Up => -Columns, Keys.Down => Columns, _ => 0 };
        if (step != 0)
        {
            _selected = Math.Clamp(Math.Max(0, _selected) + (_selected < 0 ? 0 : step), 0, _items.Count - 1);
            Invalidate();
            e.Handled = true;
        }
        else if (e.KeyCode is Keys.Enter or Keys.Space && _selected >= 0)
        {
            ItemOpened?.Invoke(this, _selected);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        if (_selected < 0 && _items.Count > 0)
            _selected = 0;
        Invalidate();
        base.OnGotFocus(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    // ---- Painting ----

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);
        int radius = UiScale.Px(this, 10);

        for (int i = 0; i < _items.Count; i++)
        {
            Rectangle tile = TileRect(i);
            if (!e.ClipRectangle.IntersectsWith(tile))
                continue;
            BestWorkItem item = _items[i];
            var image = new Rectangle(tile.X, tile.Y, tile.Width, ImageHeight);
            Image? picture = ImageCache.GetOrQueue(item.Photo.FilePath, ImageCache.Thumbnail, this, out bool loading);
            PhotoPainter.Draw(g, image, picture, item.Photo.Rotation, p.SurfaceAlt, radius, loading ? "" : "File not found");

            // Rank badge and heart count on the image.
            int b = UiScale.Px(this, 26);
            var badge = new Rectangle(image.X + UiScale.Px(this, 8), image.Y + UiScale.Px(this, 8), b, b);
            using (var white = new SolidBrush(Color.FromArgb(240, 255, 255, 255)))
                g.FillEllipse(white, badge);
            Drawing.CenterText(g, (i + 1).ToString(), Fonts.SmallBold, Color.FromArgb(30, 31, 34), badge);

            string hearts = $"❤ {item.Photo.Hearts.Count}";
            Size hs = TextRenderer.MeasureText(hearts, Fonts.SmallBold);
            var pill = new Rectangle(image.Right - hs.Width - UiScale.Px(this, 24), image.Bottom - hs.Height - UiScale.Px(this, 16), hs.Width + UiScale.Px(this, 16), hs.Height + UiScale.Px(this, 8));
            Drawing.FillPill(g, pill, Color.FromArgb(240, 255, 255, 255));
            Drawing.CenterText(g, hearts, Fonts.SmallBold, Color.FromArgb(214, 54, 64), pill);

            // Title and exhibit under the image.
            int y = image.Bottom + UiScale.Px(this, 6);
            TextRenderer.DrawText(g, item.Photo.Title, Fonts.Label, new Rectangle(tile.X + 2, y, tile.Width - 4, UiScale.Px(this, 22)), p.Text,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            TextRenderer.DrawText(g, item.Exhibit.Name, Fonts.Small, new Rectangle(tile.X + 2, y + UiScale.Px(this, 22), tile.Width - 4, UiScale.Px(this, 18)), p.MutedText,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

            bool focused = Focused && ShowFocusCues && i == _selected;
            if (focused || i == _hover)
            {
                using var pen = new Pen(focused ? p.Accent : p.MutedText, focused ? 2f : 1.25f);
                using var path = Drawing.RoundedRect(Rectangle.Inflate(image, 2, 2), radius + 2);
                g.DrawPath(pen, path);
            }
        }
    }
}
