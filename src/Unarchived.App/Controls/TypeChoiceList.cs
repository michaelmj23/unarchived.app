using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;

namespace Unarchived.App.Controls;

/// <summary>
/// "Choose for each" in Add photos: one row per photo with a small preview, the file name and the
/// three types as buttons. Drawn by hand (not one dropdown per photo) so a batch of hundreds opens
/// instantly; previews load in the background. Host it in a scrolling panel: its height grows with
/// the rows. Keyboard: Up/Down (or Tab order) moves between photos, Left/Right or L, P, S choose.
/// </summary>
public sealed class TypeChoiceList : Control, IThemedControl
{
    /// <summary>Size the previews are loaded at (small: these are the owner's originals, not copies).</summary>
    public const int PreviewSize = 160;

    private static readonly PhotoType[] TypeOrder = Enum.GetValues<PhotoType>();

    private readonly List<string> _paths = [];
    private readonly List<PhotoType> _types = [];
    private int _focus;
    private (int Row, int Type) _hover = (-1, -1);

    public TypeChoiceList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Font = Fonts.Body;
        AccessibleRole = AccessibleRole.List;
        AccessibleName = "Photo types";
    }

    /// <summary>Raised when a type is chosen (by click or key).</summary>
    public event EventHandler? TypeChanged;

    public int Count => _paths.Count;

    public IReadOnlyList<PhotoType> Types => _types;

    public int RowHeight => UiScale.Px(this, 60);

    public void SetPhotos(IReadOnlyList<string> paths, PhotoType type)
    {
        _paths.Clear();
        _paths.AddRange(paths);
        _types.Clear();
        _types.AddRange(paths.Select(_ => type));
        _focus = 0;
        Height = Math.Max(1, _paths.Count * RowHeight);
        Invalidate();
        UpdateAccessibleName();
    }

    /// <summary>Gives every photo the same type (the "Same type for all" choice, carried over).</summary>
    public void SetAll(PhotoType type)
    {
        for (int i = 0; i < _types.Count; i++)
            _types[i] = type;
        Invalidate();
        UpdateAccessibleName();
    }

    public void SetType(int index, PhotoType type)
    {
        if (index < 0 || index >= _types.Count || _types[index] == type)
            return;
        _types[index] = type;
        Invalidate(RowRect(index));
        UpdateAccessibleName();
        TypeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ApplyTheme(Palette palette) => Invalidate();

    // ---- Layout ----

    private Rectangle RowRect(int i) => new(0, i * RowHeight, Width, RowHeight);

    private Rectangle PreviewRect(int i)
    {
        Rectangle row = RowRect(i);
        int h = row.Height - UiScale.Px(this, 12);
        return new Rectangle(row.X, row.Y + UiScale.Px(this, 6), h * 4 / 3, h);
    }

    /// <summary>The three type buttons of a row, right-aligned.</summary>
    private Rectangle ButtonRect(int row, int type)
    {
        int w = UiScale.Px(this, 72), h = UiScale.Px(this, 28), gap = UiScale.Px(this, 4);
        Rectangle r = RowRect(row);
        int x = r.Right - (TypeOrder.Length - type) * (w + gap) + gap;
        return new Rectangle(x, r.Y + (r.Height - h) / 2, w, h);
    }

    private (int Row, int Type) HitTest(Point p)
    {
        int row = p.Y / Math.Max(1, RowHeight);
        if (row < 0 || row >= _paths.Count)
            return (-1, -1);
        for (int t = 0; t < TypeOrder.Length; t++)
        {
            if (ButtonRect(row, t).Contains(p))
                return (row, t);
        }
        return (row, -1);
    }

    // ---- Input ----

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var hit = HitTest(e.Location);
        if (hit != _hover)
        {
            _hover = hit;
            Cursor = hit.Type >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = (-1, -1);
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        var (row, type) = HitTest(e.Location);
        if (row >= 0)
        {
            MoveFocus(row);
            if (type >= 0)
                SetType(row, TypeOrder[type]);
        }
        base.OnMouseDown(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Up or Keys.Down or Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_paths.Count == 0)
            return;
        int current = Array.IndexOf(TypeOrder, _types[_focus]);
        switch (e.KeyCode)
        {
            case Keys.Up: MoveFocus(_focus - 1); break;
            case Keys.Down: MoveFocus(_focus + 1); break;
            case Keys.Left: SetType(_focus, TypeOrder[Math.Max(0, current - 1)]); break;
            case Keys.Right: SetType(_focus, TypeOrder[Math.Min(TypeOrder.Length - 1, current + 1)]); break;
            case Keys.L: SetType(_focus, PhotoType.Landscape); break;
            case Keys.P: SetType(_focus, PhotoType.Portrait); break;
            case Keys.S: SetType(_focus, PhotoType.Street); break;
            default: base.OnKeyDown(e); return;
        }
        e.Handled = true;
    }

    private void MoveFocus(int row)
    {
        row = Math.Clamp(row, 0, _paths.Count - 1);
        if (row == _focus)
            return;
        Invalidate(RowRect(_focus));
        _focus = row;
        Invalidate(RowRect(_focus));
        UpdateAccessibleName();
        ScrollRowIntoView(row);
    }

    /// <summary>Scrolls the panel this list sits in so the row is fully visible.</summary>
    private void ScrollRowIntoView(int row)
    {
        if (Parent is not ScrollableControl { AutoScroll: true } scroller)
            return;
        Rectangle r = RowRect(row);
        int top = Top + r.Y; // where the row is now, relative to the visible area
        int scrolled = -scroller.AutoScrollPosition.Y;
        if (top < 0)
            scroller.AutoScrollPosition = new Point(0, scrolled + top);
        else if (top + r.Height > scroller.ClientSize.Height)
            scroller.AutoScrollPosition = new Point(0, scrolled + top + r.Height - scroller.ClientSize.Height);
    }

    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }

    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    private void UpdateAccessibleName()
    {
        if (_paths.Count == 0)
            return;
        AccessibleDescription = $"{PhotoRules.GetFileName(_paths[_focus])}: {_types[_focus]} ({_focus + 1} of {_paths.Count}). Left and right change the type.";
    }

    // ---- Painting ----

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);
        int first = Math.Max(0, e.ClipRectangle.Top / Math.Max(1, RowHeight));
        int last = Math.Min(_paths.Count - 1, e.ClipRectangle.Bottom / Math.Max(1, RowHeight));

        for (int i = first; i <= last; i++)
        {
            Rectangle row = RowRect(i);
            if (Focused && ShowFocusCues && i == _focus)
                Drawing.FillPill(g, Rectangle.Inflate(row, 0, -2), p.SurfaceAlt, radius: UiScale.Px(this, 8));
            else if (i > 0)
                using (var pen = new Pen(p.Border))
                    g.DrawLine(pen, row.X, row.Y, row.Right, row.Y);

            Rectangle preview = PreviewRect(i);
            Image? image = ImageCache.GetOrQueue(_paths[i], PreviewSize, this, out bool loading);
            PhotoPainter.Draw(g, preview, image, 0, p.SurfaceAlt, UiScale.Px(this, 6), loading ? "" : "?");

            int nameX = preview.Right + UiScale.Px(this, 10);
            var name = new Rectangle(nameX, row.Y, ButtonRect(i, 0).X - nameX - UiScale.Px(this, 6), row.Height);
            TextRenderer.DrawText(g, PhotoRules.GetFileName(_paths[i]), Fonts.Small, name, p.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

            for (int t = 0; t < TypeOrder.Length; t++)
            {
                Rectangle b = ButtonRect(i, t);
                bool chosen = _types[i] == TypeOrder[t];
                bool hover = _hover == (i, t);
                Color fill = chosen ? p.Accent : hover ? p.SurfaceAlt : p.Surface;
                Drawing.FillPill(g, b, fill, chosen ? null : p.Border);
                Drawing.CenterText(g, TypeOrder[t].ToString(), Fonts.Small, chosen ? Color.White : p.Text, b);
            }
        }
    }
}
