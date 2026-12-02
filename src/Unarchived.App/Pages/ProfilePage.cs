using Unarchived.App.Controls;
using Unarchived.App.Forms;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.App.Pages;

/// <summary>
/// Profile, top to bottom: a wide card with the avatar, name, specialties and calculated stats;
/// About and the contact card beside the QR code; then the showcase options and Security.
/// Owner mode edits (each field saves when you leave it). Exhibit mode is read-only and shows the
/// About and contact details as plain text, plus a "Scan QR" button.
/// </summary>
public sealed class ProfilePage : PageBase
{
    private const int CardGap = 20;

    private readonly INavigator _navigator;
    private readonly Panel _banner;

    // Header card
    private readonly AvatarCircle _avatar = new() { Size = new Size(128, 128), Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 28, 0) };
    private readonly LinkLabel _changePhoto = new() { Text = "Change photo", AutoSize = true, Margin = new Padding(16, 11, 0, 0) };
    private readonly Label _name = new() { AutoSize = true, Font = Fonts.Display, Margin = new Padding(0, 0, 0, 2) };
    private readonly Label _tagline = new() { AutoSize = true, Font = Fonts.Section, Margin = new Padding(2, 0, 0, 10) };
    private readonly FlowLayoutPanel _chips = new() { AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 12) };
    private readonly PillButton _edit = new() { Text = "Edit profile", Style = PillStyle.Secondary, Margin = Padding.Empty };
    private readonly StatTile _exhibits = new("Exhibits");
    private readonly StatTile _photos = new("Photos");
    private readonly StatTile _hearts = new("Hearts");

    // About and contact: text boxes for the owner, plain text for visitors.
    private readonly TextBox _bio = new() { Multiline = true, MaxLength = Limits.BioMax, Height = 96, Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox _email = Field(120);
    private readonly TextBox _social = Field(200);
    private readonly TextBox _website = Field(200);
    private readonly Label _bioView = ViewLabel(Fonts.Section);
    private readonly Label _emailView = ViewLabel(Fonts.Section);
    private readonly Label _socialView = ViewLabel(Fonts.Section);
    private readonly Label _websiteView = ViewLabel(Fonts.Section);
    private readonly Dictionary<TextBox, (Label Caption, Label View)> _pairs = [];
    private readonly Label _contactTitle = new() { Text = "Contact card (shown in Showcase)", AutoSize = true, Font = Fonts.Label, Margin = new Padding(0, 18, 0, 2) };
    private readonly Dictionary<string, Label> _errors = [];

    // QR card
    private readonly PictureBox _qr = new() { Size = new Size(180, 180), SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.None, AccessibleName = "QR code for the social media link" };
    private readonly Label _qrNote = new() { AutoSize = true, MaximumSize = new Size(220, 0), Anchor = AnchorStyles.None, Margin = new Padding(0, 8, 0, 12) };
    private readonly PillButton _generateQr = new() { Text = "Generate QR", Style = PillStyle.Primary, Width = 200, Anchor = AnchorStyles.None };
    private readonly PillButton _saveQr = new() { Text = "Save as image", Style = PillStyle.Secondary, Width = 200, Anchor = AnchorStyles.None, Margin = new Padding(0, 8, 0, 0) };
    private readonly PillButton _scanQr = new() { Text = "Scan QR", Style = PillStyle.Primary, Width = 200, Height = 44, Anchor = AnchorStyles.None };

    // Showcase options and Security (Owner mode)
    private readonly ToggleSwitch _showCard = new() { Text = "Show profile card at end of showcase" };
    private readonly ToggleSwitch _showContact = new() { Text = "Show contact details" };
    private readonly ToggleSwitch _showQr = new() { Text = "Show QR code in showcase" };
    private readonly TableLayoutPanel _toggles;
    private readonly FlowLayoutPanel _security;
    private readonly CardPanel _optionsCard;
    private readonly PillButton _done = new() { Text = "Done", Style = PillStyle.Primary, Height = 40 };
    private bool _loading;

    public ProfilePage(GalleryService service, INavigator navigator)
        : base(service)
    {
        _navigator = navigator;
        AutoScroll = true;

        _banner = new Panel { Dock = DockStyle.Fill, Height = 46, Padding = new Padding(16, 13, 16, 0), Margin = new Padding(0, 0, 0, CardGap), Visible = false }
            .WithRole(ThemeRole.Banner);
        _banner.Controls.Add(new Label { Text = "Welcome. Fill in your profile to get started.", AutoSize = true, Font = Fonts.Label, Location = new Point(16, 13) });

        // ---- Header card: avatar | name, tagline, specialties, Edit profile | stats ----
        _edit.FitToText(150);
        _edit.Click += (_, _) => EditProfile();
        _changePhoto.LinkClicked += (_, _) => ChangePhoto();
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        actions.Controls.AddRange([_edit, _changePhoto]);
        var identity = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
        identity.Controls.AddRange([_name, _tagline, _chips, actions]);
        _tagline.WithRole(ThemeRole.Muted);

        var stats = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
        stats.Controls.AddRange([_exhibits, _photos, _hearts]);

        var header = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(_avatar, 0, 0);
        header.Controls.Add(identity, 1, 0);
        header.Controls.Add(stats, 2, 0);
        var headerCard = new CardPanel(header, new Padding(28, 24, 28, 24)) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, CardGap) };

        // ---- About and contact card ----
        var about = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Margin = Padding.Empty };
        about.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void AboutRow(Control c)
        {
            about.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            about.Controls.Add(c);
        }
        AboutRow(new Label { Text = "About", AutoSize = true, Font = Fonts.Label, Margin = new Padding(0, 0, 0, 6) });
        AboutRow(_bio);
        AboutRow(_bioView);
        AboutRow(ErrorLabel(Fields.Bio));
        AboutRow(_contactTitle);
        AddContactField(AboutRow, "Email", _email, _emailView, Fields.Email, "you@example.com");
        AddContactField(AboutRow, "Social media link", _social, _socialView, Fields.SocialLink, "instagram.com/yourname");
        AddContactField(AboutRow, "Website", _website, _websiteView, Fields.Website, "yourname.com");
        _pairs[_bio] = (new Label(), _bioView);
        var aboutCard = new CardPanel(about, new Padding(24, 20, 24, 20)) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, CardGap, 0) };
        aboutCard.Resize += (_, _) => FitViewLabels(aboutCard.Width - aboutCard.Padding.Horizontal);

        // ---- QR card ----
        var qrStack = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Margin = Padding.Empty };
        qrStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (Control c in new Control[] { new Label { Text = "QR code", Font = Fonts.Label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 10) }, _qr, _qrNote, _scanQr, _generateQr, _saveQr })
        {
            qrStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            qrStack.Controls.Add(c);
        }
        var qrCard = new CardPanel(qrStack, new Padding(20)) { Dock = DockStyle.Fill, Margin = Padding.Empty };
        _qrNote.WithRole(ThemeRole.Muted);
        _generateQr.Click += (_, _) => GenerateQr();
        _saveQr.Click += (_, _) => SaveQr();
        _scanQr.Click += (_, _) => QrFullscreenForm.ShowFor(FindForm()!, Service.Gallery.Profile);
        _qr.Cursor = Cursors.Hand;
        _qr.Click += (_, _) => QrFullscreenForm.ShowFor(FindForm()!, Service.Gallery.Profile);

        var middle = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, CardGap) };
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270));
        middle.Controls.Add(aboutCard, 0, 0);
        middle.Controls.Add(qrCard, 1, 0);

        // ---- Showcase options and Security (Owner mode) ----
        _toggles = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
        _toggles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _toggles.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _toggles.Controls.Add(new Label { Text = "Showcase", AutoSize = true, Font = Fonts.Label, Margin = new Padding(0, 0, 0, 10) }, 0, 0);
        _toggles.SetColumnSpan(_toggles.GetControlFromPosition(0, 0)!, 2);
        _toggles.RowCount = 1;
        foreach (ToggleSwitch t in new[] { _showCard, _showContact, _showQr })
        {
            _toggles.RowCount++;
            _toggles.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _toggles.Controls.Add(new Label { Text = t.Text, AutoSize = true, Margin = new Padding(0, 3, 0, 12) }, 0, _toggles.RowCount - 1);
            t.Margin = new Padding(0, 0, 0, 12);
            _toggles.Controls.Add(t, 1, _toggles.RowCount - 1);
        }
        _showCard.CheckedChanged += (_, _) => Toggle(_showCard, Service.SetShowProfileCardAtEnd, () => Service.Gallery.Settings.ShowProfileCardAtEnd);
        _showContact.CheckedChanged += (_, _) => Toggle(_showContact, Service.SetShowContactDetails, () => Service.Gallery.Settings.ShowContactDetails);
        _showQr.CheckedChanged += (_, _) => Toggle(_showQr, Service.SetShowQrCodeInShowcase, () => Service.Gallery.Settings.ShowQrCodeInShowcase);

        var changePin = new PillButton { Text = "Change PIN", Style = PillStyle.Secondary, Margin = new Padding(0, 0, 10, 0) };
        changePin.FitToText(130);
        changePin.Click += (_, _) => ShowDialog(new ChangePinDialog(Service));
        var changeQuestion = new PillButton { Text = "Change security question", Style = PillStyle.Secondary };
        changeQuestion.FitToText(200);
        changeQuestion.Click += (_, _) => ShowDialog(new ChangeQuestionDialog(Service));
        _security = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
        _security.Controls.Add(new Label { Text = "Security", Font = Fonts.Label, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
        _security.Controls.Add(new Label { Text = "Both ask for your current PIN.", AutoSize = true, Margin = new Padding(0, 0, 0, 8) }.WithRole(ThemeRole.Muted));
        var securityButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        securityButtons.Controls.AddRange([changePin, changeQuestion]);
        _security.Controls.Add(securityButtons);

        var options = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Margin = Padding.Empty };
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        options.Controls.Add(_toggles);
        options.Controls.Add(_security);
        _optionsCard = new CardPanel(options, new Padding(24, 20, 24, 20)) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, CardGap) };

        _done.FitToText(130);
        _done.Anchor = AnchorStyles.Right;
        _done.Click += (_, _) => Done();

        // ---- Page: everything stacks top to bottom and the page scrolls ----
        var root = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, Margin = Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (Control c in new Control[] { _banner, headerCard, middle, _optionsCard, _done })
        {
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(c);
        }
        Controls.Add(root);

        // ---- Autosave ----
        _bio.Leave += (_, _) => SaveIfChanged(Fields.Bio, _bio.Text, Service.Gallery.Profile.Bio, () => Service.SetProfileBio(_bio.Text));
        _email.Leave += (_, _) => SaveIfChanged(Fields.Email, _email.Text, Service.Gallery.Profile.Email, () => Service.SetProfileEmail(_email.Text));
        _social.Leave += (_, _) =>
        {
            if (SaveIfChanged(Fields.SocialLink, _social.Text, Service.Gallery.Profile.SocialLink, () => Service.SetProfileSocialLink(_social.Text)))
                GenerateQr();
        };
        _website.Leave += (_, _) => SaveIfChanged(Fields.Website, _website.Text, Service.Gallery.Profile.Website, () => Service.SetProfileWebsite(_website.Text));
    }

    /// <summary>Shows the first-launch welcome message until the profile is saved.</summary>
    public bool ShowWelcome { get; set; }

    public override void OnNavigatedTo() => Reload(fields: true);

    public override void OnModeChanged() => Reload(fields: true);

    public override void OnGalleryChanged() => Reload(fields: false);

    // ---- Building blocks ----

    private static TextBox Field(int maxLength) => new() { MaxLength = maxLength, BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Top };

    private static Label ViewLabel(Font font) => new() { AutoSize = true, Font = font, Margin = new Padding(0, 0, 0, 4), Visible = false };

    private static Label Caption(string text) =>
        new Label { Text = text, AutoSize = true, Margin = new Padding(0, 8, 0, 4) }.WithRole(ThemeRole.Muted);

    private void AddContactField(Action<Control> row, string caption, TextBox box, Label view, string field, string placeholder)
    {
        Label captionLabel = Caption(caption);
        box.PlaceholderText = placeholder;
        row(captionLabel);
        row(box);
        row(view);
        row(ErrorLabel(field));
        _pairs[box] = (captionLabel, view);
    }

    private void FitViewLabels(int width)
    {
        foreach (var (_, view) in _pairs.Values)
            view.MaximumSize = new Size(Math.Max(120, width), 0);
    }

    private Label ErrorLabel(string field)
    {
        var label = new Label { AutoSize = true, Visible = false, Margin = new Padding(0, 2, 0, 4) }.WithRole(ThemeRole.Error);
        _errors[field] = label;
        return label;
    }

    private void ShowError(string field, string? message)
    {
        _errors[field].Text = message ?? "";
        _errors[field].Visible = message is not null;
    }

    // ---- Loading ----

    private void Reload(bool fields)
    {
        Photographer profile = Service.Gallery.Profile;
        bool owner = Service.IsOwnerMode;
        _loading = true;

        _banner.Visible = ShowWelcome && !profile.IsSaved;
        _avatar.SetAvatar(profile.Initials, profile.AvatarPath);
        _name.Text = profile.DisplayName;
        _tagline.Text = Tagline(profile.Specialties);
        _tagline.Visible = _tagline.Text.Length > 0;

        foreach (Control c in _chips.Controls.Cast<Control>().ToList())
            c.Dispose();
        _chips.Controls.Clear();
        foreach (string s in profile.Specialties)
            _chips.Controls.Add(new TagLabel(s, filled: true) { Margin = new Padding(0, 0, 6, 6) });

        GalleryStats stats = Service.GetStats();
        _exhibits.Value = stats.Exhibits;
        _photos.Value = stats.Photos;
        _hearts.Value = stats.Hearts;

        if (fields)
        {
            _bio.Text = profile.Bio;
            _email.Text = profile.Email;
            _social.Text = profile.SocialLink;
            _website.Text = profile.Website;
            foreach (string f in _errors.Keys)
                ShowError(f, null);
        }

        _showCard.Checked = Service.Gallery.Settings.ShowProfileCardAtEnd;
        _showContact.Checked = Service.Gallery.Settings.ShowContactDetails;
        _showQr.Checked = Service.Gallery.Settings.ShowQrCodeInShowcase;

        // Owner: text boxes. Visitors: the same details as plain text, and nothing that is empty.
        bool contactDetails = Service.Gallery.Settings.ShowContactDetails;
        SetField(_bio, profile.Bio, owner, visibleToVisitors: true, emptyText: "No bio yet.");
        SetField(_email, profile.Email, owner, visibleToVisitors: contactDetails);
        SetField(_social, profile.SocialLink, owner, visibleToVisitors: true);
        SetField(_website, profile.Website, owner, visibleToVisitors: contactDetails);
        _contactTitle.Text = owner ? "Contact card (shown in Showcase)" : "Contact";
        _contactTitle.Visible = owner || _pairs.Where(p => p.Key != _bio).Any(p => p.Value.View.Visible);

        // Exhibit mode is view-only: no Edit profile, Change photo, toggles, Security or Done.
        _edit.Visible = owner;
        _changePhoto.Visible = owner;
        _optionsCard.Visible = owner;
        _toggles.Visible = owner;
        _security.Visible = owner;
        _done.Visible = owner;
        _generateQr.Visible = owner;
        _saveQr.Visible = owner;

        _loading = false;
        if (fields || _qr.Image is null)
            GenerateQr();
        ThemeManager.Apply(this);
    }

    private void SetField(TextBox box, string value, bool owner, bool visibleToVisitors, string? emptyText = null)
    {
        var (caption, view) = _pairs[box];
        box.ReadOnly = !owner;
        box.TabStop = owner;
        box.Visible = owner;
        bool showView = !owner && visibleToVisitors && (value.Length > 0 || emptyText is not null);
        view.Text = value.Length > 0 ? value : emptyText ?? "";
        view.Visible = showView;
        if (value.Length == 0)
            view.WithRole(ThemeRole.Muted);
        else
            view.WithRole(ThemeRole.Auto);
        if (box != _bio)
            caption.Visible = owner || showView;
    }

    /// <summary>"Street, portrait and night photographer" from the specialties.</summary>
    private static string Tagline(IReadOnlyList<string> specialties)
    {
        if (specialties.Count == 0)
            return "";
        var words = specialties.Select((s, i) => i == 0 ? s : s.ToLowerInvariant()).ToList();
        string joined = words.Count == 1 ? words[0] : string.Join(", ", words.Take(words.Count - 1)) + " and " + words[^1];
        return joined + " photographer";
    }

    // ---- Actions ----

    private bool SaveIfChanged(string field, string value, string current, Action save)
    {
        if (_loading || value.Trim() == current)
        {
            ShowError(field, null);
            return false;
        }
        try
        {
            save();
            ShowError(field, null);
            return true;
        }
        catch (RuleViolationException ex)
        {
            ShowError(field, ex.Message);
            return false;
        }
        catch (Exception ex)
        {
            UiErrors.Report(FindForm(), ex, "Saving the profile");
            return false;
        }
    }

    private void Toggle(ToggleSwitch toggle, Action<bool> apply, Func<bool> current)
    {
        if (_loading || toggle.Checked == current())
            return;
        if (!UiErrors.Run(FindForm(), () => apply(toggle.Checked), "Changing a showcase setting"))
            toggle.Checked = current();
    }

    private void EditProfile() => ShowDialog(new EditProfileDialog(Service));

    private void ShowDialog(Form dialog)
    {
        using (dialog)
            dialog.ShowDialog(FindForm());
    }

    private void ChangePhoto()
    {
        string? path = PhotoFlows.PickPhotos(FindForm()!, multiple: false, "Choose a profile photo").FirstOrDefault();
        if (path is null)
            return;
        string? old = Service.Gallery.Profile.AvatarPath;
        if (UiErrors.Run(FindForm(), () => Service.SetAvatar(path), "Changing the profile photo"))
            ImageCache.Forget(old);
    }

    private void GenerateQr()
    {
        _qr.Image?.Dispose();
        _qr.Image = null;
        string? url = Service.Gallery.Profile.SocialLinkUrl;
        bool hasLink = url is not null;
        if (hasLink)
            _qr.Image = QrCodes.Create(url!, 8);

        bool owner = Service.IsOwnerMode;
        _qr.Visible = hasLink;
        _qrNote.Text = hasLink
            ? (owner ? "Opens the social media link" : "Scan with your phone camera")
            : (owner ? "Add a social media link to create a QR code" : "No QR code yet");
        _generateQr.Enabled = hasLink;
        _saveQr.Enabled = hasLink;
        _scanQr.Visible = !owner && hasLink;
        DisabledTips.Set(_generateQr, hasLink ? null : "Add a social media link first.");
        DisabledTips.Set(_saveQr, hasLink ? null : "Add a social media link first.");
    }

    private void SaveQr()
    {
        if (Service.Gallery.Profile.SocialLinkUrl is not string url)
            return;
        using var dialog = new SaveFileDialog { Filter = "PNG image (*.png)|*.png", FileName = "profile-qr.png", Title = "Save QR code" };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        UiErrors.Run(FindForm(), () =>
        {
            using Bitmap qr = QrCodes.Create(url, 20);
            qr.Save(dialog.FileName, System.Drawing.Imaging.ImageFormat.Png);
        }, "Saving the QR code");
    }

    private void Done()
    {
        // Save whatever field is still focused first.
        Validate();
        try
        {
            Service.CompleteProfile();
        }
        catch (RuleViolationException ex)
        {
            MessageDialog.Show(FindForm(), ex.Message + " Use Edit profile to add it.");
            return;
        }
        if (_errors.Values.Any(l => l.Visible))
        {
            MessageDialog.Show(FindForm(), "Some fields have errors and weren't saved. Fix them or clear them first.");
            return;
        }
        ShowWelcome = false;
        _navigator.Navigate(PageKind.Home);
    }

    /// <summary>A rounded tile with a number and a label.</summary>
    private sealed class StatTile : RoundedPanel
    {
        private readonly Label _value = new() { AutoSize = false, Dock = DockStyle.Top, Height = 44, TextAlign = ContentAlignment.MiddleCenter, Font = Fonts.Display };

        public StatTile(string label)
        {
            UseAltSurface = true;
            ShowBorder = false;
            Radius = 12;
            Size = new Size(112, 96);
            Padding = new Padding(4, 12, 4, 8);
            Margin = new Padding(6, 0, 0, 0);
            var caption = new Label { Text = label, AutoSize = false, Dock = DockStyle.Top, Height = 24, TextAlign = ContentAlignment.MiddleCenter, Font = Fonts.Body }
                .WithRole(ThemeRole.Muted);
            Controls.Add(caption);
            Controls.Add(_value);
            AccessibleName = label;
        }

        public int Value
        {
            set
            {
                _value.Text = value.ToString();
                AccessibleDescription = value.ToString();
            }
        }
    }
}
