using Unarchived.App.Controls;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Services;

namespace Unarchived.App.Pages;

/// <summary>
/// Home: profile strip, "Your exhibits" with counts, search by name or tag, + New exhibit (Owner),
/// and a grid of exhibit cards. Owner mode: a card opens the editor. Exhibit mode: it opens the Showcase.
/// </summary>
public sealed class HomePage : PageBase
{
    private const int MinCardWidth = 250;
    private const int MaxCardWidth = 340;
    private const int Gap = 20;

    private readonly INavigator _navigator;
    private readonly ProfileStrip _strip;
    private readonly Label _title;
    private readonly Label _counts;
    private readonly TagLabel _viewOnly;
    private readonly TextBox _search;
    private readonly PillButton _newExhibit;
    private readonly FlowLayoutPanel _cards;
    private readonly Panel _empty;
    private readonly Label _emptyText;
    private readonly PillButton _emptyNew;
    private readonly Label _hint;

    public HomePage(GalleryService service, INavigator navigator)
        : base(service)
    {
        _navigator = navigator;

        _strip = new ProfileStrip(navigator) { Dock = DockStyle.Top };

        // Header: title + counts on the left, "View only" on the right in Exhibit mode.
        _title = new Label { AutoSize = true, Font = Fonts.Display, Margin = new Padding(0, 22, 0, 0) }.WithRole(ThemeRole.Heading);
        _counts = new Label { AutoSize = true, Margin = new Padding(3, 0, 0, 14) }.WithRole(ThemeRole.Muted);
        _viewOnly = new TagLabel("View only") { Anchor = AnchorStyles.Right, Margin = new Padding(0, 30, 0, 0) };

        // Search box (a borderless TextBox inside a rounded pill) and + New exhibit.
        _search = new TextBox
        {
            BorderStyle = BorderStyle.None,
            PlaceholderText = "Search exhibits or tags",
            Dock = DockStyle.Fill,
            AccessibleName = "Search exhibits or tags",
        }.WithRole(ThemeRole.SurfaceAlt);
        _search.TextChanged += (_, _) => RefreshCards();
        var searchPill = new RoundedPanel { Height = 40, Radius = 20, Padding = new Padding(18, 11, 18, 0), ShowBorder = false, UseAltSurface = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 16, 0) };
        searchPill.Controls.Add(_search);

        _newExhibit = new PillButton { Text = "+ New exhibit", Style = PillStyle.Primary, Height = 40, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        _newExhibit.FitToText(150);
        _newExhibit.Click += (_, _) => _navigator.CreateExhibit();

        var searchRow = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, Height = 40, Margin = new Padding(0, 0, 0, 22) };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchRow.Controls.Add(searchPill, 0, 0);
        searchRow.Controls.Add(_newExhibit, 1, 0);

        var header = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(_title, 0, 0);
        header.Controls.Add(_viewOnly, 1, 0);
        header.Controls.Add(_counts, 0, 1);

        _cards = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = true, Margin = Padding.Empty, Padding = new Padding(0, 20, 0, 0) };

        // Empty state.
        _empty = new Panel { Dock = DockStyle.Top, Height = 180, Visible = false };
        _emptyText = new Label { AutoSize = true, Font = Fonts.Section, Location = new Point(0, 30) }.WithRole(ThemeRole.Muted);
        _emptyNew = new PillButton { Text = "+ New exhibit", Style = PillStyle.Primary, Location = new Point(0, 70) };
        _emptyNew.FitToText(150);
        _emptyNew.Click += (_, _) => _navigator.CreateExhibit();
        _empty.Controls.AddRange([_emptyText, _emptyNew]);

        _hint = new Label { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 4, 0, 0) }.WithRole(ThemeRole.Muted);

        // Dock=Top stacks in reverse order of adding.
        Controls.Add(_hint);
        Controls.Add(_empty);
        Controls.Add(_cards);
        Controls.Add(searchRow);
        Controls.Add(header);
        Controls.Add(_strip);

        Resize += (_, _) => LayoutCards();
    }

    public override void OnNavigatedTo() => RefreshAll();

    public override void OnModeChanged() => RefreshAll();

    public override void OnGalleryChanged() => RefreshAll();

    private void RefreshAll()
    {
        bool owner = Service.IsOwnerMode;
        _strip.ShowProfile(Service.Gallery.Profile);
        _title.Text = owner ? "Your exhibits" : "Exhibits";
        _counts.Text = Service.GetStats().HeaderText;
        _viewOnly.Visible = !owner;
        _newExhibit.Visible = owner;
        _hint.Text = owner
            ? "Click a card to edit it. Right-click a card to delete it. Start showcase opens the full-screen view."
            : "Click a card to open it in Showcase.";
        RefreshCards();
    }

    private void RefreshCards()
    {
        IReadOnlyList<Exhibit> exhibits = Service.SearchExhibits(_search.Text);
        bool owner = Service.IsOwnerMode;

        _cards.SuspendLayout();
        foreach (Control c in _cards.Controls.Cast<Control>().ToList())
            c.Dispose();
        _cards.Controls.Clear();

        foreach (Exhibit exhibit in exhibits)
        {
            var card = new ExhibitCard(Service.Summarize(exhibit));
            card.Opened += (_, _) =>
            {
                if (Service.IsOwnerMode)
                    _navigator.OpenExhibitEditor(exhibit);
                else if (card.Summary.CanShowcase)
                    _navigator.StartShowcase(exhibit);
            };
            card.StartShowcaseClicked += (_, _) => _navigator.StartShowcase(exhibit);
            if (owner)
                card.ContextMenuStrip = ThemedMenu.Create(("Delete exhibit", () => PhotoFlows.DeleteExhibit(FindForm()!, Service, exhibit)));
            _cards.Controls.Add(card);
        }
        _cards.ResumeLayout();

        bool none = exhibits.Count == 0;
        bool searching = !string.IsNullOrWhiteSpace(_search.Text);
        _empty.Visible = none;
        _emptyNew.Visible = none && owner && !searching;
        _emptyText.Text = searching
            ? $"No exhibits match “{_search.Text.Trim()}”."
            : owner ? "No exhibits yet. Create your first one to start adding photos." : "No exhibits yet.";
        _hint.Visible = !none;
        LayoutCards();
        ThemeManager.Apply(_cards);
    }

    /// <summary>Fits as many cards per row as the width allows, all the same width.</summary>
    private void LayoutCards()
    {
        // Each card carries its gap as a right margin, so a row of N cards needs N gaps.
        int available = _cards.ClientSize.Width - 2;
        int gap = LogicalToDeviceUnits(Gap);
        int min = LogicalToDeviceUnits(MinCardWidth);
        int columns = Math.Max(1, available / (min + gap));
        int width = Math.Min(LogicalToDeviceUnits(MaxCardWidth), available / columns - gap);
        foreach (ExhibitCard card in _cards.Controls.OfType<ExhibitCard>())
        {
            card.Margin = new Padding(0, 0, gap, gap);
            card.SetWidth(Math.Max(min, width));
        }
    }

    /// <summary>The short profile strip above the exhibits.</summary>
    private sealed class ProfileStrip : RoundedPanel
    {
        private readonly AvatarCircle _avatar = new() { Size = new Size(56, 56), Margin = new Padding(0, 0, 14, 0) };
        private readonly Label _name = new() { AutoSize = true, Font = Fonts.Section, Margin = new Padding(0, 2, 0, 2) };
        private readonly FlowLayoutPanel _chips = new() { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        private readonly LinkLabel _link = new() { AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 0, 18, 0) };
        private readonly PillButton _view = new() { Text = "View profile", Style = PillStyle.Secondary, Anchor = AnchorStyles.Right };
        private readonly LinkLabel _complete = new() { Text = "Complete your profile", AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
        private string? _socialLink;

        public ProfileStrip(INavigator navigator)
        {
            Height = 96;
            Padding = new Padding(18, 18, 18, 14);
            Margin = Padding.Empty;

            var info = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            info.Controls.AddRange([_name, _chips, _complete]);

            var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, Margin = Padding.Empty };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.Controls.Add(_avatar, 0, 0);
            row.Controls.Add(info, 1, 0);
            row.Controls.Add(_link, 2, 0);
            row.Controls.Add(_view, 3, 0);
            Controls.Add(row);

            _view.FitToText(130);
            _view.Click += (_, _) => navigator.Navigate(PageKind.Profile);
            _complete.LinkClicked += (_, _) => navigator.Navigate(PageKind.Profile);
            _link.LinkClicked += (_, _) => PhotoFlows.OpenLink(FindForm()!, _socialLink);
        }

        public void ShowProfile(Photographer profile)
        {
            _avatar.SetAvatar(profile.Initials, profile.AvatarPath);
            _name.Text = profile.DisplayName;
            _socialLink = profile.SocialLink;
            _link.Text = string.IsNullOrEmpty(profile.SocialLink) ? "" : "\U0001F517 " + profile.SocialLink;
            _link.Visible = !string.IsNullOrEmpty(profile.SocialLink);
            _complete.Visible = !profile.IsSaved;

            foreach (Control c in _chips.Controls.Cast<Control>().ToList())
                c.Dispose();
            _chips.Controls.Clear();
            if (profile.Specialties.Count == 0)
            {
                _chips.Controls.Add(new Label { Text = Photographer.PlaceholderSpecialties, AutoSize = true, Margin = Padding.Empty }.WithRole(ThemeRole.Muted));
            }
            else
            {
                foreach (string s in profile.Specialties)
                    _chips.Controls.Add(new TagLabel(s, filled: true) { Margin = new Padding(0, 0, 6, 0) });
            }
            ThemeManager.Apply(this);
        }
    }
}
