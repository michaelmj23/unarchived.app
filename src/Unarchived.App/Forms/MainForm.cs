using Unarchived.App.Controls;
using Unarchived.App.Pages;
using Unarchived.App.Showcase;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>
/// The main window: a sidebar (mode switch, navigation, save status, dark mode) and a content area
/// that shows one page at a time.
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
    private readonly ToggleSwitch _darkMode;
    private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 900 };
    private PageKind _current;
    private Exhibit? _lastShowcased;

    public MainForm(GalleryService service, bool showWelcome)
    {
        _service = service;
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

        var darkRow = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
        darkRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        darkRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        darkRow.Controls.Add(new Label { Text = "☾  Dark mode", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(2, 0, 0, 0) }, 0, 0);
        _darkMode = new ToggleSwitch { Text = "Dark mode", Anchor = AnchorStyles.Right, Margin = Padding.Empty, Checked = service.Gallery.Settings.DarkMode };
        _darkMode.CheckedChanged += OnDarkModeToggled;
        darkRow.Controls.Add(_darkMode, 1, 0);
        Row(darkRow);
        Row(new Label { Text = "Saved for all screens", AutoSize = true, Font = Fonts.Small, Margin = new Padding(2, 6, 0, 0) }.WithRole(ThemeRole.Muted));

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
        FormClosed += (_, _) =>
        {
            _service.Changed -= OnGalleryChanged;
            _service.ModeChanged -= OnModeChanged;
            _saveTimer.Dispose();
        };

        UpdateMode();
        if (showWelcome && !service.Gallery.Profile.IsSaved)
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

        if (!_content.Controls.Contains(page))
        {
            _content.SuspendLayout();
            _content.Controls.Clear();
            _content.Controls.Add(page);
            ThemeManager.Apply(page);
            _content.ResumeLayout();
        }
        page.OnNavigatedTo();
    }

    private PageBase GetPage(PageKind kind)
    {
        if (!_pages.TryGetValue(kind, out PageBase? page))
        {
            page = kind == PageKind.Profile ? new ProfilePage(_service, this) : new HomePage(_service, this);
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

    public void StartShowcase(Exhibit exhibit)
    {
        SlideshowPlayer<Photo>? player = null;
        if (!UiErrors.Run(this, () => player = _service.StartShowcase(exhibit), "Starting the showcase"))
            return;

        _lastShowcased = exhibit;
        ShowcaseOutcome outcome;
        using (var showcase = new ShowcaseForm(_service, exhibit, player!))
        {
            showcase.ShowDialog(this);
            outcome = showcase.Outcome;
        }
        // Back to studio and the 2-minute idle timeout both return to Home.
        if (outcome != ShowcaseOutcome.Exited || _current != PageKind.Profile)
            Navigate(PageKind.Home);
        RefreshCurrentPage();
    }

    /// <summary>The sidebar's Showcase item: the last exhibit shown, or the first one that can be shown.</summary>
    private void StartShowcaseFromSidebar()
    {
        Exhibit? target = _lastShowcased is not null && _service.VisibleExhibits.Contains(_lastShowcased)
            && _service.TryGetShowcaseBlocker(_lastShowcased, out _)
            ? _lastShowcased
            : _service.VisibleExhibits.FirstOrDefault(e => _service.TryGetShowcaseBlocker(e, out _));

        if (target is null)
        {
            MessageDialog.Show(this, _service.IsOwnerMode
                ? "There's nothing to show yet. Add photos to an exhibit, then start the showcase."
                : "There are no exhibits to show yet.", "Showcase");
            return;
        }
        StartShowcase(target);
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
        Text = exhibit ? "Unarchived - Exhibit" : "Unarchived - Studio";
        foreach (PageBase page in _pages.Values)
            page.OnModeChanged();
    }

    // ---- Saving and dark mode ----

    private void OnGalleryChanged(object? sender, EventArgs e) => UiThread.Post(this, AfterGalleryChanged);

    private void AfterGalleryChanged()
    {
        _saveStatus.Text = "Saving...";
        _saveTimer.Stop();
        _saveTimer.Start();

        // Keep the switch and the palette in step with the saved setting, however it changed.
        bool dark = _service.Gallery.Settings.DarkMode;
        if (_darkMode.Checked != dark)
            _darkMode.Checked = dark;
        ThemeManager.SetDarkMode(dark);
        if (_pages.TryGetValue(_current, out PageBase? page))
            page.OnGalleryChanged();
    }

    private void OnDarkModeToggled(object? sender, EventArgs e)
    {
        bool wanted = _darkMode.Checked;
        if (wanted == _service.Gallery.Settings.DarkMode)
            return;

        if (!UiErrors.Run(this, () => _service.SetDarkMode(wanted), "Changing dark mode"))
        {
            _darkMode.Checked = _service.Gallery.Settings.DarkMode;
            return;
        }
        ThemeManager.SetDarkMode(_service.Gallery.Settings.DarkMode);
    }
}
