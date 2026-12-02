using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Unarchived.App.Theming;

/// <summary>
/// Whether the app animates. Off when Settings → Animations is off, and also when Windows'
/// "Animation effects" is off (Settings → Accessibility → Visual effects), so people who turn
/// motion off for the whole PC get no motion here either. When off, every change is instant.
/// </summary>
public static class Motion
{
    public static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(150);
    public static readonly TimeSpan Normal = TimeSpan.FromMilliseconds(220);
    public static readonly TimeSpan Slow = TimeSpan.FromMilliseconds(300);

    private static bool _setting = true;

    /// <summary>Lets tests force motion on or off regardless of the Windows setting.</summary>
    public static bool? SystemOverride { get; set; }

    public static bool Enabled => _setting && (SystemOverride ?? WindowsAllowsAnimation());

    /// <summary>Follows Settings → Animations.</summary>
    public static void SetEnabled(bool on) => _setting = on;

    private const uint SpiGetClientAreaAnimation = 0x1042;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);

    private static bool WindowsAllowsAnimation()
    {
        try
        {
            bool on = true;
            return !SystemParametersInfo(SpiGetClientAreaAnimation, 0, ref on, 0) || on;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return true;
        }
    }
}

/// <summary>
/// A number that glides to a target (0 to 1, eased) and repaints its control while it moves.
/// With motion off it jumps straight to the target.
/// </summary>
public sealed class Animated
{
    private static readonly List<Animated> Running = [];
    private static System.Windows.Forms.Timer? _timer;

    private readonly Control _owner;
    private readonly Stopwatch _clock = new();
    private float _from;
    private float _to;
    private TimeSpan _duration;
    private Action? _done;

    public Animated(Control owner, float value = 0f)
    {
        _owner = owner;
        _from = _to = Value = value;
    }

    /// <summary>The current (eased) value.</summary>
    public float Value { get; private set; }

    public float Target => _to;

    public bool IsRunning => Running.Contains(this);

    /// <summary>Jumps to a value with no animation.</summary>
    public void Set(float value)
    {
        Stop();
        _from = _to = Value = value;
        _owner.Invalidate();
    }

    /// <summary>Glides from the current value to <paramref name="target"/>. <paramref name="done"/> runs when it arrives.</summary>
    public void To(float target, TimeSpan duration, Action? done = null)
    {
        if (!Motion.Enabled || !_owner.IsHandleCreated || !_owner.Visible || duration <= TimeSpan.Zero)
        {
            Set(target);
            done?.Invoke();
            return;
        }
        _from = Value;
        _to = target;
        _duration = duration;
        _done = done;
        _clock.Restart();
        if (!Running.Contains(this))
            Running.Add(this);
        EnsureTimer();
    }

    private void Stop()
    {
        Running.Remove(this);
        _clock.Reset();
    }

    private void Step()
    {
        if (_owner.IsDisposed)
        {
            Running.Remove(this);
            return;
        }
        double t = Math.Min(1, _clock.Elapsed.TotalMilliseconds / _duration.TotalMilliseconds);
        double eased = 1 - Math.Pow(1 - t, 3); // ease out: quick start, gentle stop
        Value = (float)(_from + (_to - _from) * eased);
        _owner.Invalidate();
        if (t >= 1)
        {
            Value = _to;
            Running.Remove(this);
            Action? done = _done;
            _done = null;
            done?.Invoke();
        }
    }

    private static void EnsureTimer()
    {
        if (_timer is null)
        {
            _timer = new System.Windows.Forms.Timer { Interval = 15 };
            _timer.Tick += (_, _) =>
            {
                foreach (Animated a in Running.ToList())
                    a.Step();
                if (Running.Count == 0)
                    _timer!.Stop();
            };
        }
        _timer.Start();
    }
}

/// <summary>
/// Cross-fades a container from what it shows now to what it shows after <c>swap</c> runs (a page
/// change, a Showcase stage change). Takes a picture before and after, fades between them on top,
/// then removes the picture. With motion off the swap simply happens.
/// </summary>
public static class Crossfade
{
    public static void Swap(Control host, Action swap, TimeSpan? duration = null)
    {
        if (!Motion.Enabled || !host.IsHandleCreated || !host.Visible || host.Width <= 0 || host.Height <= 0)
        {
            swap();
            return;
        }

        Bitmap before = Snapshot(host);
        swap();
        host.PerformLayout();
        Bitmap after = Snapshot(host);

        var overlay = new FadeOverlay(before, after) { Dock = DockStyle.Fill };
        host.Controls.Add(overlay);
        overlay.BringToFront();
        overlay.Fade.To(1f, duration ?? Motion.Normal, () =>
        {
            host.Controls.Remove(overlay);
            overlay.Dispose();
        });
    }

    private static Bitmap Snapshot(Control host)
    {
        var bmp = new Bitmap(host.Width, host.Height);
        host.DrawToBitmap(bmp, new Rectangle(0, 0, host.Width, host.Height));
        return bmp;
    }

    /// <summary>Paints the before-picture with the after-picture fading in over it.</summary>
    private sealed class FadeOverlay : Control
    {
        private readonly Bitmap _before;
        private readonly Bitmap _after;

        public FadeOverlay(Bitmap before, Bitmap after)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            _before = before;
            _after = after;
            Fade = new Animated(this);
            Disposed += (_, _) =>
            {
                _before.Dispose();
                _after.Dispose();
            };
        }

        public Animated Fade { get; }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawImageUnscaled(_before, 0, 0);
            Unarchived.App.Controls.Drawing.DrawFaded(e.Graphics, _after, new Rectangle(0, 0, _after.Width, _after.Height), Fade.Value);
        }
    }
}
