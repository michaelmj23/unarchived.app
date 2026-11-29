using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Security;
using Unarchived.Core.Services;

namespace Unarchived.Core.Tests;

public class ModeRulesTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void App_starts_in_owner_mode_and_restarts_in_owner_mode()
    {
        Assert.True(_f.Service.IsOwnerMode);
        _f.ToExhibitMode();
        Assert.Equal(AppMode.Exhibit, _f.Service.Mode);

        Assert.True(_f.Restart().IsOwnerMode);
    }

    [Fact]
    public void Every_exhibit_mode_edit_is_blocked()
    {
        var exhibit = _f.NewExhibit();
        var photo = _f.AddPhoto(exhibit);
        _f.AddPhoto(exhibit);
        _f.Service.AddTheme("Mono", "#333333");
        string original = _f.NewOriginal();
        string avatar = _f.NewOriginal("me.png");
        _f.ToExhibitMode();

        var attempts = new Dictionary<string, Action<GalleryService>>
        {
            ["create exhibit"] = s => s.CreateExhibit("New"),
            ["rename exhibit"] = s => s.RenameExhibit(exhibit, "Renamed"),
            ["delete exhibit"] = s => s.DeleteExhibit(exhibit),
            ["add theme"] = s => s.AddTheme("Sepia", "#704214"),
            ["delete theme"] = s => s.DeleteTheme("Mono"),
            ["set exhibit theme"] = s => s.SetExhibitTheme(exhibit, "Nature"),
            ["show captions"] = s => s.SetShowCaptions(exhibit, false),
            ["ambient backdrop"] = s => s.SetAmbientBackdrop(exhibit, false),
            ["visitor favorites"] = s => s.SetVisitorFavorites(exhibit, false),
            ["add photo"] = s => s.ImportPhotos(exhibit, [new PhotoImport(original, PhotoType.Street)]),
            ["remove photo"] = s => s.RemovePhoto(exhibit, photo),
            ["move photo"] = s => s.MovePhoto(exhibit, 0, 1),
            ["delete copies"] = s => s.DeleteCopies([photo.FilePath]),
            ["edit title"] = s => s.SetPhotoTitle(photo, "x"),
            ["edit caption"] = s => s.SetPhotoCaption(photo, "x"),
            ["edit story"] = s => s.SetPhotoStory(photo, "x"),
            ["edit camera"] = s => s.SetPhotoCamera(photo, "f/2", "", "", ""),
            ["set tags"] = s => s.SetPhotoTags(photo, ["x"]),
            ["add tag"] = s => s.AddPhotoTag(photo, "x"),
            ["remove tag"] = s => s.RemovePhotoTag(photo, "x"),
            ["rotate"] = s => s.RotatePhoto(photo),
            ["check relink"] = s => s.CheckReplacementMatches(photo, original),
            ["relink"] = s => s.ReplacePhotoFile(photo, original),
            ["profile name"] = s => s.SetProfileName("Maya"),
            ["profile bio"] = s => s.SetProfileBio("x"),
            ["profile specialties"] = s => s.SetProfileSpecialties(["Street"]),
            ["profile email"] = s => s.SetProfileEmail("a@b.com"),
            ["profile social link"] = s => s.SetProfileSocialLink("instagram.com/x"),
            ["profile website"] = s => s.SetProfileWebsite("x.com"),
            ["avatar"] = s => s.SetAvatar(avatar),
            ["clear avatar"] = s => s.ClearAvatar(),
            ["profile done"] = s => s.CompleteProfile(),
            ["change PIN"] = s => s.ChangePin(ServiceFixture.Pin, "5678"),
            ["change security question"] = s => s.ChangeSecurityQuestion(ServiceFixture.Pin, "q", "a"),
        };

        foreach (var (name, attempt) in attempts)
        {
            var ex = Assert.Throws<RuleViolationException>(() => attempt(_f.Service));
            Assert.True(ex.Message == RuleMessages.OwnerModeRequired, $"'{name}' gave: {ex.Message}");
        }

        // Nothing changed, in memory or on disk.
        var reloaded = _f.Restart();
        var e = Assert.Single(reloaded.Gallery.Exhibits);
        Assert.Equal("Street at night", e.Name);
        Assert.Equal("Urban", e.ThemeName);
        Assert.Equal(2, e.Photos.Count);
        Assert.Equal(photo.Title, e.Photos[0].Title);
        Assert.Equal(0, e.Photos[0].Rotation);
        Assert.Single(reloaded.Gallery.CustomThemes);
        Assert.False(reloaded.Gallery.Profile.IsSaved);
        Assert.Equal(2, _f.CopiesOnDisk().Length);
        Assert.True(reloaded.SwitchToOwnerMode(ServiceFixture.Pin).Succeeded);
    }

    [Fact]
    public void Dark_mode_and_showcase_display_settings_work_in_both_modes()
    {
        _f.ToExhibitMode();
        _f.Service.SetDarkMode(false);
        _f.Service.SetShowProfileCardAtEnd(false);
        _f.Service.SetShowContactDetails(false);
        _f.Service.SetShowQrCodeInShowcase(true);

        var s = _f.Restart().Gallery.Settings;
        Assert.False(s.DarkMode);
        Assert.False(s.ShowProfileCardAtEnd);
        Assert.False(s.ShowContactDetails);
        Assert.True(s.ShowQrCodeInShowcase);
    }

    // ---- Switching ----

    [Fact]
    public void Switching_to_exhibit_mode_needs_a_pin_to_exist()
    {
        using var noPin = new ServiceFixture(setUpPin: false);
        Assert.False(noPin.Service.IsPinSetUp);
        var ex = Assert.Throws<RuleViolationException>(() => noPin.Service.SwitchToExhibitMode());
        Assert.Equal(RuleMessages.PinNotSetUp, ex.Message);
        Assert.True(noPin.Service.IsOwnerMode);
    }

    [Fact]
    public void Pin_setup_is_refused_once_a_pin_exists()
    {
        Assert.Throws<InvalidOperationException>(() => _f.Service.SetUpPin("9999", "q", "a"));
    }

    [Fact]
    public void Switching_to_owner_mode_requires_the_correct_pin()
    {
        int modeChanges = 0;
        _f.Service.ModeChanged += (_, _) => modeChanges++;
        _f.ToExhibitMode();

        var wrong = _f.Service.SwitchToOwnerMode("0000");
        Assert.Equal(PinOutcome.Wrong, wrong.Outcome);
        Assert.False(_f.Service.IsOwnerMode);

        Assert.True(_f.Service.SwitchToOwnerMode(ServiceFixture.Pin).Succeeded);
        Assert.True(_f.Service.IsOwnerMode);
        Assert.Equal(2, modeChanges);
    }

    [Fact]
    public void Three_wrong_pins_lock_the_switch_for_60_seconds_even_across_a_restart()
    {
        _f.ToExhibitMode();
        _f.Service.SwitchToOwnerMode("0000");
        _f.Service.SwitchToOwnerMode("0000");
        Assert.Equal(PinOutcome.LockedOut, _f.Service.SwitchToOwnerMode("0000").Outcome);
        Assert.Equal(PinOutcome.LockedOut, _f.Service.SwitchToOwnerMode(ServiceFixture.Pin).Outcome);

        _f.Clock.Advance(TimeSpan.FromSeconds(30));
        var restarted = _f.Restart();
        // The restarted app is in Owner mode; going back to Exhibit and returning still hits the lock.
        restarted.SwitchToExhibitMode();
        Assert.Equal(PinOutcome.LockedOut, restarted.SwitchToOwnerMode(ServiceFixture.Pin).Outcome);

        _f.Clock.Advance(TimeSpan.FromSeconds(30));
        Assert.True(restarted.SwitchToOwnerMode(ServiceFixture.Pin).Succeeded);
    }

    [Fact]
    public void Change_pin_then_the_new_pin_works_on_the_next_switch()
    {
        Assert.False(_f.Service.ChangePin("0000", "5678").Succeeded);
        Assert.True(_f.Service.ChangePin(ServiceFixture.Pin, "5678").Succeeded);

        _f.ToExhibitMode();
        Assert.False(_f.Service.SwitchToOwnerMode(ServiceFixture.Pin).Succeeded);
        Assert.True(_f.Service.SwitchToOwnerMode("5678").Succeeded);
    }

    [Fact]
    public void Forgot_pin_works_from_exhibit_mode_and_removes_nothing()
    {
        _f.NewExhibit("Keep me");
        _f.ToExhibitMode();
        Assert.Equal("First camera?", _f.Service.SecurityQuestion);

        var r = _f.Service.AnswerSecurityQuestion(" pentax  K1000 ");
        Assert.Equal(ServiceFixture.Pin, r.RevealedPin);
        Assert.Single(_f.Service.Gallery.Exhibits);
    }

    // ---- Hearts ----

    [Fact]
    public void Hearting_is_refused_in_owner_mode()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.AddHeart(photo));
        Assert.Equal("Hearts can only be added in Exhibit mode.", ex.Message);
        Assert.Equal(0, photo.Hearts.Count);
    }

    [Fact]
    public void Hearting_works_in_exhibit_mode_and_is_saved()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        _f.ToExhibitMode();

        var result = _f.Service.AddHeart(photo);
        Assert.Equal(1, result.NewCount);
        Assert.Equal(TimeSpan.FromSeconds(3), result.Cooldown);

        var reloaded = _f.Restart();
        Assert.Equal(1, reloaded.Gallery.Exhibits[0].Photos[0].Hearts.Count);
    }

    [Fact]
    public void A_second_heart_within_3_seconds_is_refused_and_after_3_seconds_accepted()
    {
        var exhibit = _f.NewExhibit();
        var a = _f.AddPhoto(exhibit);
        var b = _f.AddPhoto(exhibit);
        _f.ToExhibitMode();

        _f.Service.AddHeart(a);
        _f.Clock.Advance(TimeSpan.FromSeconds(2.9));
        Assert.NotNull(_f.Service.HeartCooldownRemaining);

        // The cooldown is app-wide: a different photo is refused too.
        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.AddHeart(b));
        Assert.Equal("Wait a moment before hearting again.", ex.Message);
        Assert.Equal(1, a.Hearts.Count);
        Assert.Equal(0, b.Hearts.Count);

        _f.Clock.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Null(_f.Service.HeartCooldownRemaining);
        Assert.Equal(2, _f.Service.AddHeart(a).NewCount);
    }

    [Fact]
    public void Hearting_is_refused_when_visitor_favorites_is_off()
    {
        var exhibit = _f.NewExhibit();
        var photo = _f.AddPhoto(exhibit);
        _f.Service.SetVisitorFavorites(exhibit, false);
        _f.ToExhibitMode();

        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.AddHeart(photo));
        Assert.Equal(RuleMessages.HeartsTurnedOff, ex.Message);
    }

    [Fact]
    public void Hearting_a_missing_photo_or_a_photo_in_a_hidden_exhibit_is_refused()
    {
        var exhibit = _f.NewExhibit();
        var photos = _f.AddPhotos(exhibit, 3);
        _f.MakeMissing(photos[0]);
        _f.ToExhibitMode();

        Assert.Throws<RuleViolationException>(() => _f.Service.AddHeart(photos[0]));

        _f.MakeMissing(photos[1]); // 2 of 3 missing: hidden
        Assert.Throws<RuleViolationException>(() => _f.Service.AddHeart(photos[2]));
        Assert.All(photos, p => Assert.Equal(0, p.Hearts.Count));
    }

    [Fact]
    public void Changed_fires_after_each_saved_change()
    {
        int changes = 0;
        _f.Service.Changed += (_, _) => changes++;
        var exhibit = _f.NewExhibit();
        _f.Service.RenameExhibit(exhibit, "Renamed");
        _f.Service.SetDarkMode(false);
        Assert.Throws<RuleViolationException>(() => _f.Service.RenameExhibit(exhibit, ""));
        Assert.Equal(3, changes);
    }
}
