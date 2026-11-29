using Unarchived.Core.Models;
using Unarchived.Core.Rules;

namespace Unarchived.Core.Tests;

public class GalleryTests
{
    // ---- Empty state and exhibit names ----

    [Fact]
    public void New_gallery_has_no_exhibits_and_default_settings()
    {
        var gallery = new Gallery();
        Assert.Empty(gallery.Exhibits);
        Assert.Empty(gallery.CustomThemes);
        Assert.True(gallery.Settings.DarkMode);
        Assert.Equal(AppMode.Owner, gallery.Settings.Mode);
        Assert.True(gallery.Settings.ShowProfileCardAtEnd);
        Assert.True(gallery.Settings.ShowContactDetails);
        Assert.False(gallery.Settings.ShowQrCodeInShowcase);
        Assert.False(gallery.Profile.IsSaved);
    }

    [Fact]
    public void New_exhibits_start_with_urban()
    {
        var gallery = new Gallery();
        var exhibit = gallery.CreateExhibit("  Street at night  ");
        Assert.Equal("Street at night", exhibit.Name);
        Assert.Equal("Urban", exhibit.ThemeName);
        Assert.Same(ExhibitTheme.Urban, gallery.ResolveTheme(exhibit));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Blank_exhibit_name_is_rejected(string? name)
    {
        var ex = Assert.Throws<RuleViolationException>(() => new Gallery().CreateExhibit(name));
        Assert.Equal(Fields.ExhibitName, ex.Field);
    }

    [Fact]
    public void Exhibit_name_over_60_is_rejected()
    {
        var gallery = new Gallery();
        gallery.CreateExhibit(new string('a', 60));
        Assert.Throws<RuleViolationException>(() => gallery.CreateExhibit(new string('b', 61)));
    }

    [Fact]
    public void Duplicate_exhibit_names_are_rejected_ignoring_case()
    {
        var gallery = new Gallery();
        gallery.CreateExhibit("Golden hour");
        var ex = Assert.Throws<RuleViolationException>(() => gallery.CreateExhibit("GOLDEN HOUR"));
        Assert.Equal(RuleMessages.ExhibitNameTaken, ex.Message);
        Assert.Single(gallery.Exhibits);
    }

    [Fact]
    public void Renaming_to_its_own_name_is_allowed_but_not_to_anothers()
    {
        var gallery = new Gallery();
        var a = gallery.CreateExhibit("Golden hour");
        gallery.CreateExhibit("Portraits 2026");

        gallery.RenameExhibit(a, "golden HOUR");
        Assert.Equal("golden HOUR", a.Name);

        Assert.Throws<RuleViolationException>(() => gallery.RenameExhibit(a, "portraits 2026"));
        Assert.Throws<RuleViolationException>(() => gallery.RenameExhibit(a, " "));
        Assert.Equal("golden HOUR", a.Name);
    }

    [Fact]
    public void Delete_exhibit_removes_it()
    {
        var gallery = new Gallery();
        var a = gallery.CreateExhibit("A");
        a.AddPhoto(TestData.Photo());
        gallery.DeleteExhibit(a);
        Assert.Empty(gallery.Exhibits);
        Assert.Throws<RuleViolationException>(() => gallery.DeleteExhibit(a));
    }

    // ---- Themes ----

    [Fact]
    public void Built_in_themes_are_listed_in_order_without_black()
    {
        var names = new Gallery().AllThemes.Select(t => t.Name);
        Assert.Equal(["Urban", "Nature", "Portrait", "Event", "Rain"], names);
        Assert.Equal("#2F80D9", ExhibitTheme.Urban.AccentColor);
        Assert.Equal("#000000", ExhibitTheme.Black.AccentColor);
    }

    [Fact]
    public void Custom_theme_is_added_and_listed_after_built_ins()
    {
        var gallery = new Gallery();
        var theme = gallery.AddTheme(" Monochrome ", "#3a3a3a");
        Assert.Equal("Monochrome", theme.Name);
        Assert.Equal("#3A3A3A", theme.AccentColor);
        Assert.False(theme.IsBuiltIn);
        Assert.Equal("Monochrome", gallery.AllThemes.Last().Name);
    }

    [Theory]
    [InlineData("urban")]
    [InlineData("RAIN")]
    [InlineData("black")]
    public void Theme_name_clashing_with_a_built_in_is_rejected(string name)
    {
        var ex = Assert.Throws<RuleViolationException>(() => new Gallery().AddTheme(name, "#123456"));
        Assert.Equal(RuleMessages.ThemeNameTaken, ex.Message);
    }

    [Fact]
    public void Duplicate_custom_theme_name_is_rejected()
    {
        var gallery = new Gallery();
        gallery.AddTheme("Mono", "#111111");
        Assert.Throws<RuleViolationException>(() => gallery.AddTheme("MONO", "#222222"));
    }

    [Theory]
    [InlineData("2F80D9")]
    [InlineData("#2F80D")]
    [InlineData("#GGGGGG")]
    [InlineData("blue")]
    [InlineData("")]
    public void Bad_hex_color_is_rejected(string color)
    {
        var ex = Assert.Throws<RuleViolationException>(() => new Gallery().AddTheme("Mono", color));
        Assert.Equal(Fields.AccentColor, ex.Field);
    }

    [Fact]
    public void Theme_name_rules()
    {
        var gallery = new Gallery();
        Assert.Throws<RuleViolationException>(() => gallery.AddTheme(" ", "#123456"));
        Assert.Throws<RuleViolationException>(() => gallery.AddTheme(new string('t', 31), "#123456"));
        gallery.AddTheme(new string('t', 30), "#123456");
    }

    [Fact]
    public void Unknown_saved_theme_displays_as_black_and_keeps_its_name()
    {
        var gallery = new Gallery();
        var exhibit = gallery.AddLoadedExhibit("Old", "Sepia", Guid.NewGuid());

        Assert.Same(ExhibitTheme.Black, gallery.ResolveTheme(exhibit));
        Assert.True(gallery.ResolveTheme(exhibit).IsFallback);
        Assert.Equal("Sepia", exhibit.ThemeName);
    }

    [Fact]
    public void Setting_an_unknown_theme_is_rejected()
    {
        var gallery = new Gallery();
        var exhibit = gallery.CreateExhibit("A");
        Assert.Throws<RuleViolationException>(() => gallery.SetExhibitTheme(exhibit, "Sepia"));
        Assert.Throws<RuleViolationException>(() => gallery.SetExhibitTheme(exhibit, "Black"));
        Assert.Equal("Urban", exhibit.ThemeName);
    }

    [Fact]
    public void Setting_a_theme_stores_its_canonical_name()
    {
        var gallery = new Gallery();
        var exhibit = gallery.CreateExhibit("A");
        gallery.SetExhibitTheme(exhibit, "nature");
        Assert.Equal("Nature", exhibit.ThemeName);
        Assert.Same(ExhibitTheme.Nature, gallery.ResolveTheme(exhibit));
    }

    [Fact]
    public void Deleting_a_custom_theme_sets_its_exhibits_to_no_theme_which_displays_black()
    {
        var gallery = new Gallery();
        gallery.AddTheme("Mono", "#333333");
        var uses = gallery.CreateExhibit("Uses it");
        var other = gallery.CreateExhibit("Other");
        gallery.SetExhibitTheme(uses, "Mono");

        gallery.DeleteTheme("mono");

        Assert.Empty(gallery.CustomThemes);
        Assert.Null(uses.ThemeName);
        Assert.Same(ExhibitTheme.Black, gallery.ResolveTheme(uses));
        Assert.Equal("Urban", other.ThemeName);
    }

    [Theory]
    [InlineData("Urban")]
    [InlineData("rain")]
    public void Built_in_themes_cannot_be_deleted(string name)
    {
        var ex = Assert.Throws<RuleViolationException>(() => new Gallery().DeleteTheme(name));
        Assert.Equal(RuleMessages.BuiltInThemeCannotBeDeleted, ex.Message);
    }

    [Fact]
    public void Deleting_a_missing_theme_is_rejected()
    {
        Assert.Throws<RuleViolationException>(() => new Gallery().DeleteTheme("Nope"));
    }
}
