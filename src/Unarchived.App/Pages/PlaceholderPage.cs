using Unarchived.App.Theming;
using Unarchived.Core.Services;

namespace Unarchived.App.Pages;

/// <summary>
/// Stand-in for a screen that is built in Phase 5. It shows the page title, live counts from the
/// gallery (so the shell can be checked end to end), and an optional welcome banner.
/// </summary>
public sealed class PlaceholderPage : PageBase
{
    private readonly PageKind _kind;
    private readonly Panel _banner;
    private readonly Label _title;
    private readonly Label _summary;

    public PlaceholderPage(GalleryService service, PageKind kind)
        : base(service)
    {
        _kind = kind;

        var stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Dock = DockStyle.Top,
        };

        _banner = new Panel { AutoSize = true, Padding = new Padding(16, 12, 16, 12), Margin = new Padding(0, 0, 0, 20), Visible = false }
            .WithRole(ThemeRole.Banner);
        _banner.Controls.Add(new Label
        {
            Text = "Welcome. Fill in your profile to get started.",
            AutoSize = true,
            Font = Fonts.Label,
            Location = new Point(_banner.Padding.Left, _banner.Padding.Top),
        });

        _title = new Label { AutoSize = true, Font = Fonts.Display, Margin = new Padding(0, 0, 0, 6) }.WithRole(ThemeRole.Heading);
        _summary = new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 24) }.WithRole(ThemeRole.Muted);
        var note = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(560, 0),
            Text = Note(kind),
        }.WithRole(ThemeRole.Muted);

        stack.Controls.AddRange([_banner, _title, _summary, note]);
        Controls.Add(stack);
        RefreshContent();
    }

    /// <summary>Shows the first-launch welcome message on the Profile page until the profile is saved.</summary>
    public bool ShowWelcome { get; set; }

    public override void OnNavigatedTo() => RefreshContent();

    public override void OnModeChanged() => RefreshContent();

    public override void OnGalleryChanged() => RefreshContent();

    private void RefreshContent()
    {
        GalleryStats stats = Service.GetStats();
        var profile = Service.Gallery.Profile;
        bool owner = Service.IsOwnerMode;

        _title.Text = _kind switch
        {
            PageKind.Home => owner ? "Your exhibits" : "Exhibits",
            PageKind.Showcase => "Showcase",
            _ => profile.DisplayName,
        };
        _summary.Text = _kind switch
        {
            PageKind.Profile => $"{stats.Exhibits} exhibits | {stats.Photos} photos | {stats.Hearts} hearts",
            _ => stats.HeaderText,
        };
        _banner.Visible = _kind == PageKind.Profile && ShowWelcome && !profile.IsSaved;
    }

    private static string Note(PageKind kind) => kind switch
    {
        PageKind.Home => "Exhibit cards, search and + New exhibit arrive in Phase 5. The counts above already come from your saved gallery.",
        PageKind.Showcase => "The full-screen Showcase arrives in Phase 5. You will start it from an exhibit card on Home.",
        _ => "The profile editor, contact card, QR code and Security section arrive in Phase 5.",
    };
}
