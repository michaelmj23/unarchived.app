using System.Text;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Tests;

/// <summary>UI scale and animations (Settings → Appearance).</summary>
public class AppearanceSettingsTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void Defaults_are_100_percent_with_animations_on()
    {
        var settings = _f.Service.Gallery.Settings;
        Assert.Equal(100, settings.UiScalePercent);
        Assert.True(settings.AnimationsEnabled);
        Assert.Equal([90, 100, 115, 130], AppSettings.UiScales);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(100)]
    [InlineData(115)]
    [InlineData(130)]
    public void Offered_scales_are_accepted_and_saved(int percent)
    {
        _f.Service.SetUiScale(percent);
        Assert.Equal(percent, _f.Restart().Gallery.Settings.UiScalePercent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    [InlineData(120)]
    [InlineData(200)]
    public void Other_scales_are_rejected(int percent)
    {
        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.SetUiScale(percent));
        Assert.Equal(RuleMessages.UiScaleInvalid, ex.Message);
        Assert.Equal(100, _f.Service.Gallery.Settings.UiScalePercent);
    }

    [Fact]
    public void Animations_setting_is_saved()
    {
        _f.Service.SetAnimationsEnabled(false);
        Assert.False(_f.Restart().Gallery.Settings.AnimationsEnabled);
    }

    [Fact]
    public void Appearance_can_be_changed_in_exhibit_mode()
    {
        _f.ToExhibitMode();
        _f.Service.SetUiScale(130);
        _f.Service.SetAnimationsEnabled(false);
        var s = _f.Restart().Gallery.Settings;
        Assert.Equal(130, s.UiScalePercent);
        Assert.False(s.AnimationsEnabled);
    }

    [Fact]
    public void A_save_file_from_before_these_settings_loads_with_the_defaults()
    {
        File.WriteAllBytes(_f.Paths.GalleryFile, DpapiProtector.Instance.Protect(
            Encoding.UTF8.GetBytes("""{"settings":{"darkMode":false},"exhibits":[{"name":"Old"}]}""")));
        var result = _f.Restart();
        Assert.False(_f.Startup.Load.WasCorrupt);
        Assert.Equal(100, result.Gallery.Settings.UiScalePercent);
        Assert.True(result.Gallery.Settings.AnimationsEnabled);
        Assert.False(result.Gallery.Settings.DarkMode);
    }

    [Fact]
    public void An_unknown_scale_in_the_file_falls_back_to_100_without_losing_the_gallery()
    {
        File.WriteAllBytes(_f.Paths.GalleryFile, DpapiProtector.Instance.Protect(
            Encoding.UTF8.GetBytes("""{"settings":{"uiScalePercent":175},"exhibits":[{"name":"Keep me"}]}""")));
        var result = _f.Restart();
        Assert.False(_f.Startup.Load.WasCorrupt);
        Assert.Equal(100, result.Gallery.Settings.UiScalePercent);
        Assert.Equal(["Keep me"], result.Gallery.Exhibits.Select(e => e.Name));
    }
}
