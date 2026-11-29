using Unarchived.Core.Rules;

namespace Unarchived.Core.Models;

/// <summary>
/// The whole gallery: exhibits, custom themes, settings and the profile. Holds the rules that span
/// exhibits (unique names, theme existence). Mode checks and saving are added on top by the
/// gallery service, which is the only thing screens talk to.
/// </summary>
public sealed class Gallery
{
    private readonly List<Exhibit> _exhibits = [];
    private readonly List<ExhibitTheme> _customThemes = [];

    public IReadOnlyList<Exhibit> Exhibits => _exhibits;

    public IReadOnlyList<ExhibitTheme> CustomThemes => _customThemes;

    /// <summary>Built-in themes followed by custom ones, in chip order. Never includes Black.</summary>
    public IEnumerable<ExhibitTheme> AllThemes => ExhibitTheme.BuiltIns.Concat(_customThemes);

    public AppSettings Settings { get; } = new();

    public Photographer Profile { get; } = new();

    // ---- Exhibits -------------------------------------------------------------------------

    /// <summary>Creates an exhibit with the Urban theme. Names are required, at most 60 characters, and unique ignoring case.</summary>
    internal Exhibit CreateExhibit(string? name)
    {
        string valid = NameRules.ValidateExhibitName(name);
        EnsureExhibitNameFree(valid, except: null);
        var exhibit = new Exhibit(valid, ExhibitTheme.Default.Name);
        _exhibits.Add(exhibit);
        return exhibit;
    }

    /// <summary>Renames an exhibit. Renaming to its own name (any case) is allowed.</summary>
    internal void RenameExhibit(Exhibit exhibit, string? newName)
    {
        EnsureOwned(exhibit);
        string valid = NameRules.ValidateExhibitName(newName);
        EnsureExhibitNameFree(valid, except: exhibit);
        exhibit.Name = valid;
    }

    /// <summary>Removes the exhibit and its photo entries. Photo files are handled separately.</summary>
    internal void DeleteExhibit(Exhibit exhibit)
    {
        EnsureOwned(exhibit);
        _exhibits.Remove(exhibit);
    }

    public Exhibit? FindExhibit(Guid id) => _exhibits.FirstOrDefault(e => e.Id == id);

    /// <summary>
    /// True when an exhibit other than <paramref name="except"/> uses a copy with this content.
    /// Used to decide whether to ask about deleting a photo copy.
    /// </summary>
    public bool IsContentUsedElsewhere(string contentHash, Exhibit except) =>
        _exhibits.Any(e => e != except && e.ContainsContent(contentHash));

    // ---- Themes ---------------------------------------------------------------------------

    /// <summary>The theme with this name (built-in or custom, ignoring case), or null. Never returns Black.</summary>
    public ExhibitTheme? FindTheme(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : AllThemes.FirstOrDefault(t => NameRules.SameName(t.Name, name));

    /// <summary>
    /// The theme to display for an exhibit: its saved theme, or Black when the saved name is
    /// unknown or "No theme". The saved name itself is never changed here.
    /// </summary>
    public ExhibitTheme ResolveTheme(Exhibit exhibit) => FindTheme(exhibit.ThemeName) ?? ExhibitTheme.Black;

    /// <summary>Adds a custom theme. Names are unique ignoring case, including against built-in names.</summary>
    internal ExhibitTheme AddTheme(string? name, string? accentColor)
    {
        var theme = ExhibitTheme.CreateCustom(name, accentColor);
        if (FindTheme(theme.Name) is not null || NameRules.SameName(theme.Name, ExhibitTheme.Black.Name))
            throw new RuleViolationException(RuleMessages.ThemeNameTaken, Fields.ThemeName);
        _customThemes.Add(theme);
        return theme;
    }

    /// <summary>
    /// Deletes a custom theme. Built-in themes can't be deleted. Exhibits that used it are set to
    /// "No theme" (null), which displays as Black.
    /// </summary>
    internal void DeleteTheme(string? name)
    {
        ExhibitTheme theme = FindTheme(name)
            ?? throw new RuleViolationException(RuleMessages.ThemeNotFound, Fields.ThemeName);
        if (theme.IsBuiltIn)
            throw new RuleViolationException(RuleMessages.BuiltInThemeCannotBeDeleted, Fields.ThemeName);

        _customThemes.Remove(theme);
        foreach (Exhibit e in _exhibits.Where(e => NameRules.SameName(e.ThemeName, theme.Name)))
            e.ThemeName = null;
    }

    /// <summary>Sets an exhibit's theme. The theme must exist (Black can't be chosen).</summary>
    internal void SetExhibitTheme(Exhibit exhibit, string? themeName)
    {
        EnsureOwned(exhibit);
        ExhibitTheme theme = FindTheme(themeName)
            ?? throw new RuleViolationException(RuleMessages.ThemeNotFound, Fields.ThemeName);
        exhibit.ThemeName = theme.Name;
    }

    // ---- Loading (used by storage) --------------------------------------------------------

    /// <summary>Adds an exhibit read from the save file, keeping its saved theme name as-is.</summary>
    internal Exhibit AddLoadedExhibit(string name, string? themeName, Guid id)
    {
        string valid = NameRules.ValidateExhibitName(name);
        EnsureExhibitNameFree(valid, except: null);
        var exhibit = new Exhibit(valid, themeName, id);
        _exhibits.Add(exhibit);
        return exhibit;
    }

    // ---- Helpers --------------------------------------------------------------------------

    private void EnsureExhibitNameFree(string name, Exhibit? except)
    {
        if (_exhibits.Any(e => e != except && NameRules.SameName(e.Name, name)))
            throw new RuleViolationException(RuleMessages.ExhibitNameTaken, Fields.ExhibitName);
    }

    private void EnsureOwned(Exhibit exhibit)
    {
        if (!_exhibits.Contains(exhibit))
            throw new RuleViolationException(RuleMessages.ExhibitNotFound);
    }
}
