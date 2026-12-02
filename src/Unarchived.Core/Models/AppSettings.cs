namespace Unarchived.Core.Models;

/// <summary>Owner mode edits the gallery; Exhibit mode is a view-only visitor mode.</summary>
public enum AppMode
{
    Owner,
    Exhibit,
}

/// <summary>App-wide settings. Everything here is saved except <see cref="Mode"/>.</summary>
public sealed class AppSettings
{
    /// <summary>On at first launch. Saved and applied to every screen.</summary>
    public bool DarkMode { get; internal set; } = true;

    /// <summary>
    /// The current mode. Never saved: the app always starts in Owner mode.
    /// Changed only through the gallery service (switching to Owner needs the PIN).
    /// </summary>
    public AppMode Mode { get; internal set; } = AppMode.Owner;

    /// <summary>Show the contact card after the last photo in Showcase. Default on.</summary>
    public bool ShowProfileCardAtEnd { get; internal set; } = true;

    /// <summary>Show email and website on the contact card. Default on.</summary>
    public bool ShowContactDetails { get; internal set; } = true;

    /// <summary>Show the QR code on the contact card. Default off.</summary>
    public bool ShowQrCodeInShowcase { get; internal set; }

    /// <summary>The UI scale choices offered in Settings, as percentages.</summary>
    public static IReadOnlyList<int> UiScales { get; } = [90, 100, 115, 130];

    public const int DefaultUiScale = 100;

    /// <summary>How large text and controls are drawn: one of <see cref="UiScales"/>. Default 100.</summary>
    public int UiScalePercent { get; internal set; } = DefaultUiScale;

    /// <summary>
    /// Exhibit mode: after two idle minutes, start a self-playing showcase of every exhibit (for a
    /// laptop left at a booth). Default on.
    /// </summary>
    public bool AttractLoopEnabled { get; internal set; } = true;

    /// <summary>Smooth transitions throughout the app. Default on.</summary>
    public bool AnimationsEnabled { get; internal set; } = true;
}
