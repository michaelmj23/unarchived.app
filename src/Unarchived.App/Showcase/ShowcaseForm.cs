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
/// The full-screen Showcase. It hides the sidebar and steps through: the exhibit's showable photos,
/// then the contact card (if turned on), then Most loved. Esc exits from anywhere. After two
/// minutes with no activity it closes and the app returns to Home.
/// </summary>
public sealed class ShowcaseForm : Form
{
    private readonly GalleryService _service;
    private readonly Exhibit _exhibit;
    private readonly ShowcaseColors _colors;
    private readonly SlidesView _slides;
    private readonly InactivityMonitor _idle;
    private readonly System.Windows.Forms.Timer _idleTimer = new() { Interval = 1000 };
    private readonly ActivityFilter _activity;
    private Control? _stage;
    private MostLovedView? _mostLoved;

    /// <param name="clock">Only tests pass this, to run the 2-minute idle timeout without waiting.</param>
    public ShowcaseForm(GalleryService service, Exhibit exhibit, SlideshowPlayer<Photo> player, IClock? clock = null)
    {
        _idle = new InactivityMonitor(InactivityMonitor.ShowcaseTimeout, clock);
        _service = service;
        _exhibit = exhibit;
        _colors = new ShowcaseColors(service.ResolveTheme(exhibit), exhibit.AmbientBackdrop);

        Text = "Unarchived - Showcase";
        Font = Fonts.Body;
        FormBorderStyle = FormBorderStyle.None;
        WindowState = FormWindowState.Maximized;
        ShowInTaskbar = false;
        KeyPreview = true;
        AutoScaleMode = AutoScaleMode.Dpi;

        _slides = new SlidesView(service, exhibit, player, _colors) { Dock = DockStyle.Fill };
        _slides.PastEnd += (_, _) => AfterLastPhoto();
        _slides.CloseRequested += (_, _) => Finish(ShowcaseOutcome.Exited);
        _slides.BackgroundChanged += (_, _) => BackColor = _slides.CurrentBackground;
        BackColor = _slides.CurrentBackground;
        ShowStage(_slides);

        _activity = new ActivityFilter(_idle);
        _idleTimer.Tick += (_, _) =>
        {
            if (_idle.IsExpired)
                Finish(ShowcaseOutcome.TimedOut);
        };
        Shown += (_, _) =>
        {
            Application.AddMessageFilter(_activity);
            _idle.Touch();
            _idleTimer.Start();
            _slides.Focus();
        };
        FormClosed += (_, _) =>
        {
            Application.RemoveMessageFilter(_activity);
            _idleTimer.Dispose();
        };
    }

    public ShowcaseOutcome Outcome { get; private set; } = ShowcaseOutcome.Exited;

    private void Finish(ShowcaseOutcome outcome)
    {
        Outcome = outcome;
        Close();
    }

    private void ShowStage(Control stage)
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
        ShowStage(card);
        foreach (Control c in card.Controls)
        {
            if (c is Unarchived.App.Controls.RoundedPanel or Unarchived.App.Controls.PillButton)
                ThemeManager.Apply(c);
        }
    }

    private void ShowMostLoved()
    {
        var view = new MostLovedView(_service, _exhibit, _colors.Accent, () => Finish(ShowcaseOutcome.BackToStudio));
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

    /// <summary>Counts any key press, click, wheel or mouse move as activity for the idle timeout.</summary>
    private sealed class ActivityFilter(InactivityMonitor idle) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg is 0x0100 or 0x0104 or 0x0200 or 0x0201 or 0x0204 or 0x020A)
                idle.Touch();
            return false;
        }
    }
}
