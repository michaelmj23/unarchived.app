using Unarchived.App.Controls;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;

namespace Unarchived.App.Showcase;

/// <summary>
/// The Showcase start screen (Phase 18): the exhibit's name, <b>Play from the start</b>, and every
/// photo as a tile. Clicking a photo starts the Showcase at that photo. For "Showcase everything"
/// the photos are grouped under their exhibit's name. Esc (handled by the Showcase) goes back.
/// Keyboard: arrows move between photos, Enter or Space starts at the focused one.
/// </summary>
public sealed class StartView : UserControl
{
    private readonly StartGrid _grid;
    private readonly Panel _scroll;

    /// <param name="title">The exhibit's name, or "All exhibits".</param>
    /// <param name="photos">The photos in Showcase order.</param>
    /// <param name="groupOf">The exhibit name to group a photo under, or null for no groups (one exhibit).</param>
    /// <param name="play">Starts the Showcase at the given photo index.</param>
    /// <param name="back">Leaves the Showcase.</param>
    public StartView(string title, IReadOnlyList<Photo> photos, Func<Photo, string>? groupOf, Color accent, Action<int> play, Action back)
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(56, 36, 56, 20);
        Font = Fonts.Body;

        var heading = new Label { Text = title, Font = Fonts.Display, AutoSize = true, Margin = new Padding(0, 0, 0, 4), UseMnemonic = false }.WithRole(ThemeRole.Heading);
        var sub = new Label
        {
            Text = (photos.Count == 1 ? "1 photo" : $"{photos.Count} photos") + "  |  Pick a photo to start there, or play from the start.",
            AutoSize = true,
            Margin = new Padding(2, 0, 0, 0),
        }.WithRole(ThemeRole.Muted);

        var playButton = new PillButton { Text = "▶  Play from the start", Style = PillStyle.Accent, AccentOverride = accent, Height = 44, Name = "play" };
        playButton.FitToText(200);
        playButton.Click += (_, _) => play(0);
        var backButton = new PillButton { Text = "Back", Style = PillStyle.Secondary, Height = 44, Name = "back", AccessibleDescription = "Leave the Showcase (Esc)" };
        backButton.FitToText(100);
        backButton.Click += (_, _) => back();
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        backButton.Margin = new Padding(0, 0, 10, 0);
        playButton.Margin = Padding.Empty;
        buttons.Controls.AddRange([backButton, playButton]);

        var titles = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        titles.Controls.AddRange([heading, sub]);

        var header = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty, Padding = new Padding(0, 0, 0, 20) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(titles, 0, 0);
        header.Controls.Add(buttons, 1, 0);

        _grid = new StartGrid(photos, groupOf, accent) { Location = Point.Empty };
        _grid.Picked += (_, index) => play(index);
        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        _scroll.Controls.Add(_grid);
        _scroll.Resize += (_, _) => _grid.Width = _scroll.ClientSize.Width;

        Controls.Add(_scroll);
        Controls.Add(header);
        AccessibleName = $"Showcase start: {title}";
    }

    /// <summary>Arrow keys, Enter and Space go to the photo grid. Returns true when handled.</summary>
    public bool HandleKey(Keys key) => _grid.HandleKey(key);

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _grid.Width = _scroll.ClientSize.Width;
        _grid.Focus();
    }

    /// <summary>The photo tiles, drawn by hand so a few hundred photos open instantly.</summary>
    private sealed class StartGrid : Control
    {
        private const int TileWidth = 220; // smallest tile; tiles stretch to fill each row
        private const int Gap = 18;

        private readonly IReadOnlyList<Photo> _photos;
        private readonly Func<Photo, string>? _groupOf;
        private readonly Color _accent;
        private readonly List<Rectangle> _tiles = [];
        private readonly List<(string Name, Rectangle Bounds)> _headers = [];
        private int _hover = -1;
        private int _focus;
        private int _columns = 1;

        public StartGrid(IReadOnlyList<Photo> photos, Func<Photo, string>? groupOf, Color accent)
        {
            _photos = photos;
            _groupOf = groupOf;
            _accent = accent;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            AccessibleName = "Photos: pick one to start there";
        }

        public event EventHandler<int>? Picked;

        private int Px(int v) => UiScale.Px(this, v);

        // ---- Layout ----

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Relayout();
        }

        private void Relayout()
        {
            _tiles.Clear();
            _headers.Clear();
            // As many columns as fit at the smallest tile width, then the tiles stretch to fill the row.
            int gap = Px(Gap);
            int columns = _columns = Math.Max(1, (Width + gap) / (Px(TileWidth) + gap));
            int tileW = Math.Max(1, (Width - gap * (columns - 1)) / columns), imageH = tileW * 3 / 4, tileH = imageH + Px(28);
            int y = 0, col = 0;
            string? group = null;
            for (int i = 0; i < _photos.Count; i++)
            {
                string? g = _groupOf?.Invoke(_photos[i]);
                if (_groupOf is not null && g != group)
                {
                    if (col > 0)
                        y += tileH + gap;
                    col = 0;
                    group = g;
                    _headers.Add((g ?? "", new Rectangle(0, y, Width, Px(36))));
                    y += Px(40);
                }
                if (col == columns)
                {
                    col = 0;
                    y += tileH + gap;
                }
                _tiles.Add(new Rectangle(col * (tileW + gap), y, tileW, tileH));
                col++;
            }
            int height = _photos.Count == 0 ? 0 : y + tileH + gap;
            if (Height != height)
                Height = height;
            Invalidate();
        }

        private int IndexAt(Point p) => _tiles.FindIndex(t => t.Contains(p));

        // ---- Input ----

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hover = IndexAt(e.Location);
            if (hover != _hover)
            {
                _hover = hover;
                Cursor = hover >= 0 ? Cursors.Hand : Cursors.Default;
                if (hover >= 0)
                    ImageCache.Prefetch(_photos[hover].FilePath); // ready by the time it's clicked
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
            int i = IndexAt(e.Location);
            if (e.Button == MouseButtons.Left && i >= 0)
                Picked?.Invoke(this, i);
            base.OnMouseClick(e);
        }

        public bool HandleKey(Keys key)
        {
            if (_photos.Count == 0)
                return false;
            int columns = _columns;
            int to = key switch
            {
                Keys.Left => _focus - 1,
                Keys.Right => _focus + 1,
                Keys.Up => _focus - columns,
                Keys.Down => _focus + columns,
                Keys.Home => 0,
                Keys.End => _photos.Count - 1,
                _ => int.MinValue,
            };
            if (to != int.MinValue)
            {
                MoveFocus(Math.Clamp(to, 0, _photos.Count - 1));
                return true;
            }
            if (key is Keys.Enter or Keys.Space)
            {
                Picked?.Invoke(this, _focus);
                return true;
            }
            return false;
        }

        private void MoveFocus(int index)
        {
            _focus = index;
            ImageCache.Prefetch(_photos[index].FilePath);
            AccessibleDescription = $"{_photos[index].Title} ({index + 1} of {_photos.Count})";
            if (Parent is ScrollableControl { AutoScroll: true } scroller && index < _tiles.Count)
            {
                Rectangle r = _tiles[index];
                int top = Top + r.Y, scrolled = -scroller.AutoScrollPosition.Y;
                if (top < 0)
                    scroller.AutoScrollPosition = new Point(0, scrolled + top - Px(8));
                else if (top + r.Height > scroller.ClientSize.Height)
                    scroller.AutoScrollPosition = new Point(0, scrolled + top + r.Height - scroller.ClientSize.Height + Px(8));
            }
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }

        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        // ---- Painting ----

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.Clear(Drawing.BackgroundBehind(this));
            Drawing.Smooth(g);
            int radius = Px(10);

            foreach (var (name, bounds) in _headers)
            {
                if (bounds.IntersectsWith(e.ClipRectangle))
                    TextRenderer.DrawText(g, name, Fonts.Section, bounds, p.Text,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            for (int i = 0; i < _tiles.Count; i++)
            {
                Rectangle tile = _tiles[i];
                if (!tile.IntersectsWith(e.ClipRectangle))
                    continue;
                Photo photo = _photos[i];
                var image = new Rectangle(tile.X, tile.Y, tile.Width, tile.Width * 3 / 4);
                Image? picture = ImageCache.GetOrQueue(photo.FilePath, ImageCache.Thumbnail, this, out bool loading);
                PhotoPainter.Draw(g, image, picture, photo.Rotation, p.SurfaceAlt, radius, loading ? "" : "File not found");

                // Position badge.
                int b = Px(26);
                var badge = new Rectangle(image.X + Px(8), image.Y + Px(8), b, b);
                using (var white = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
                    g.FillEllipse(white, badge);
                Drawing.CenterText(g, (i + 1).ToString(), Fonts.SmallBold, Color.FromArgb(30, 31, 34), badge);

                bool hover = i == _hover;
                bool focused = Focused && ShowFocusCues && i == _focus;
                if (hover)
                {
                    var pill = new Rectangle(image.X + (image.Width - Px(120)) / 2, image.Bottom - Px(44), Px(120), Px(32));
                    Drawing.FillPill(g, pill, _accent);
                    Drawing.CenterText(g, "▶  Start here", Fonts.SmallBold, PhotoPainter.ReadableText(_accent), pill);
                }
                if (hover || focused)
                {
                    using var path = Drawing.RoundedRect(Rectangle.Inflate(image, 2, 2), radius + 2);
                    using var pen = new Pen(_accent, Px(3));
                    g.DrawPath(pen, path);
                }

                var caption = new Rectangle(tile.X + Px(2), image.Bottom + Px(4), tile.Width - Px(4), tile.Height - image.Height - Px(4));
                TextRenderer.DrawText(g, photo.Title, Fonts.Small, caption, p.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }
    }
}
