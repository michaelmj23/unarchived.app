using Unarchived.App.Controls;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;

namespace Unarchived.App.Showcase;

/// <summary>
/// The contact card shown after the last photo (when "Show profile card at end of showcase" is on):
/// name, specialties, social link, and email and website when "Show contact details" is on. The QR
/// code appears when "Show QR code in showcase" is on.
/// </summary>
public sealed class ContactCardView : UserControl
{
    public ContactCardView(Photographer profile, AppSettings settings, Color background, Action next, Action previous)
    {
        BackColor = background;
        Color text = ShowcaseColors.TextOn(background);
        Color muted = ShowcaseColors.MutedOn(background);
        Dock = DockStyle.Fill;

        var card = new RoundedPanel { Padding = new Padding(36, 32, 36, 32), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(560, 0) };
        var avatar = new AvatarCircle { Size = new Size(84, 84), Margin = new Padding(0, 0, 0, 12) };
        avatar.SetAvatar(profile.Initials, profile.AvatarPath);

        var info = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = Padding.Empty };
        info.Controls.Add(avatar);
        info.Controls.Add(new Label { Text = profile.DisplayName, Font = Fonts.Title, AutoSize = true, Margin = new Padding(0, 0, 0, 8) });
        var chips = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 14) };
        foreach (string s in profile.Specialties)
            chips.Controls.Add(new TagLabel(s, filled: true) { Margin = new Padding(0, 0, 6, 0) });
        info.Controls.Add(chips);

        void Line(string label, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;
            info.Controls.Add(new Label { Text = label, Font = Fonts.Small, AutoSize = true, Margin = new Padding(0, 4, 0, 0) }.WithRole(ThemeRole.Muted));
            info.Controls.Add(new Label { Text = value, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
        }

        if (settings.ShowContactDetails)
            Line("Email", profile.Email);
        Line("Social media", profile.SocialLink);
        if (settings.ShowContactDetails)
            Line("Website", profile.Website);

        var layout = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Location = new Point(36, 32), Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        info.MinimumSize = new Size(280, 0);
        info.Margin = new Padding(0, 0, 32, 0);
        layout.Controls.Add(info, 0, 0);

        if (settings.ShowQrCodeInShowcase && profile.SocialLinkUrl is string url)
        {
            var qr = new PictureBox { Image = QrCodes.Create(url, 8), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(170, 170), Anchor = AnchorStyles.Top, AccessibleName = "QR code for the social media link" };
            var qrStack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
            qrStack.Controls.Add(qr);
            qrStack.Controls.Add(new Label { Text = "Scan to follow", AutoSize = true, Font = Fonts.Small, Anchor = AnchorStyles.Top, Margin = new Padding(0, 6, 0, 0) }
                .WithRole(ThemeRole.Muted));
            layout.Controls.Add(qrStack, 1, 0);
            Disposed += (_, _) => qr.Image?.Dispose();
        }
        card.Controls.Add(layout);

        var heading = new Label { Text = "Thanks for visiting", Font = Fonts.Display, AutoSize = true, ForeColor = text, BackColor = background };
        var hint = new Label { Text = "Press → for the most loved photos  |  Esc to exit", AutoSize = true, ForeColor = muted, BackColor = background };

        var nextButton = new PillButton { Text = "Most loved ›", Style = PillStyle.Primary };
        nextButton.FitToText(150);
        nextButton.Click += (_, _) => next();
        var backButton = new PillButton { Text = "‹ Back", Style = PillStyle.Secondary };
        backButton.FitToText(110);
        backButton.Click += (_, _) => previous();

        Controls.AddRange([heading, card, hint, backButton, nextButton]);
        Resize += (_, _) =>
        {
            card.Location = new Point((Width - card.Width) / 2, (Height - card.Height) / 2);
            heading.Location = new Point((Width - heading.Width) / 2, card.Top - heading.Height - 24);
            hint.Location = new Point((Width - hint.Width) / 2, card.Bottom + 20);
            backButton.Location = new Point(card.Left, hint.Bottom + 16);
            nextButton.Location = new Point(card.Right - nextButton.Width, hint.Bottom + 16);
        };
    }
}
