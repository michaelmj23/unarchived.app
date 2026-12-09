using System.Drawing.Drawing2D;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;

namespace Unarchived.App.Controls;

/// <summary>
/// The Exhibit editor's photo grid: numbered 4:3 thumbnails, drag to reorder, a remove button on
/// each tile, "File not found" with Relink for missing files, and a "Drop photos here" tile at the end
/// that accepts files from Explorer or opens the file picker. Keyboard: arrows select, Enter opens,
/// Delete removes, Ctrl+Left/Right moves.
/// </summary>
public sealed class PhotoGrid : Control, IThemedControl
{
    private const int TileWidth = 176;
    private const int Gap = 16;
    private const int DragThreshold = 6;

    private IReadOnlyList<Photo> _photos = [];
    private Func<Photo, bool> _isMissing = _ => false;
    private int _hover = -1;
    private int _selected = -1;
    private int _pressIndex = -1;
    private Point _pressPoint;
    private bool _dragging;
    private int _dropTarget = -1;
    private bool _fileDragOver;

    public PhotoGrid()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        AllowDrop = true;
        Font = Fonts.Body;
        AccessibleRole = AccessibleRole.List;
        AccessibleName = "Photos in this exhibit";
    }

    public event EventHandler<Photo>? PhotoOpened;
    public event EventHandler<Photo>? RemoveRequested;
    public event EventHandler<Photo>? RelinkRequested;
    public event EventHandler<(int From, int To)>? MoveRequested;
    public event EventHandler? AddRequested;
    public event EventHandler<string[]>? FilesDropped;

    public void SetPhotos(IReadOnlyList<Photo> photos, Func<Photo, bool> isMissing)
    {
        _photos = photos;
        _isMissing = isMissing;
        if (_selected >= _photos.Count)
            _selected = _photos.Count - 1;
        UpdateHeight();
        Invalidate();
    }

    public void ApplyTheme(Palette palette) => Invalidate();

    // ---- Layout ----

    private int TileW => Theming.UiScale.Px(this, TileWidth);
    private int TileH => TileW * 3 / 4;
    private int GapPx => Theming.UiScale.Px(this, Gap);
    private int Columns => Math.Max(1, (Width + GapPx) / (TileW + GapPx));
    private int TileCount => _photos.Count + 1; // + the drop tile

    private Rectangle TileRect(int index)
    {
        int col = index % Columns, row = index / Columns;
        return new Rectangle(col * (TileW + GapPx), row * (TileH + GapPx), TileW, TileH);
    }

    private Rectangle RemoveRect(Rectangle tile)
    {
        int s = Theming.UiScale.Px(this, 26);
        return new Rectangle(tile.Right - s - Theming.UiScale.Px(this, 8), tile.Y + Theming.UiScale.Px(this, 8), s, s);
    }

    private Rectangle RelinkRect(Rectangle tile)
    {
        int w = Theming.UiScale.Px(this, 74), h = Theming.UiScale.Px(this, 28);
        return new Rectangle(tile.X + (tile.Width - w) / 2, tile.Bottom - h - Theming.UiScale.Px(this, 12), w, h);
    }

    private int IndexAt(Point p)
    {
        for (int i = 0; i < TileCount; i++)
        {
            if (TileRect(i).Contains(p))
                return i;
        }
        return -1;
    }

    private void UpdateHeight()
    {
        int rows = (TileCount + Columns - 1) / Columns;
        Height = rows * (TileH + GapPx);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateHeight();
    }

    // ---- Mouse ----

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressIndex >= 0 && _pressIndex < _photos.Count && e.Button == MouseButtons.Left)
        {
            if (!_dragging && (Math.Abs(e.X - _pressPoint.X) > DragThreshold || Math.Abs(e.Y - _pressPoint.Y) > DragThreshold))
                _dragging = true;
            if (_dragging)
            {
                int target = IndexAt(e.Location);
                _dropTarget = target < 0 ? _dropTarget : Math.Min(target, _photos.Count - 1);
                Cursor = Cursors.SizeAll;
                Invalidate();
                return;
            }
        }

        int hover = IndexAt(e.Location);
        if (hover != _hover)
        {
            _hover = hover;
            Invalidate();
        }
        Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default;
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        if (e.Button == MouseButtons.Left)
        {
            _pressIndex = IndexAt(e.Location);
            _pressPoint = e.Location;
            _dropTarget = _pressIndex;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        int index = _pressIndex;
        bool wasDragging = _dragging;
        int target = _dropTarget;
        _pressIndex = -1;
        _dragging = false;
        _dropTarget = -1;
        Cursor = Cursors.Default;
        Invalidate();

        if (e.Button != MouseButtons.Left || index < 0)
            return;
        if (wasDragging)
        {
            if (target >= 0 && target != index)
            {
                _selected = target;
                MoveRequested?.Invoke(this, (index, target));
            }
            return;
        }
        if (IndexAt(e.Location) != index)
            return;

        if (index == _photos.Count)
        {
            AddRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        _selected = index;
        Photo photo = _photos[index];
        Rectangle tile = TileRect(index);
        if (RemoveRect(tile).Contains(e.Location))
            RemoveRequested?.Invoke(this, photo);
        else if (_isMissing(photo) && RelinkRect(tile).Contains(e.Location))
            RelinkRequested?.Invoke(this, photo);
        else
            PhotoOpened?.Invoke(this, photo);
    }

    // ---- Files dragged in from Explorer ----

    protected override void OnDragEnter(DragEventArgs e)
    {
        bool files = e.Data?.GetDataPresent(DataFormats.FileDrop) == true;
        e.Effect = files ? DragDropEffects.Copy : DragDropEffects.None;
        _fileDragOver = files;
        Invalidate();
        base.OnDragEnter(e);
    }

    protected override void OnDragLeave(EventArgs e)
    {
        _fileDragOver = false;
        Invalidate();
        base.OnDragLeave(e);
    }

    protected override void OnDragDrop(DragEventArgs e)
    {
        _fileDragOver = false;
        Invalidate();
        if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            FilesDropped?.Invoke(this, files);
        base.OnDragDrop(e);
    }

    // ---- Keyboard ----

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int count = TileCount;
        int step = e.KeyCode switch
        {
            Keys.Left => -1,
            Keys.Right => 1,
            Keys.Up => -Columns,
            Keys.Down => Columns,
            _ => 0,
        };

        if (step != 0 && e.Control && _selected >= 0 && _selected < _photos.Count && (e.KeyCode is Keys.Left or Keys.Right))
        {
            int to = _selected + step;
            if (to >= 0 && to < _photos.Count)
            {
                MoveRequested?.Invoke(this, (_selected, to));
                _selected = to;
            }
            e.Handled = true;
        }
        else if (step != 0)
        {
            _selected = Math.Clamp((_selected < 0 ? 0 : _selected + step), 0, count - 1);
            Invalidate();
            e.Handled = true;
        }
        else if (e.KeyCode is Keys.Enter or Keys.Space && _selected >= 0)
        {
            if (_selected == _photos.Count)
                AddRequested?.Invoke(this, EventArgs.Empty);
            else if (_isMissing(_photos[_selected]))
                RelinkRequested?.Invoke(this, _photos[_selected]);
            else
                PhotoOpened?.Invoke(this, _photos[_selected]);
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Delete && _selected >= 0 && _selected < _photos.Count)
        {
            RemoveRequested?.Invoke(this, _photos[_selected]);
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        if (_selected < 0 && TileCount > 0)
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
        int radius = Theming.UiScale.Px(this, 10);

        for (int i = 0; i < _photos.Count; i++)
        {
            Rectangle tile = TileRect(i);
            if (!e.ClipRectangle.IntersectsWith(tile))
                continue;
            Photo photo = _photos[i];
            bool missing = _isMissing(photo);
            bool loading = false;
            Image? image = missing ? null : ImageCache.GetOrQueue(photo.FilePath, ImageCache.Thumbnail, this, out loading);
            PhotoPainter.Draw(g, tile, image, photo.Rotation, p.SurfaceAlt, radius, loading ? "" : "File not found");

            if (_dragging && i == _pressIndex)
            {
                using var veil = new SolidBrush(Color.FromArgb(150, p.Background));
                using var path = Drawing.RoundedRect(tile, radius);
                g.FillPath(veil, path);
            }

            // Number badge.
            int b = Theming.UiScale.Px(this, 24);
            var badge = new Rectangle(tile.X + Theming.UiScale.Px(this, 8), tile.Y + Theming.UiScale.Px(this, 8), b, b);
            using (var white = new SolidBrush(Color.FromArgb(240, 255, 255, 255)))
                g.FillEllipse(white, badge);
            Drawing.CenterText(g, (i + 1).ToString(), Fonts.SmallBold, Color.FromArgb(30, 31, 34), badge);

            // Remove button.
            Rectangle remove = RemoveRect(tile);
            bool showRemove = i == _hover || (Focused && i == _selected);
            using (var fill = new SolidBrush(showRemove ? Color.FromArgb(235, 30, 31, 34) : Color.FromArgb(150, 30, 31, 34)))
                g.FillEllipse(fill, remove);
            Drawing.CenterText(g, "✕", Fonts.Small, Color.White, remove);

            if (missing)
            {
                Rectangle relink = RelinkRect(tile);
                Drawing.FillPill(g, relink, p.PrimaryButton);
                Drawing.CenterText(g, "Relink", Fonts.Small, p.PrimaryButtonText, relink);
            }

            DrawOutline(g, tile, i, radius, p);
        }

        // The drop tile.
        Rectangle drop = TileRect(_photos.Count);
        using (var path = Drawing.RoundedRect(drop, radius))
        {
            if (_fileDragOver || _hover == _photos.Count)
            {
                using var fill = new SolidBrush(_fileDragOver ? p.Selection : p.SurfaceAlt);
                g.FillPath(fill, path);
            }
            using var pen = new Pen(_fileDragOver ? p.Accent : p.MutedText, 1.25f) { DashStyle = DashStyle.Dash };
            g.DrawPath(pen, path);
        }
        var top = new Rectangle(drop.X, drop.Y + drop.Height / 2 - Theming.UiScale.Px(this, 22), drop.Width, Theming.UiScale.Px(this, 22));
        Drawing.CenterText(g, "+ Drop photos here", Fonts.Label, p.Text, top);
        var bottom = new Rectangle(drop.X, drop.Y + drop.Height / 2, drop.Width, Theming.UiScale.Px(this, 20));
        Drawing.CenterText(g, "or click to choose", Fonts.Small, p.MutedText, bottom);
        DrawOutline(g, drop, _photos.Count, radius, p);
    }

    private void DrawOutline(Graphics g, Rectangle tile, int index, int radius, Palette p)
    {
        bool target = _dragging && index == _dropTarget && index != _pressIndex;
        bool focused = Focused && ShowFocusCues && index == _selected;
        if (!target && !focused)
            return;
        using var path = Drawing.RoundedRect(Rectangle.Inflate(tile, 2, 2), radius + 2);
        using var pen = new Pen(p.Accent, target ? 3f : 2f);
        g.DrawPath(pen, path);
    }
}
