using System.ComponentModel;
using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

/// <summary>
/// A two-or-more option pill switch (Owner | Exhibit). Changing the selection raises
/// <see cref="SelectionChanging"/> first, so the owner of the control can refuse it
/// (for example when the PIN is wrong).
/// </summary>
public class SegmentedControl : Control, IThemedControl
{
    private string[] _items = [];
    private int _selectedIndex;
    private int _hoverIndex = -1;

    public SegmentedControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true;
        Font = Fonts.Body;
        Height = 32;
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PageTabList;
    }

    /// <summary>Raised before the selection changes. Set Cancel to keep the current option.</summary>
    public event EventHandler<SegmentChangingEventArgs>? SelectionChanging;

    public event EventHandler? SelectionChanged;

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string[] Items
    {
        get => _items;
        set
        {
            _items = value ?? [];
            Invalidate();
        }
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (value == _selectedIndex || value < 0 || value >= _items.Length)
                return;
            _selectedIndex = value;
            AccessibleName = $"Mode: {_items[value]}";
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ApplyTheme(Palette palette) => Invalidate();

    /// <summary>Asks to move to another option; the change happens only if no handler cancels it.</summary>
    public void RequestSelection(int index)
    {
        if (index == _selectedIndex || index < 0 || index >= _items.Length)
            return;
        var args = new SegmentChangingEventArgs(index);
        SelectionChanging?.Invoke(this, args);
        if (!args.Cancel)
            SelectedIndex = index;
    }

    private int IndexAt(Point point) =>
        _items.Length == 0 ? -1 : Math.Clamp(point.X * _items.Length / Math.Max(1, Width), 0, _items.Length - 1);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int i = IndexAt(e.Location);
        if (i != _hoverIndex)
        {
            _hoverIndex = i;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverIndex = -1;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        Focus();
        RequestSelection(IndexAt(e.Location));
        base.OnMouseClick(e);
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left)
            RequestSelection(_selectedIndex - 1);
        else if (e.KeyCode == Keys.Right)
            RequestSelection(_selectedIndex + 1);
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

        var outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Drawing.FillPill(g, outer, p.SurfaceAlt);
        if (_items.Length == 0)
            return;

        float segment = outer.Width / _items.Length;
        for (int i = 0; i < _items.Length; i++)
        {
            var r = new RectangleF(outer.X + i * segment, outer.Y, segment, outer.Height);
            bool selected = i == _selectedIndex;
            if (selected)
            {
                Drawing.FillPill(g, RectangleF.Inflate(r, -2, -2), p.Background, p.Accent);
            }
            else if (i == _hoverIndex)
            {
                Drawing.FillPill(g, RectangleF.Inflate(r, -2, -2), Palette.Mix(p.SurfaceAlt, p.Text, 0.06));
            }

            Color text = selected ? p.Accent : p.MutedText;
            Drawing.CenterText(g, _items[i], Font, text, Rectangle.Round(r));
        }

        if (Focused && ShowFocusCues)
        {
            using var path = Drawing.RoundedRect(outer, outer.Height / 2);
            using var pen = new Pen(Palette.Mix(p.Accent, p.SurfaceAlt, 0.4), 1.5f);
            g.DrawPath(pen, path);
        }
    }
}

public sealed class SegmentChangingEventArgs(int newIndex) : CancelEventArgs
{
    public int NewIndex { get; } = newIndex;
}
