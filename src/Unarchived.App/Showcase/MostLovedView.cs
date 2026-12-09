using Unarchived.App.Controls;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Services;

namespace Unarchived.App.Showcase;

/// <summary>
/// Most loved by visitors: a slideshow of the top 5 (auto-advancing every 5 seconds, with
/// play/pause), thumbnails with rank and hearts, and a details panel. No heart controls here in
/// either mode; it only shows counts.
/// </summary>
public sealed class MostLovedView : UserControl
{
    private readonly MostLovedResult _result;
    private readonly SlideshowPlayer<Photo> _player;
    private readonly Color _accent;
    private readonly PhotoFrame _frame;
    private readonly RankStrip _ranks;
    private readonly Label _position;
    private readonly PillButton _playPause;
    private readonly System.Windows.Forms.Timer _auto = new() { Interval = 5000 };
    private readonly DetailsPanel _details;

    /// <param name="result">Most loved for one exhibit, or for all of them.</param>
    /// <param name="exhibitNameOf">The exhibit name shown for each photo in the details panel.</param>
    public MostLovedView(MostLovedResult result, Func<Photo, string> exhibitNameOf, Color accent, Action backToStudio)
    {
        _result = result;
        _player = new SlideshowPlayer<Photo>(_result.Photos);
        _accent = accent;
        Dock = DockStyle.Fill;
        Padding = new Padding(56, 36, 56, 28);
        Font = Fonts.Body;

        var heading = new Label { Text = "Most loved by visitors", Font = Fonts.Display, AutoSize = true, Margin = new Padding(0, 0, 0, 4) }.WithRole(ThemeRole.Heading);
        var sub = new Label { Text = $"{_result.TotalText}  |  Top {Math.Min(GalleryService.MostLovedCount, _result.Photos.Count)} photos", AutoSize = true, Margin = new Padding(2, 0, 0, 18) }
            .WithRole(ThemeRole.Muted);

        var replay = new PillButton { Text = "Replay", Style = PillStyle.Secondary };
        replay.FitToText(120);
        replay.Click += (_, _) => Show(0);
        var back = new PillButton { Text = "Back to studio", Style = PillStyle.Primary };
        back.FitToText(150);
        back.Click += (_, _) => backToStudio();
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        back.Margin = new Padding(10, 0, 0, 0);
        replay.Margin = Padding.Empty;
        buttons.Controls.AddRange([back, replay]);

        _frame = new PhotoFrame { Dock = DockStyle.Fill, ImageSize = ImageCache.Display, Radius = 16, MinimumSize = new Size(360, 240) };
        _ranks = new RankStrip { Dock = DockStyle.Top, Height = 136 };
        _ranks.Selected += (_, i) => Show(i);
        _playPause = new PillButton { Text = "❚❚", Style = PillStyle.Accent, AccentOverride = accent, Width = 44, Height = 36, AccessibleName = "Pause auto-advance" };
        _playPause.Click += (_, _) => TogglePlay();
        var prev = new PillButton { Text = "‹", Style = PillStyle.Secondary, Width = 44, Height = 36, AccessibleName = "Previous" };
        prev.Click += (_, _) => Show(_player.Previous() is null ? 0 : _player.Index, restartTimer: true);
        var next = new PillButton { Text = "›", Style = PillStyle.Secondary, Width = 44, Height = 36, AccessibleName = "Next" };
        next.Click += (_, _) => Show(_player.Next() is null ? 0 : _player.Index, restartTimer: true);
        _position = new Label { AutoSize = true, Margin = new Padding(10, 9, 0, 0) }.WithRole(ThemeRole.Muted);
        var controls = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Top, Margin = new Padding(0, 4, 0, 0) };
        foreach (Control c in new Control[] { _playPause, prev, next })
        {
            c.Margin = new Padding(0, 0, 8, 0);
            controls.Controls.Add(c);
        }
        controls.Controls.Add(_position);

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0, 0, 28, 0) };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(_frame);
        left.Controls.Add(_ranks);
        left.Controls.Add(controls);

        _details = new DetailsPanel(exhibitNameOf, _result) { Dock = DockStyle.Fill };

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(heading, 0, 0);
        root.SetColumnSpan(heading, 2);
        root.Controls.Add(sub, 0, 1);
        root.SetColumnSpan(sub, 2);

        if (_result.IsEmpty)
        {
            var empty = new Label
            {
                Text = MostLovedResult.EmptyMessage,
                Font = Fonts.Section,
                AutoSize = true,
                Margin = new Padding(0, 40, 0, 0),
            }.WithRole(ThemeRole.Muted);
            root.Controls.Add(empty, 0, 2);
            root.SetColumnSpan(empty, 2);
            replay.Visible = false;
        }
        else
        {
            root.Controls.Add(left, 0, 2);
            root.Controls.Add(_details, 1, 2);
        }
        root.Controls.Add(buttons, 0, 3);
        root.SetColumnSpan(buttons, 2);
        Controls.Add(root);

        _ranks.SetPhotos(_result.Photos, accent);
        _auto.Tick += (_, _) => Show(_player.Next() is null ? 0 : _player.Index);
        if (!_result.IsEmpty)
        {
            _auto.Start();
            Show(0);
        }
        Disposed += (_, _) => _auto.Dispose();
    }

    /// <summary>How many photos this Most loved steps through.</summary>
    public int PhotoCount => _result.Photos.Count;

    public bool HandleKey(Keys key)
    {
        if (_result.IsEmpty)
            return false;
        switch (key)
        {
            case Keys.Left:
                _player.Previous();
                Show(_player.Index, restartTimer: true);
                return true;
            case Keys.Right:
                _player.Next();
                Show(_player.Index, restartTimer: true);
                return true;
            case Keys.Space:
                TogglePlay();
                return true;
            default:
                return false;
        }
    }

    private void TogglePlay()
    {
        if (_auto.Enabled)
            _auto.Stop();
        else
            _auto.Start();
        _playPause.Text = _auto.Enabled ? "❚❚" : "▶";
        _playPause.AccessibleName = _auto.Enabled ? "Pause auto-advance" : "Play auto-advance";
        UpdatePosition();
    }

    private void Show(int index, bool restartTimer = false)
    {
        Photo? photo = _player.GoTo(index);
        if (photo is null)
            return;
        int rank = _player.Index + 1;
        _frame.SetPhoto(photo.FilePath, photo.Rotation);
        ImageCache.PrefetchAround(_player);
        _frame.CornerTag = rank == 1 ? "#1  Top pick" : $"#{rank}";
        _frame.BottomRightTag = $"❤ {photo.Hearts.Count}";
        _frame.Invalidate();
        _ranks.Current = _player.Index;
        _details.ShowPhoto(photo);
        if (restartTimer && _auto.Enabled)
        {
            _auto.Stop();
            _auto.Start();
        }
        UpdatePosition();
    }

    private void UpdatePosition() =>
        _position.Text = (_auto.Enabled ? "Auto-advance every 5 s" : "Paused") + $"  |  {_player.PositionText}";

    /// <summary>Thumbnails of the top photos with their rank badge and heart count.</summary>
    private sealed class RankStrip : Control
    {
        private IReadOnlyList<Photo> _photos = [];
        private Color _accent;
        private int _current;
        private readonly List<Rectangle> _tiles = [];

        public RankStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        public event EventHandler<int>? Selected;

        public int Current
        {
            get => _current;
            set
            {
                _current = value;
                Invalidate();
            }
        }

        public void SetPhotos(IReadOnlyList<Photo> photos, Color accent)
        {
            _photos = photos;
            _accent = accent;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = _tiles.FindIndex(r => r.Contains(e.Location));
            if (i >= 0)
                Selected?.Invoke(this, i);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            Graphics g = e.Graphics;
            g.Clear(Drawing.BackgroundBehind(this));
            Drawing.Smooth(g);
            _tiles.Clear();
            int u = Theming.UiScale.Px(this, 1);
            int gap = 12 * u;
            int w = Math.Min(130 * u, (Width - gap * 4) / 5);
            int h = w * 3 / 4;
            for (int i = 0; i < _photos.Count; i++)
            {
                var r = new Rectangle(i * (w + gap), 12 * u, w, h);
                _tiles.Add(r);
                Photo photo = _photos[i];
                Image? image = ImageCache.GetOrQueue(photo.FilePath, ImageCache.Thumbnail, this, out bool loading);
                PhotoPainter.Draw(g, r, image, photo.Rotation, p.SurfaceAlt, 8 * u, loading ? "" : "File not found");
                int b = 22 * u;
                var badge = new Rectangle(r.X + 6 * u, r.Y + 6 * u, b, b);
                using (var white = new SolidBrush(Color.White))
                    g.FillEllipse(white, badge);
                Drawing.CenterText(g, (i + 1).ToString(), Fonts.SmallBold, Color.FromArgb(30, 31, 34), badge);
                if (i == _current)
                {
                    using var pen = new Pen(_accent, 3f * u);
                    using var path = Drawing.RoundedRect(Rectangle.Inflate(r, 2 * u, 2 * u), 10 * u);
                    g.DrawPath(pen, path);
                }
                Drawing.CenterText(g, $"❤ {photo.Hearts.Count}", Fonts.Small, p.Text,
                    new Rectangle(r.X, r.Bottom + 4 * u, r.Width, 20 * u));
            }
        }
    }

    /// <summary>The right-hand details card for the photo on screen.</summary>
    private sealed class DetailsPanel : RoundedPanel
    {
        private readonly Func<Photo, string> _exhibitNameOf;
        private readonly MostLovedResult _result;
        private readonly FlowLayoutPanel _stack;

        public DetailsPanel(Func<Photo, string> exhibitNameOf, MostLovedResult result)
        {
            _exhibitNameOf = exhibitNameOf;
            _result = result;
            Padding = new Padding(26, 24, 26, 24);
            _stack = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            Controls.Add(_stack);
            // Text wraps to the panel's width, so lay it out again when that changes.
            _stack.SizeChanged += (_, _) =>
            {
                if (_shown is not null && Math.Abs(_stack.ClientSize.Width - _laidOutWidth) > 8)
                    ShowPhoto(_shown);
            };
        }

        private Photo? _shown;
        private int _laidOutWidth;

        public void ShowPhoto(Photo photo)
        {
            _shown = photo;
            _laidOutWidth = _stack.ClientSize.Width;
            _stack.SuspendLayout();
            foreach (Control c in _stack.Controls.Cast<Control>().ToList())
                c.Dispose();
            _stack.Controls.Clear();
            int width = Math.Max(200, _stack.ClientSize.Width - 8);

            Label Text(string text, Font? font = null, ThemeRole role = ThemeRole.Auto, int bottom = 4) =>
                new Label { Text = text, Font = font ?? Fonts.Body, AutoSize = true, MaximumSize = new Size(width, 0), Margin = new Padding(0, 0, 0, bottom) }
                    .WithRole(role);

            _stack.Controls.Add(Text(photo.Title, Fonts.Title, ThemeRole.Heading));
            string exhibitName = _exhibitNameOf(photo);
            string sub = string.IsNullOrEmpty(photo.Caption) ? exhibitName : $"{photo.Caption}  |  {exhibitName}";
            _stack.Controls.Add(Text(sub, role: ThemeRole.Muted, bottom: 16));

            _stack.Controls.Add(Text("Hearts", Fonts.Small, ThemeRole.Muted));
            _stack.Controls.Add(Text($"❤ {photo.Hearts.Count}    {_result.SharePercent(photo)}% of {_result.TotalHearts} hearts", Fonts.Section, bottom: 6));
            _stack.Controls.Add(new ShareBar(_result.SharePercent(photo)) { Width = width, Height = 8, Margin = new Padding(0, 0, 0, 16) });

            if (!photo.Camera.IsEmpty)
            {
                _stack.Controls.Add(Text("Camera settings", Fonts.Small, ThemeRole.Muted));
                _stack.Controls.Add(Chips(photo.Camera.Summary().Split(" | "), filled: false));
            }
            if (photo.Tags.Count > 0)
            {
                _stack.Controls.Add(Text("Tags", Fonts.Small, ThemeRole.Muted));
                _stack.Controls.Add(Chips(photo.Tags.Select(t => "#" + t), filled: true));
            }
            if (!string.IsNullOrEmpty(photo.Story))
            {
                _stack.Controls.Add(Text("Story behind the shot", Fonts.Small, ThemeRole.Muted));
                _stack.Controls.Add(Text(photo.Story, bottom: 14));
            }
            _stack.Controls.Add(Text("Type", Fonts.Small, ThemeRole.Muted));
            _stack.Controls.Add(Text(photo.TypeDescription));
            _stack.ResumeLayout();
            ThemeManager.Apply(_stack);
        }

        private static FlowLayoutPanel Chips(IEnumerable<string> items, bool filled)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 14) };
            foreach (string item in items)
                row.Controls.Add(new TagLabel(item, filled) { Margin = new Padding(0, 0, 6, 0) });
            return row;
        }
    }

    /// <summary>A thin bar showing a photo's share of all hearts.</summary>
    private sealed class ShareBar(int percent) : Control
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            Palette p = ThemeManager.Current;
            e.Graphics.Clear(Drawing.BackgroundBehind(this));
            Drawing.Smooth(e.Graphics);
            var r = new RectangleF(0, 0, Width - 1, Height - 1);
            Drawing.FillPill(e.Graphics, r, p.SurfaceAlt);
            if (percent > 0)
                Drawing.FillPill(e.Graphics, new RectangleF(0, 0, Math.Max(Height, r.Width * percent / 100f), r.Height), Color.FromArgb(214, 54, 64));
        }
    }
}
