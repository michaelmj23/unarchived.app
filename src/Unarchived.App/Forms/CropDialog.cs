using Unarchived.App.Controls;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;

namespace Unarchived.App.Forms;

/// <summary>
/// Crop a profile photo: a circle shows what will be kept. Drag to move it, scroll or use the
/// slider to zoom, or use the arrow keys and + / -. <see cref="CropRegion"/> is the chosen square in
/// fractions of the photo's size, ready for <c>GalleryService.SetAvatarCropped</c>.
/// </summary>
public sealed class CropDialog : DialogForm
{
    private readonly CropCanvas _canvas;
    private readonly TrackBar _zoom = new() { Minimum = 100, Maximum = 500, TickStyle = TickStyle.None, Width = 360, Value = 100, AccessibleName = "Zoom" };

    public CropDialog(Image photo)
        : base("Crop photo")
    {
        AddHeading("Crop your photo");
        AddText("Drag to move, scroll to zoom. The circle shows your profile photo.", muted: true);
        _canvas = new CropCanvas(photo) { Margin = new Padding(0, 4, 0, 8) };
        AddRow(_canvas);

        var zoomRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        zoomRow.Controls.Add(new Label { Text = "Zoom", AutoSize = true, Margin = new Padding(0, 6, 8, 0) }.WithRole(ThemeRole.Muted));
        zoomRow.Controls.Add(_zoom);
        AddRow(zoomRow);
        _zoom.ValueChanged += (_, _) => _canvas.Zoom = _zoom.Value / 100f;
        _canvas.ZoomChanged += (_, _) => _zoom.Value = Math.Clamp((int)Math.Round(_canvas.Zoom * 100), _zoom.Minimum, _zoom.Maximum);

        var cancel = CreateButton("Cancel", PillStyle.Secondary, DialogResult.Cancel);
        var use = CreateButton("Use photo", PillStyle.Primary, DialogResult.OK);
        AddButtons(cancel, use);
        AcceptButton = use;
        CancelButton = cancel;
        Shown += (_, _) => _canvas.Focus();
    }

    /// <summary>The part of the photo to keep, in fractions of its width and height.</summary>
    public RectangleF CropRegion => _canvas.CropRegion;

    /// <summary>The drawing surface: the photo under a circular window.</summary>
    private sealed class CropCanvas : Control
    {
        private const int CanvasSize = 380;
        private const int CircleSize = 320;
        private readonly Image _photo;
        private float _zoom = 1f;
        private PointF _center;
        private Point? _dragFrom;

        public CropCanvas(Image photo)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            _photo = photo;
            _center = new PointF(photo.Width / 2f, photo.Height / 2f);
            Size = new Size(CanvasSize, CanvasSize);
            TabStop = true;
            Cursor = Cursors.SizeAll;
            AccessibleName = "Crop area. Arrow keys move, plus and minus zoom.";
        }

        public event EventHandler? ZoomChanged;

        /// <summary>1 shows the largest square that fits; 5 is five times closer.</summary>
        public float Zoom
        {
            get => _zoom;
            set
            {
                float z = Math.Clamp(value, 1f, 5f);
                if (Math.Abs(z - _zoom) < 0.001f)
                    return;
                _zoom = z;
                Clamp();
                Invalidate();
                ZoomChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Side of the kept square, in photo pixels.</summary>
        private float Side => Math.Min(_photo.Width, _photo.Height) / _zoom;

        /// <summary>Screen pixels per photo pixel.</summary>
        private float ViewScale => UiScale.Px(this, CircleSize) / Side;

        public RectangleF CropRegion
        {
            get
            {
                float s = Side;
                return new RectangleF(
                    (_center.X - s / 2) / _photo.Width,
                    (_center.Y - s / 2) / _photo.Height,
                    s / _photo.Width,
                    s / _photo.Height);
            }
        }

        private void Clamp()
        {
            float half = Side / 2;
            _center = new PointF(
                Math.Clamp(_center.X, half, _photo.Width - half),
                Math.Clamp(_center.Y, half, _photo.Height - half));
        }

        private void MoveBy(float screenDx, float screenDy)
        {
            _center = new PointF(_center.X - screenDx / ViewScale, _center.Y - screenDy / ViewScale);
            Clamp();
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left)
                _dragFrom = e.Location;
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragFrom is Point from && e.Button == MouseButtons.Left)
            {
                MoveBy(e.X - from.X, e.Y - from.Y);
                _dragFrom = e.Location;
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragFrom = null;
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Zoom *= MathF.Pow(1.1f, e.Delta / 120f);
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int step = UiScale.Px(this, 10);
            switch (e.KeyCode)
            {
                case Keys.Left: MoveBy(step, 0); break;
                case Keys.Right: MoveBy(-step, 0); break;
                case Keys.Up: MoveBy(0, step); break;
                case Keys.Down: MoveBy(0, -step); break;
                case Keys.Oemplus or Keys.Add: Zoom *= 1.1f; break;
                case Keys.OemMinus or Keys.Subtract: Zoom /= 1.1f; break;
                default: base.OnKeyDown(e); return;
            }
            e.Handled = true;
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
            Graphics g = e.Graphics;
            g.Clear(Color.FromArgb(24, 24, 27));
            Drawing.Smooth(g);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;

            float scale = ViewScale;
            var mid = new PointF(Width / 2f, Height / 2f);
            g.DrawImage(_photo, mid.X - _center.X * scale, mid.Y - _center.Y * scale, _photo.Width * scale, _photo.Height * scale);

            // Darken everything outside the circle.
            int d = UiScale.Px(this, CircleSize);
            var circle = new RectangleF(mid.X - d / 2f, mid.Y - d / 2f, d, d);
            using (var outside = new Region(ClientRectangle))
            using (var hole = new System.Drawing.Drawing2D.GraphicsPath())
            {
                hole.AddEllipse(circle);
                outside.Exclude(hole);
                using var veil = new SolidBrush(Color.FromArgb(165, 0, 0, 0));
                g.FillRegion(veil, outside);
            }
            using var ring = new Pen(Focused && ShowFocusCues ? ThemeManager.Current.Accent : Color.White, 2f);
            g.DrawEllipse(ring, circle);
        }
    }
}
