using Unarchived.App.Controls;
using Unarchived.App.Forms;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.App.Pages;

/// <summary>
/// Profile: avatar, name, specialties and calculated stats on the left; About, the contact card
/// fields, the QR code, showcase toggles and Security on the right. Owner mode edits (each field
/// saves when you leave it); Exhibit mode is read-only, with the QR code and stats still shown.
/// </summary>
public sealed class ProfilePage : PageBase
{
    private readonly INavigator _navigator;
    private readonly Panel _banner;

    // Left card
    private readonly AvatarCircle _avatar = new() { Size = new Size(112, 112), Anchor = AnchorStyles.None, Margin = new Padding(0, 8, 0, 6) };
    private readonly LinkLabel _changePhoto = new() { Text = "Change photo", AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(0, 0, 0, 10) };
    private readonly Label _name = new() { AutoSize = true, Font = Fonts.Title, Anchor = AnchorStyles.None };
    private readonly Label _tagline = new() { AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(0, 2, 0, 10) };
    private readonly FlowLayoutPanel _chips = new() { AutoSize = true, WrapContents = true, MaximumSize = new Size(250, 0), Anchor = AnchorStyles.None, Margin = new Padding(0, 0, 0, 14) };
    private readonly PillButton _edit = new() { Text = "Edit profile", Style = PillStyle.Secondary, Anchor = AnchorStyles.None, Margin = new Padding(0, 0, 0, 18) };
    private readonly StatTile _exhibits = new("Exhibits");
    private readonly StatTile _photos = new("Photos");
    private readonly StatTile _hearts = new("Hearts");

    // Right side
    private readonly TextBox _bio = new() { Multiline = true, MaxLength = Limits.BioMax, Height = 84, Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox _email = Field(120);
    private readonly TextBox _social = Field(200);
    private readonly TextBox _website = Field(200);
    private readonly Dictionary<string, Label> _errors = [];
    private readonly PictureBox _qr = new() { Size = new Size(150, 150), SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.None, AccessibleName = "QR code for the social media link" };
    private readonly Label _qrNote = new() { AutoSize = true, MaximumSize = new Size(190, 0), Anchor = AnchorStyles.None, Margin = new Padding(0, 6, 0, 10) };
    private readonly PillButton _generateQr = new() { Text = "Generate QR", Style = PillStyle.Primary, Width = 180, Anchor = AnchorStyles.None };
    private readonly PillButton _saveQr = new() { Text = "Save as image", Style = PillStyle.Secondary, Width = 180, Anchor = AnchorStyles.None, Margin = new Padding(0, 8, 0, 0) };
    private readonly ToggleSwitch _showCard = new() { Text = "Show profile card at end of showcase" };
    private readonly ToggleSwitch _showContact = new() { Text = "Show contact details" };
    private readonly ToggleSwitch _showQr = new() { Text = "Show QR code in showcase" };
    private readonly TableLayoutPanel _toggles;
    private readonly FlowLayoutPanel _security;
    private readonly PillButton _done = new() { Text = "Done", Style = PillStyle.Primary, Height = 40 };
    private bool _loading;

    public ProfilePage(GalleryService service, INavigator navigator)
        : base(service)
    {
        _navigator = navigator;

        _banner = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(16, 13, 16, 0), Visible = false }.WithRole(ThemeRole.Banner);
        _banner.Controls.Add(new Label { Text = "Welcome. Fill in your profile to get started.", AutoSize = true, Font = Fonts.Label, Location = new Point(16, 13) });

        // ---- Left card ----
        var stats = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Anchor = AnchorStyles.None, Margin = Padding.Empty };
        stats.Controls.AddRange([_exhibits, _photos, _hearts]);
        _edit.FitToText(150);
        _edit.Click += (_, _) => EditProfile();
        _changePhoto.LinkClicked += (_, _) => ChangePhoto();

        var leftStack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true };
        foreach (Control c in new Control[] { _avatar, _changePhoto, _name, _tagline, _chips, _edit, stats })
        {
            leftStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            leftStack.Controls.Add(c);
        }
        leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        leftStack.Controls.Add(new Panel { Height = 1, Margin = Padding.Empty });
        var leftCard = new RoundedPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 20, 20, 20) };
        leftCard.Controls.Add(leftStack);
        _tagline.WithRole(ThemeRole.Muted);

        // ---- Right side ----
        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(0, 0, 8, 0) };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        // Scroll up and down only; the content always fits the width.
        right.HorizontalScroll.Maximum = 0;
        right.HorizontalScroll.Visible = false;
        right.AutoScroll = true;
        void Row(Control c)
        {
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(c);
        }

        Row(Caption("About"));
        Row(_bio);
        Row(ErrorLabel(Fields.Bio));

        // Contact card fields beside the QR panel.
        var contact = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Fill, AutoSize = true, Margin = Padding.Empty };
        void ContactRow(Control c)
        {
            contact.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            contact.Controls.Add(c);
        }
        ContactRow(new Label { Text = "Contact card (shown in Showcase)", AutoSize = true, Font = Fonts.Label, Margin = new Padding(0, 8, 0, 6) });
        ContactRow(Caption("Email"));
        ContactRow(_email);
        ContactRow(ErrorLabel(Fields.Email));
        ContactRow(Caption("Social media link"));
        ContactRow(_social);
        ContactRow(ErrorLabel(Fields.SocialLink));
        ContactRow(Caption("Website"));
        ContactRow(_website);
        ContactRow(ErrorLabel(Fields.Website));
        _social.PlaceholderText = "instagram.com/yourname";
        _website.PlaceholderText = "yourname.com";
        _email.PlaceholderText = "you@example.com";

        var qrStack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1 };
        foreach (Control c in new Control[] { new Label { Text = "QR code", Font = Fonts.Label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 8) }, _qr, _qrNote, _generateQr, _saveQr })
        {
            qrStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            qrStack.Controls.Add(c);
        }
        var qrCard = new RoundedPanel { Width = 230, Height = 340, Padding = new Padding(16), Margin = new Padding(24, 8, 0, 0) };
        qrCard.Controls.Add(qrStack);
        _qrNote.WithRole(ThemeRole.Muted);
        _generateQr.Click += (_, _) => GenerateQr();
        _saveQr.Click += (_, _) => SaveQr();

        var contactRow = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, AutoSize = true, Margin = Padding.Empty };
        contactRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        contactRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        contactRow.Controls.Add(contact, 0, 0);
        contactRow.Controls.Add(qrCard, 1, 0);
        Row(contactRow);

        _toggles = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 14, 0, 0) };
        _toggles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _toggles.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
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
        Row(_toggles);

        // Security (Owner mode only).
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
        Row(_security);

        _done.FitToText(130);
        _done.Anchor = AnchorStyles.Right;
        _done.Click += (_, _) => Done();

        // ---- Root ----
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(leftCard, 0, 0);
        var rightWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(28, 0, 0, 0) };
        rightWrap.Controls.Add(right);
        root.Controls.Add(rightWrap, 1, 0);
        root.Controls.Add(_done, 1, 1);

        var spacer = new Panel { Dock = DockStyle.Top, Height = 16 };
        Controls.Add(root);
        Controls.Add(spacer);
        Controls.Add(_banner);
        AutoScroll = false;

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

    private static Label Caption(string text) =>
        new Label { Text = text, AutoSize = true, Margin = new Padding(0, 6, 0, 4) }.WithRole(ThemeRole.Muted);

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

        // Exhibit mode: read-only. No Edit profile, toggles or Security; the QR code and stats still show.
        foreach (TextBox box in new[] { _bio, _email, _social, _website })
        {
            box.ReadOnly = !owner;
            box.TabStop = owner;
        }
        _edit.Visible = owner;
        _changePhoto.Visible = owner;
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
        string? url = ProfileRules.ToAbsoluteUrl(_social.Text) ?? Service.Gallery.Profile.SocialLinkUrl;
        bool hasLink = url is not null && Service.Gallery.Profile.SocialLinkUrl is not null;
        if (hasLink)
            _qr.Image = QrCodes.Create(Service.Gallery.Profile.SocialLinkUrl!, 8);

        _qr.Visible = hasLink;
        _qrNote.Text = hasLink ? "Opens the social media link" : "Add a social media link to create a QR code";
        _generateQr.Enabled = hasLink;
        _saveQr.Enabled = hasLink;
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

    /// <summary>A small rounded tile with a number and a label.</summary>
    private sealed class StatTile : RoundedPanel
    {
        private readonly Label _value = new() { AutoSize = false, Dock = DockStyle.Top, Height = 34, TextAlign = ContentAlignment.MiddleCenter, Font = Fonts.Title };

        public StatTile(string label)
        {
            UseAltSurface = true;
            ShowBorder = false;
            Radius = 10;
            Size = new Size(78, 76);
            Padding = new Padding(4, 8, 4, 6);
            Margin = new Padding(3);
            var caption = new Label { Text = label, AutoSize = false, Dock = DockStyle.Top, Height = 20, TextAlign = ContentAlignment.MiddleCenter, Font = Fonts.Small }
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
