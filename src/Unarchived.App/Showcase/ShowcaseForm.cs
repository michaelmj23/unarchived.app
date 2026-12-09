using Unarchived.App.Theming;
using Unarchived.Core.Abstractions;
using Unarchived.Core.Models;
using Unarchived.Core.Services;

namespace Unarchived.App.Showcase;

/// <summary>How the Showcase ended.</summary>
public enum ShowcaseOutcome
{
    Exited,
    BackToStudio,
    TimedOut,
}

/// <summary>
/// The full-screen Showcase. It hides the sidebar and steps through the photos of one exhibit (or of
/// every exhibit, for "Showcase everything"), then the contact card (if turned on), then Most loved.
/// Esc exits from anywhere. After two minutes with no activity it closes and the app returns to Home.
/// <para>
/// Self-playing ("attract") mode advances on its own and loops: photos, contact card, Most loved,
/// then from the start. The first key press, click or scroll hands control to the visitor.
/// </para>
/// </summary>
public sealed class ShowcaseForm : Form
{
    /// <summary>How long each photo stays up when the showcase plays by itself.</summary>
    public static readonly TimeSpan AutoplayPhotoTime = TimeSpan.FromSeconds(6);

    private static readonly TimeSpan AutoplayCardTime = TimeSpan.FromSeconds(10);

    private readonly GalleryService _service;
    private readonly Exhibit? _exhibit;
    private readonly SlidesView _slides;
    private readonly InactivityMonitor _idle;
    private readonly System.Windows.Forms.Timer _idleTimer = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer _autoTimer = new();
    private readonly ActivityFilter _activity;
    private Control? _stage;
    private MostLovedView? _mostLoved;

    /// <param name="exhibit">The exhibit to show, or null to show every exhibit visitors can see.</param>
    /// <param name="clock">Only tests pass this, to run the 2-minute idle timeout without waiting.</param>
    /// <param name="autoplay">Play by itself and loop (the attract loop) until someone touches a key or clicks.</param>
    public ShowcaseForm(GalleryService service, Exhibit? exhibit, SlideshowPlayer<Photo> player, IClock? clock = null, bool autoplay = false)
    {
        _idle = new InactivityMonitor(InactivityMonitor.ShowcaseTimeout, clock);
        _service = service;
        _exhibit = exhibit;
        IsAutoplaying = autoplay;

        Text = "Unarchived - Showcase";
        Font = Fonts.Body;
        FormBorderStyle = FormBorderStyle.None;
        WindowState = FormWindowState.Maximized;
        ShowInTaskbar = false;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.Dpi;

        Func<Photo?, Exhibit?> exhibitOf = exhibit is not null
            ? _ => exhibit
            : photo => photo is null ? null : service.FindExhibitOf(photo);
        _slides = new SlidesView(service, player, exhibitOf, exhibit is null ? "All exhibits" : null)
        {
            Dock = DockStyle.Fill,
            AutoplayHint = autoplay,
        };
        _slides.PastEnd += (_, _) => AfterLastPhoto();
        _slides.CloseRequested += (_, _) => Finish(ShowcaseOutcome.Exited);
        _slides.BackgroundChanged += (_, _) => BackColor = _slides.CurrentBackground;
        BackColor = _slides.CurrentBackground;
        ShowStage(_slides);

        _activity = new ActivityFilter(_idle, StopAutoplay);
        _idleTimer.Tick += (_, _) =>
        {
            // A self-playing showcase is meant to run unattended, so it never times out.
            if (!IsAutoplaying && _idle.IsExpired)
                Finish(ShowcaseOutcome.TimedOut);
        };
        _autoTimer.Tick += (_, _) => AutoplayStep();
        Shown += (_, _) =>
        {
            Application.AddMessageFilter(_activity);
            _idle.Touch();
            _idleTimer.Start();
            if (IsAutoplaying)
                ScheduleAutoplay(AutoplayPhotoTime);
            Imaging.ImageCache.PrefetchAround(_slides.Player);
            _slides.Focus();
        };
        FormClosed += (_, _) =>
        {
            Application.RemoveMessageFilter(_activity);
            _idleTimer.Dispose();
            _autoTimer.Dispose();
        };
    }

    public ShowcaseOutcome Outcome { get; private set; } = ShowcaseOutcome.Exited;

    /// <summary>True while the showcase is playing by itself.</summary>
    public bool IsAutoplaying { get; private set; }

    private void Finish(ShowcaseOutcome outcome)
    {
        Outcome = outcome;
        Close();
    }

    // ---- Self-playing ----

    private void ScheduleAutoplay(TimeSpan after)
    {
        _autoTimer.Stop();
        _autoTimer.Interval = (int)after.TotalMilliseconds;
        _autoTimer.Start();
    }

    /// <summary>One step of the loop: next photo, then the contact card, Most loved, and back to the start.</summary>
    private void AutoplayStep()
    {
        if (!IsAutoplaying)
            return;

        if (_stage == _slides)
        {
            _slides.Next(); // at the last photo this moves on to the contact card or Most loved
            if (_stage == _slides)
                ScheduleAutoplay(AutoplayPhotoTime);
            else if (_stage is ContactCardView)
                ScheduleAutoplay(AutoplayCardTime);
            else
                ScheduleAutoplay(MostLovedTime());
        }
        else if (_stage is ContactCardView)
        {
            ShowMostLoved();
            ScheduleAutoplay(MostLovedTime());
        }
        else
        {
            ShowStage(_slides);
            _slides.Restart();
            BackColor = _slides.CurrentBackground;
            ScheduleAutoplay(AutoplayPhotoTime);
        }
    }

    /// <summary>Long enough for Most loved to step through its photos once (5 s each).</summary>
    private TimeSpan MostLovedTime() =>
        TimeSpan.FromSeconds(Math.Max(10, 5 * (_mostLoved?.PhotoCount ?? 0) + 1));

    /// <summary>A visitor pressed a key, clicked or scrolled: they're in control now.</summary>
    private void StopAutoplay()
    {
        if (!IsAutoplaying)
            return;
        IsAutoplaying = false;
        _autoTimer.Stop();
        _slides.AutoplayHint = false;
        _slides.Invalidate();
        _idle.Touch();
    }

    // ---- Stages ----

    /// <summary>Switches between photos, contact card and Most loved, fading between them.</summary>
    private void ShowStage(Control stage)
    {
        if (_stage is null || !IsHandleCreated)
            SwapStage(stage);
        else
            Crossfade.Swap(this, () => SwapStage(stage), Motion.Slow);
    }

    private void SwapStage(Control stage)
    {
        SuspendLayout();
        if (_stage is not null && _stage != _slides)
        {
            Controls.Remove(_stage);
            _stage.Dispose();
        }
        else if (_stage == _slides)
        {
            Controls.Remove(_slides);
        }
        _mostLoved = stage as MostLovedView;
        _stage = stage;
        Controls.Add(stage);
        ResumeLayout();
        stage.Focus();
    }

    private void AfterLastPhoto()
    {
        if (_service.Gallery.Settings.ShowProfileCardAtEnd)
            ShowContactCard();
        else
            ShowMostLoved();
    }

    private void ShowContactCard()
    {
        Color background = _slides.CurrentBackground;
        BackColor = background;
        var card = new ContactCardView(_service.Gallery.Profile, _service.Gallery.Settings, background, ShowMostLoved, BackToSlides);
        UiScale.Apply(card);
        ShowStage(card);
        foreach (Control c in card.Controls)
        {
            if (c is Unarchived.App.Controls.RoundedPanel or Unarchived.App.Controls.PillButton)
                ThemeManager.Apply(c);
        }
    }

    private void ShowMostLoved()
    {
        MostLovedResult result = _exhibit is null ? _service.GetMostLovedAll() : _service.GetMostLoved(_exhibit);
        Color accent = _exhibit is null ? ThemeManager.Current.Accent : _slides.ColorsFor(_slides.Player.Items.FirstOrDefault()).Accent;
        var view = new MostLovedView(result, photo => _service.FindExhibitOf(photo)?.Name ?? "", accent,
            () => Finish(ShowcaseOutcome.BackToStudio));
        UiScale.Apply(view);
        ThemeManager.Apply(view);
        BackColor = ThemeManager.Current.Background;
        ShowStage(view);
    }

    private void BackToSlides()
    {
        ShowStage(_slides);
        _slides.ShowLast();
        BackColor = _slides.CurrentBackground;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            Finish(ShowcaseOutcome.Exited);
            return true;
        }

        if (_stage == _slides)
        {
            switch (keyData)
            {
                case Keys.Left:
                    _slides.Previous();
                    return true;
                case Keys.Right:
                    _slides.Next();
                    return true;
                case Keys.H:
                case Keys.Space when _slides.HeartsAvailable:
                    _slides.Heart();
                    return true;
            }
        }
        else if (_stage is ContactCardView)
        {
            if (keyData == Keys.Right)
            {
                ShowMostLoved();
                return true;
            }
            if (keyData == Keys.Left)
            {
                BackToSlides();
                return true;
            }
        }
        else if (_mostLoved is not null && _mostLoved.HandleKey(keyData))
        {
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>
    /// Any key press, click, wheel or mouse move counts as activity for the idle timeout. A key
    /// press, click or wheel (not just moving the mouse) also stops the self-playing loop.
    /// </summary>
    private sealed class ActivityFilter(InactivityMonitor idle, Action takeOver) : IMessageFilter
    {
        private const int KeyDown = 0x0100, SysKeyDown = 0x0104, MouseMove = 0x0200, LeftDown = 0x0201, RightDown = 0x0204, Wheel = 0x020A;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg is KeyDown or SysKeyDown or LeftDown or RightDown or Wheel)
                takeOver();
            if (m.Msg is KeyDown or SysKeyDown or MouseMove or LeftDown or RightDown or Wheel)
                idle.Touch();
            return false;
        }
    }
}
