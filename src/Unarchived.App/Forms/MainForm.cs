using Unarchived.App.Controls;
using Unarchived.App.Pages;
using Unarchived.App.Showcase;
using Unarchived.App.Theming;
using Unarchived.Core.Abstractions;
using Unarchived.Core.Models;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>
/// The main window: a sidebar (mode switch, navigation, save status, Settings) and a content area
/// that shows one page at a time. Changing the UI scale rebuilds the window (see <see cref="RestartRequested"/>).
/// </summary>
public sealed class MainForm : ThemedForm, INavigator
{
    private const int SidebarWidth = 224;

    private readonly GalleryService _service;
    private readonly Panel _content;
    private readonly SegmentedControl _mode;
    private readonly TagLabel _viewOnly;
    private readonly Dictionary<PageKind, NavItem> _nav = [];
    private readonly Dictionary<PageKind, PageBase> _pages = [];
    private readonly Label _saveStatus;
    private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 900 };
    private PageKind _current;
    private readonly InactivityMonitor _idle;
    private readonly System.Windows.Forms.Timer _attractTimer = new() { Interval = 1000 };
    private readonly IdleFilter _idleFilter;
    private bool _inShowcase;

    /// <param name="clock">Only tests pass this, to run the attract loop's idle wait without waiting.</param>
    public MainForm(GalleryService service, bool showWelcome, PageKind? startPage = null, IClock? clock = null)
    {
        _service = service;
        Imaging.ImageCache.Thumbnails = service.Thumbnails;
        _idle = new InactivityMonitor(InactivityMonitor.ShowcaseTimeout, clock);
        _idleFilter = new IdleFilter(_idle);
        MinimumSize = new Size(1000, 680);
        Size = new Size(1240, 800);
        StartPosition = FormStartPosition.CenterScreen;

        // ---- Content area ----
        _content = new Panel { Dock = DockStyle.Fill };
        var divider = new Panel { Dock = DockStyle.Left, Width = 1 }.WithRole(ThemeRole.Divider);

        // ---- Sidebar ----
        var sidebar = new Panel { Dock = DockStyle.Left, Width = SidebarWidth, Padding = new Padding(16, 18, 16, 16) }
            .WithRole(ThemeRole.Sidebar);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        sidebar.Controls.Add(layout);

        void Row(Control c, SizeType size = SizeType.AutoSize, float height = 0)
        {
            layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(size, height));
            layout.Controls.Add(c, 0, layout.RowCount - 1);
        }

        Row(new Label { Text = "MODE", Font = Fonts.SmallBold, AutoSize = true, Margin = new Padding(2, 0, 0, 6) }.WithRole(ThemeRole.Muted));

        _mode = new SegmentedControl { Items = ["Owner", "Exhibit"], Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 8) };
        _mode.SelectionChanging += OnModeRequested;
        Row(_mode);

        _viewOnly = new TagLabel("View only") { Margin = new Padding(2, 0, 0, 8) };
        Row(_viewOnly);

        Row(new Panel { Height = 10, Margin = Padding.Empty });
        AddNav(PageKind.Home, "H", "Home");
        AddNav(PageKind.Showcase, "S", "Showcase");
        AddNav(PageKind.Profile, "P", "Profile");

        void AddNav(PageKind kind, string letter, string text)
        {
            var item = new NavItem(letter, text) { Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 6) };
            item.Click += (_, _) => Navigate(kind);
            _nav[kind] = item;
            Row(item);
        }

        Row(new Panel { Margin = Padding.Empty }, SizeType.Percent, 100);

        _saveStatus = new Label { AutoSize = true, Font = Fonts.Small, Margin = new Padding(2, 0, 0, 10) }.WithRole(ThemeRole.Muted);
        Row(_saveStatus);
        Row(new Panel { Height = 1, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 12) }.WithRole(ThemeRole.Divider));

        // Settings replaces the old dark mode switch at the bottom of the sidebar.
        var settings = new NavItem("\uE713", "Settings", new Font("Segoe MDL2 Assets", 9f * UiScale.Factor)) { Dock = DockStyle.Top, Margin = Padding.Empty };
        settings.Click += (_, _) => Navigate(PageKind.Settings);
        _nav[PageKind.Settings] = settings;
        Row(settings);

        // Dock order: the fill panel must be added first so the left panels take their space.
        Controls.Add(_content);
        Controls.Add(divider);
        Controls.Add(sidebar);

        // ---- Events ----
        _service.Changed += OnGalleryChanged;
        _service.ModeChanged += OnModeChanged;
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            _saveStatus.Text = "All changes saved";
        };
        // Attract loop: in Exhibit mode, two idle minutes start a self-playing "Showcase everything".
        _attractTimer.Tick += (_, _) => MaybeStartAttractLoop();
        Shown += (_, _) =>
        {
            Application.AddMessageFilter(_idleFilter);
            _idle.Touch();
            _attractTimer.Start();
            Imaging.PreviewBackfill.Start(_service);
        };
        FormClosed += (_, _) =>
        {
            Application.RemoveMessageFilter(_idleFilter);
            _attractTimer.Dispose();
            _service.Changed -= OnGalleryChanged;
            _service.ModeChanged -= OnModeChanged;
            _saveTimer.Dispose();
        };

        Motion.SetEnabled(service.Gallery.Settings.AnimationsEnabled);

        // Scale the window to the UI scale before any page is added (pages scale themselves as they're built).
        ApplyUiScale();

        UpdateMode();
        if (startPage is PageKind start)
        {
            Navigate(start);
        }
        else if (showWelcome && !service.Gallery.Profile.IsSaved)
        {
            ((ProfilePage)GetPage(PageKind.Profile)).ShowWelcome = true;
            Navigate(PageKind.Profile);
        }
        else
        {
            Navigate(PageKind.Home);
        }
    }

    public PageKind CurrentPage => _current;

    /// <summary>
    /// True when the window closed only to be rebuilt at a new UI scale; the program opens a new
    /// main window on the Settings page.
    /// </summary>
    public bool RestartRequested { get; private set; }

    public void Navigate(PageKind kind)
    {
        if (kind == PageKind.Showcase)
        {
            StartShowcaseFromSidebar();
            return;
        }

        PageBase page = GetPage(kind);
        _current = kind;
        foreach (var (k, item) in _nav)
            item.Selected = k == kind;

        if (_content.Controls.Contains(page))
        {
            page.OnNavigatedTo();
            return;
        }

        void Swap()
        {
            _content.SuspendLayout();
            _content.Controls.Clear();
            _content.Controls.Add(page);
            ThemeManager.Apply(page);
            _content.ResumeLayout();
            page.OnNavigatedTo();
        }

        // Fade from the old page to the new one (instant with animations off, or for the first page).
        if (_content.Controls.Count > 0)
            Crossfade.Swap(_content, Swap);
        else
            Swap();
    }

    private PageBase GetPage(PageKind kind)
    {
        if (!_pages.TryGetValue(kind, out PageBase? page))
        {
            page = kind switch
            {
                PageKind.Profile => new ProfilePage(_service, this),
                PageKind.Settings => new SettingsPage(_service, this),
                _ => new HomePage(_service, this),
            };
            UiScale.Apply(page);
            _pages[kind] = page;
        }
        return page;
    }

    // ---- Exhibits and Showcase ----

    public void CreateExhibit()
    {
        Exhibit? created = null;
        using var dialog = new TextPromptDialog("New exhibit", "Exhibit name", "", Core.Rules.Limits.ExhibitNameMax,
            name => created = _service.CreateExhibit(name), okText: "Create");
        if (dialog.ShowDialog(this) == DialogResult.OK && created is not null)
            OpenExhibitEditor(created);
    }

    public void OpenExhibitEditor(Exhibit exhibit)
    {
        if (!_service.IsOwnerMode)
            return;
        using var editor = new ExhibitEditorForm(_service, exhibit);
        editor.ShowDialog(this);
        RefreshCurrentPage();
    }

    /// <summary>An exhibit card's Start showcase: just that exhibit.</summary>
    public void StartShowcase(Exhibit exhibit)
    {
        SlideshowPlayer<Photo>? player = null;
        if (UiErrors.Run(this, () => player = _service.StartShowcase(exhibit), "Starting the showcase"))
            RunShowcase(exhibit, player!, autoplay: false);
    }

    /// <summary>The sidebar's Showcase: every exhibit visitors can see, one after another.</summary>
    private void StartShowcaseFromSidebar()
    {
        if (!_service.CanShowcaseAll)
        {
            MessageDialog.Show(this, _service.IsOwnerMode
                ? "There's nothing to show yet. Add photos to an exhibit, then start the showcase."
                : "There are no exhibits to show yet.", "Showcase");
            return;
        }
        SlideshowPlayer<Photo>? player = null;
        if (UiErrors.Run(this, () => player = _service.StartShowcaseAll(), "Starting the showcase"))
            RunShowcase(null, player!, autoplay: false);
    }

    private void RunShowcase(Exhibit? exhibit, SlideshowPlayer<Photo> player, bool autoplay)
    {
        _inShowcase = true;
        ShowcaseOutcome outcome;
        try
        {
            // A person starting it gets the start screen; the attract loop plays straight away.
            using var showcase = new ShowcaseForm(_service, exhibit, player, clock: null, autoplay, startScreen: !autoplay);
            showcase.ShowDialog(this);
            outcome = showcase.Outcome;
        }
        finally
        {
            _inShowcase = false;
            _idle.Touch();
        }
        // Back to studio and the 2-minute idle timeout both return to Home.
        if (outcome != ShowcaseOutcome.Exited || _current != PageKind.Profile)
            Navigate(PageKind.Home);
        RefreshCurrentPage();
    }

    /// <summary>
    /// The attract loop: in Exhibit mode with the setting on, after two minutes with no key press,
    /// click or mouse movement, start "Showcase everything" playing by itself. Never while a
    /// dialog is open.
    /// </summary>
    private void MaybeStartAttractLoop()
    {
        if (_inShowcase || _service.IsOwnerMode || !_service.Gallery.Settings.AttractLoopEnabled || !_idle.IsExpired)
            return;
        bool dialogOpen = Application.OpenForms.Cast<Form>().Any(f => f != this && f.Visible);
        if (dialogOpen || !_service.CanShowcaseAll)
            return;
        RunShowcase(null, _service.StartShowcaseAll(), autoplay: true);
    }

    // ---- Closing in Exhibit mode ----

    private const int WmSysCommand = 0x0112;
    private const int ScClose = 0xF060;

    /// <summary>
    /// In Exhibit mode the window can't be closed without the PIN: the close button, Alt+F4 and the
    /// taskbar's Close all ask for it. (Closing from code, as the app does to rebuild itself, and
    /// Windows shutting down are not affected.)
    /// </summary>
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmSysCommand && ((int)m.WParam & 0xFFF0) == ScClose && !_service.IsOwnerMode)
        {
            using var prompt = new PinPromptForm(_service, closingApp: true);
            if (prompt.ShowDialog(this) != DialogResult.OK)
                return;
        }
        base.WndProc(ref m);
    }

    /// <summary>Counts key presses, clicks, wheel and mouse movement as activity for the attract loop.</summary>
    private sealed class IdleFilter(InactivityMonitor idle) : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg is 0x0100 or 0x0104 or 0x0200 or 0x0201 or 0x0204 or 0x020A)
                idle.Touch();
            return false;
        }
    }

    private void RefreshCurrentPage()
    {
        if (_pages.TryGetValue(_current, out PageBase? page))
            page.OnNavigatedTo();
    }

    // ---- Mode ----

    private void OnModeRequested(object? sender, SegmentChangingEventArgs e)
    {
        // The control never changes itself: the service decides, then UpdateMode() reflects it.
        e.Cancel = true;
        if (e.NewIndex == (int)AppMode.Exhibit)
        {
            UiErrors.Run(this, _service.SwitchToExhibitMode, "Switching to Exhibit mode");
        }
        else
        {
            using var prompt = new PinPromptForm(_service);
            prompt.ShowDialog(this);
        }
    }

    private void OnModeChanged(object? sender, EventArgs e) => UpdateMode();

    private void UpdateMode()
    {
        bool exhibit = _service.Mode == AppMode.Exhibit;
        _mode.SelectedIndex = (int)_service.Mode;
        _viewOnly.Visible = exhibit;
        MinimizeBox = !exhibit; // visitors can't tuck the app away
        Text = exhibit ? "Unarchived - Exhibit" : "Unarchived - Studio";
        foreach (PageBase page in _pages.Values)
            page.OnModeChanged();
    }

    // ---- Saving, dark mode and UI scale ----

    private void OnGalleryChanged(object? sender, EventArgs e) => UiThread.Post(this, AfterGalleryChanged);

    private void AfterGalleryChanged()
    {
        _saveStatus.Text = "Saving...";
        _saveTimer.Stop();
        _saveTimer.Start();

        // Keep the palette and motion in step with the saved settings, however they changed.
        ThemeManager.SetDarkMode(_service.Gallery.Settings.DarkMode);
        Motion.SetEnabled(_service.Gallery.Settings.AnimationsEnabled);

        // A new UI scale needs the window rebuilt at the new sizes.
        if (UiScale.Set(_service.Gallery.Settings.UiScalePercent))
        {
            RestartRequested = true;
            BeginInvoke(Close);
            return;
        }

        if (_pages.TryGetValue(_current, out PageBase? page))
            page.OnGalleryChanged();
    }
}
