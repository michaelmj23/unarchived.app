using Unarchived.Core.Rules;

namespace Unarchived.Core.Models;

/// <summary>
/// An exhibit theme: a name and an accent color. Five are built in; owners can add custom ones.
/// <see cref="Black"/> is a display-only fallback for exhibits whose saved theme no longer exists:
/// it is never offered as a chip and never saved.
/// </summary>
public sealed class ExhibitTheme
{
    public static readonly ExhibitTheme Urban = new("Urban", "#2F80D9", isBuiltIn: true);
    public static readonly ExhibitTheme Nature = new("Nature", "#5FA86A", isBuiltIn: true);
    public static readonly ExhibitTheme Portrait = new("Portrait", "#E8A33D", isBuiltIn: true);
    public static readonly ExhibitTheme Event = new("Event", "#7A5CC4", isBuiltIn: true);
    public static readonly ExhibitTheme Rain = new("Rain", "#4A6FA5", isBuiltIn: true);

    /// <summary>Fallback for an unknown or cleared theme: black accent and black background.</summary>
    public static readonly ExhibitTheme Black = new("Black", "#000000", isBuiltIn: true, isFallback: true);

    /// <summary>The five built-in themes, in chip order. Does not include <see cref="Black"/>.</summary>
    public static IReadOnlyList<ExhibitTheme> BuiltIns { get; } = [Urban, Nature, Portrait, Event, Rain];

    /// <summary>The theme new exhibits start with.</summary>
    public static ExhibitTheme Default => Urban;

    private ExhibitTheme(string name, string accentColor, bool isBuiltIn, bool isFallback = false)
    {
        Name = name;
        AccentColor = accentColor;
        IsBuiltIn = isBuiltIn;
        IsFallback = isFallback;
    }

    /// <summary>Creates a custom theme after checking the name format and the hex color.</summary>
    public static ExhibitTheme CreateCustom(string? name, string? accentColor) =>
        new(NameRules.ValidateThemeName(name), NameRules.ValidateAccentColor(accentColor), isBuiltIn: false);

    public string Name { get; }

    /// <summary>Hex color like #2F80D9 for the progress bar, buttons and selected items.</summary>
    public string AccentColor { get; }

    public bool IsBuiltIn { get; }

    /// <summary>True only for <see cref="Black"/>.</summary>
    public bool IsFallback { get; }

    public override string ToString() => Name;
}
