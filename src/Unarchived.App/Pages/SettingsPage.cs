using System.Diagnostics;
using Unarchived.App.Controls;
using Unarchived.App.Forms;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Services;

namespace Unarchived.App.Pages;

/// <summary>
/// Settings. Appearance (dark mode, UI scale, animations) is open to everyone, including visitors in
/// Exhibit mode. Showcase options and Security are Owner mode only. About shows which build this is.
/// </summary>
public sealed class SettingsPage : PageBase
{
    private const int CardGap = 20;

    private readonly ToggleSwitch _darkMode = new() { Text = "Dark mode" };
    private readonly SegmentedControl _uiScale = new() { Width = 360, Height = 34, AccessibleName = "UI scale" };
    private readonly ToggleSwitch _animations = new() { Text = "Animations" };
    private readonly ToggleSwitch _showCard = new() { Text = "Show profile card at end of showcase" };
    private readonly ToggleSwitch _showContact = new() { Text = "Show contact details" };
    private readonly ToggleSwitch _showQr = new() { Text = "Show QR code in showcase" };
    private readonly ToggleSwitch _attract = new() { Text = "Play by itself when idle" };
    private readonly CardPanel _showcaseCard;
    private readonly CardPanel _securityCard;
    private readonly Label _dataFolder = new() { AutoSize = true, Margin = new Padding(0, 2, 0, 8) };
    private readonly PillButton _openFolder = new() { Text = "Open data folder", Style = PillStyle.Secondary };
    private bool _loading;

    public SettingsPage(GalleryService service, INavigator navigator)
        : base(service)
    {
        AutoScroll = true;

        var title = new Label { Text = "Settings", AutoSize = true, Font = Fonts.Display, Margin = new Padding(0, 0, 0, 18) }.WithRole(ThemeRole.Heading);

        // ---- Appearance ----
        _uiScale.Items = AppSettings.UiScales.Select(s => $"{s}%").ToArray();
        _uiScale.SelectionChanging += (_, e) =>
        {
            // The window is rebuilt at the new size once the setting is saved.
            e.Cancel = true;
            int percent = AppSettings.UiScales[e.NewIndex];
            UiErrors.Run(FindForm(), () => Service.SetUiScale(percent), "Changing the UI scale");
        };
        var appearance = Section("Appearance", "Saved for all screens. Visitors in Exhibit mode can change these too.");
        AddRow(appearance, "Dark mode", "Dark backgrounds on every screen.", _darkMode);
        AddRow(appearance, "UI scale", "Makes text and controls larger or smaller. The window redraws when you change it.", _uiScale);
        AddRow(appearance, "Animations", "Smooth fades and slides between screens and photos. Turn off for instant changes.", _animations);
        _darkMode.CheckedChanged += (_, _) => Toggle(_darkMode, Service.SetDarkMode, () => Service.Gallery.Settings.DarkMode);
        _animations.CheckedChanged += (_, _) => Toggle(_animations, Service.SetAnimationsEnabled, () => Service.Gallery.Settings.AnimationsEnabled);
        var appearanceCard = Card(appearance);

        // ---- Showcase (Owner mode) ----
        var showcase = Section("Showcase", "What visitors see at the end of a showcase.");
        AddRow(showcase, _showCard.Text, "A card with your name and links after the last photo.", _showCard);
        AddRow(showcase, _showContact.Text, "Email and website on that card.", _showContact);
        AddRow(showcase, _showQr.Text, "A QR code for your social media link on that card.", _showQr);
        AddRow(showcase, _attract.Text, "In Exhibit mode, after two idle minutes, every exhibit plays on its own until someone presses a key or clicks.", _attract);
        _attract.CheckedChanged += (_, _) => Toggle(_attract, Service.SetAttractLoopEnabled, () => Service.Gallery.Settings.AttractLoopEnabled);
        _showCard.CheckedChanged += (_, _) => Toggle(_showCard, Service.SetShowProfileCardAtEnd, () => Service.Gallery.Settings.ShowProfileCardAtEnd);
        _showContact.CheckedChanged += (_, _) => Toggle(_showContact, Service.SetShowContactDetails, () => Service.Gallery.Settings.ShowContactDetails);
        _showQr.CheckedChanged += (_, _) => Toggle(_showQr, Service.SetShowQrCodeInShowcase, () => Service.Gallery.Settings.ShowQrCodeInShowcase);
        _showcaseCard = Card(showcase);

        // ---- Security (Owner mode) ----
        var changePin = new PillButton { Text = "Change PIN", Style = PillStyle.Secondary, Margin = new Padding(0, 0, 10, 0) };
        changePin.FitToText(130);
        changePin.Click += (_, _) => ShowDialog(new ChangePinDialog(Service));
        var changeQuestion = new PillButton { Text = "Change security question", Style = PillStyle.Secondary, Margin = Padding.Empty };
        changeQuestion.FitToText(200);
        changeQuestion.Click += (_, _) => ShowDialog(new ChangeQuestionDialog(Service));
        var securityButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
        securityButtons.Controls.AddRange([changePin, changeQuestion]);
        var security = Section("Security", "The PIN locks Owner mode. Both changes ask for your current PIN.");
        AddFull(security, securityButtons);
        _securityCard = Card(security);

        // ---- About ----
        var about = Section("About", null);
        AddFull(about, new Label { Text = "Unarchived", AutoSize = true, Font = Fonts.Section, Margin = new Padding(0, 0, 0, 2) });
        AddFull(about, new Label { Text = AppInfo.Summary, AutoSize = true, Margin = new Padding(0, 0, 0, 8) }.WithRole(ThemeRole.Muted));
        AddFull(about, _dataFolder);
        _openFolder.FitToText(150);
        _openFolder.Click += (_, _) => UiErrors.Run(FindForm(), () =>
            Process.Start(new ProcessStartInfo(AppInfo.DataRoot) { UseShellExecute = true }), "Opening the data folder");
        AddFull(about, _openFolder);
        var aboutCard = Card(about);

        var root = new TableLayoutPanel { ColumnCount = 1, Dock = DockStyle.Top, AutoSize = true, Margin = Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (Control c in new Control[] { title, appearanceCard, _showcaseCard, _securityCard, aboutCard })
        {
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(c);
        }
        Controls.Add(root);
    }

    public override void OnNavigatedTo() => Reload();

    public override void OnModeChanged() => Reload();

    public override void OnGalleryChanged() => Reload();

    private void Reload()
    {
        AppSettings s = Service.Gallery.Settings;
        bool owner = Service.IsOwnerMode;
        _loading = true;
        _darkMode.Checked = s.DarkMode;
        _animations.Checked = s.AnimationsEnabled;
        _uiScale.SelectedIndex = Math.Max(0, AppSettings.UiScales.ToList().IndexOf(s.UiScalePercent));
        _showCard.Checked = s.ShowProfileCardAtEnd;
        _showContact.Checked = s.ShowContactDetails;
        _showQr.Checked = s.ShowQrCodeInShowcase;
        _attract.Checked = s.AttractLoopEnabled;
        _loading = false;

        // Visitors only get Appearance and the version.
        _showcaseCard.Visible = owner;
        _securityCard.Visible = owner;
        _dataFolder.Visible = owner;
        _openFolder.Visible = owner;
        _dataFolder.Text = "Your gallery is saved in " + AppInfo.DataRoot;
        ThemeManager.Apply(this);
    }

    // ---- Building blocks ----

    private static TableLayoutPanel Section(string title, string? subtitle)
    {
        var table = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = Padding.Empty };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        AddFull(table, new Label { Text = title, AutoSize = true, Font = Fonts.Section, Margin = new Padding(0, 0, 0, 2) });
        if (subtitle is not null)
            AddFull(table, new Label { Text = subtitle, AutoSize = true, Margin = new Padding(0, 0, 0, 14) }.WithRole(ThemeRole.Muted));
        return table;
    }

    private static void AddRow(TableLayoutPanel table, string label, string hint, Control control)
    {
        var text = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 24, 16) };
        text.Controls.Add(new Label { Text = label, AutoSize = true, Font = Fonts.Label, Margin = Padding.Empty });
        text.Controls.Add(new Label { Text = hint, AutoSize = true, Margin = new Padding(0, 2, 0, 0) }.WithRole(ThemeRole.Muted));
        control.Anchor = AnchorStyles.Right;
        control.Margin = new Padding(0, 0, 0, 16);
        table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(text, 0, table.RowCount - 1);
        table.Controls.Add(control, 1, table.RowCount - 1);
    }

    private static void AddFull(TableLayoutPanel table, Control control)
    {
        table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(control, 0, table.RowCount - 1);
        table.SetColumnSpan(control, 2);
    }

    private static CardPanel Card(Control content) =>
        new(content, new Padding(26, 22, 26, 10)) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, CardGap) };

    private void Toggle(ToggleSwitch toggle, Action<bool> apply, Func<bool> current)
    {
        if (_loading || toggle.Checked == current())
            return;
        if (!UiErrors.Run(FindForm(), () => apply(toggle.Checked), "Changing a setting"))
            toggle.Checked = current();
    }

    private void ShowDialog(Form dialog)
    {
        using (dialog)
            dialog.ShowDialog(FindForm());
    }
}
