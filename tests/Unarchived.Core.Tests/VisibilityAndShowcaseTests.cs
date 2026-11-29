using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.Core.Tests;

public class VisibilityTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void Missing_photo_is_included_in_owner_mode_and_excluded_in_exhibit_mode()
    {
        var exhibit = _f.NewExhibit();
        var ok = _f.AddPhoto(exhibit);
        var gone = _f.AddPhoto(exhibit);
        _f.AddPhoto(exhibit);
        _f.Service.AddPhotoTag(ok, "street");
        _f.Service.AddPhotoTag(gone, "night");
        _f.Service.AddPhotoTag(gone, "rain");
        _f.Heart(ok, 2);
        _f.Heart(gone, 5);
        _f.MakeMissing(gone);

        // Owner mode: counted and marked "File not found".
        var owner = _f.Service.Summarize(exhibit);
        Assert.Equal(3, owner.PhotoCount);
        Assert.Equal(7, owner.HeartCount);
        Assert.Contains("night", owner.TopTags);
        Assert.Equal(1, owner.MissingCount);
        Assert.Contains(gone, _f.Service.VisiblePhotos(exhibit));
        Assert.True(_f.Service.IsMissing(gone));
        Assert.Equal("3 photos | 7 hearts", owner.CountsText);

        // Exhibit mode: gone from photos, counts, tags and hearts.
        _f.ToExhibitMode();
        var visitor = _f.Service.Summarize(exhibit);
        Assert.Equal(2, visitor.PhotoCount);
        Assert.Equal(2, visitor.HeartCount);
        Assert.Equal(["street"], visitor.TopTags);
        Assert.DoesNotContain(gone, _f.Service.VisiblePhotos(exhibit));

        // The photo itself is still in the exhibit with its hearts.
        Assert.Contains(gone, exhibit.Photos);
        Assert.Equal(5, gone.Hearts.Count);
    }

    [Fact]
    public void Two_photos_with_one_missing_is_shown_to_visitors()
    {
        var exhibit = _f.NewExhibit();
        var photos = _f.AddPhotos(exhibit, 2);
        _f.MakeMissing(photos[0]);
        _f.ToExhibitMode();
        Assert.Contains(exhibit, _f.Service.VisibleExhibits);
        Assert.False(_f.Service.IsHidden(exhibit));
    }

    [Fact]
    public void Three_photos_with_two_missing_is_hidden_from_visitors_but_not_the_owner()
    {
        var exhibit = _f.NewExhibit();
        var photos = _f.AddPhotos(exhibit, 3);
        _f.MakeMissing(photos[0]);
        _f.MakeMissing(photos[1]);

        Assert.Contains(exhibit, _f.Service.VisibleExhibits);
        Assert.False(_f.Service.IsHidden(exhibit));

        _f.ToExhibitMode();
        Assert.DoesNotContain(exhibit, _f.Service.VisibleExhibits);
        Assert.True(_f.Service.IsHidden(exhibit));
        Assert.Empty(_f.Service.SearchExhibits(""));

        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.StartShowcase(exhibit));
        Assert.Equal(RuleMessages.ExhibitUnavailable, ex.Message);
        Assert.Throws<RuleViolationException>(() => _f.Service.GetMostLoved(exhibit));
    }

    [Fact]
    public void An_exhibit_with_no_photos_is_shown_to_visitors()
    {
        var exhibit = _f.NewExhibit();
        _f.ToExhibitMode();
        Assert.Contains(exhibit, _f.Service.VisibleExhibits);
    }

    [Fact]
    public void Profile_counts_in_exhibit_mode_skip_hidden_exhibits_and_missing_photos_and_their_hearts()
    {
        var shown = _f.NewExhibit("Shown");
        var shownPhotos = _f.AddPhotos(shown, 2);
        var hidden = _f.NewExhibit("Hidden");
        var hiddenPhotos = _f.AddPhotos(hidden, 3);
        _f.Heart(shownPhotos[0], 1);
        _f.Heart(shownPhotos[1], 4);
        _f.Heart(hiddenPhotos[2], 3);
        _f.MakeMissing(shownPhotos[1]);
        _f.MakeMissing(hiddenPhotos[0]);
        _f.MakeMissing(hiddenPhotos[1]);

        Assert.Equal(new GalleryStats(2, 5, 8), _f.Service.GetStats());

        _f.ToExhibitMode();
        var visitor = _f.Service.GetStats();
        Assert.Equal(1, visitor.Exhibits);
        Assert.Equal(1, visitor.Photos);
        Assert.Equal(1, visitor.Hearts);
        Assert.Equal("1 exhibit | 1 photo", visitor.HeaderText);
    }

    [Fact]
    public void Stats_update_when_a_photo_is_added_or_hearted()
    {
        var exhibit = _f.NewExhibit();
        Assert.Equal(new GalleryStats(1, 0, 0), _f.Service.GetStats());
        var photo = _f.AddPhoto(exhibit);
        _f.Heart(photo, 1);
        Assert.Equal(new GalleryStats(1, 1, 1), _f.Service.GetStats());
    }

    [Fact]
    public void Search_matches_exhibit_names_and_tags()
    {
        var street = _f.NewExhibit("Street at night");
        var golden = _f.NewExhibit("Golden hour");
        var photo = _f.AddPhoto(golden);
        _f.Service.AddPhotoTag(photo, "sunset");

        Assert.Equal([street], _f.Service.SearchExhibits("STREET"));
        Assert.Equal([golden], _f.Service.SearchExhibits("#sun"));
        Assert.Equal([street, golden], _f.Service.SearchExhibits("  "));
        Assert.Empty(_f.Service.SearchExhibits("portrait"));
    }

    [Fact]
    public void Search_in_exhibit_mode_ignores_tags_on_missing_photos()
    {
        var exhibit = _f.NewExhibit("Golden hour");
        _f.AddPhoto(exhibit);
        var gone = _f.AddPhoto(exhibit);
        _f.Service.AddPhotoTag(gone, "sunset");
        _f.MakeMissing(gone);

        Assert.Single(_f.Service.SearchExhibits("sunset"));
        _f.ToExhibitMode();
        Assert.Empty(_f.Service.SearchExhibits("sunset"));
    }

    [Fact]
    public void Theme_deletion_is_owner_only_and_sets_no_theme_which_displays_black()
    {
        _f.Service.AddTheme("Mono", "#333333");
        var exhibit = _f.NewExhibit();
        _f.Service.SetExhibitTheme(exhibit, "Mono");

        _f.ToExhibitMode();
        Assert.Throws<RuleViolationException>(() => _f.Service.DeleteTheme("Mono"));
        _f.ToOwnerMode();

        Assert.Throws<RuleViolationException>(() => _f.Service.DeleteTheme("Urban"));
        _f.Service.DeleteTheme("Mono");
        Assert.Same(ExhibitTheme.Black, _f.Service.ResolveTheme(exhibit));

        var reloaded = _f.Restart();
        Assert.Empty(reloaded.Gallery.CustomThemes);
        Assert.Same(ExhibitTheme.Black, reloaded.ResolveTheme(reloaded.Gallery.Exhibits[0]));
    }

    [Fact]
    public void Custom_theme_survives_a_restart()
    {
        _f.Service.AddTheme("Mono", "#333333");
        Assert.Equal(["Mono"], _f.Restart().Gallery.CustomThemes.Select(t => t.Name));
    }
}

public class ShowcaseAndMostLovedTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void No_exhibits_is_a_valid_empty_state()
    {
        Assert.Empty(_f.Service.VisibleExhibits);
        Assert.Equal(new GalleryStats(0, 0, 0), _f.Service.GetStats());
        Assert.Equal("0 exhibits | 0 photos", _f.Service.GetStats().HeaderText);
    }

    [Fact]
    public void Exhibit_with_no_photos_cannot_start_a_showcase()
    {
        var exhibit = _f.NewExhibit();
        Assert.False(_f.Service.TryGetShowcaseBlocker(exhibit, out string? reason));
        Assert.Equal("Add at least one photo whose file is still available before starting the showcase.", reason);

        var summary = _f.Service.Summarize(exhibit);
        Assert.False(summary.CanShowcase);
        Assert.Equal(reason, summary.ShowcaseBlockedReason);

        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.StartShowcase(exhibit));
        Assert.Equal(reason, ex.Message);
    }

    [Fact]
    public void All_photos_missing_blocks_the_showcase_in_both_modes()
    {
        var exhibit = _f.NewExhibit();
        foreach (var p in _f.AddPhotos(exhibit, 2))
            _f.MakeMissing(p);

        Assert.Throws<RuleViolationException>(() => _f.Service.StartShowcase(exhibit));
        Assert.Null(_f.Service.Summarize(exhibit).CoverPhoto);
    }

    [Fact]
    public void Showcase_skips_missing_photos_in_order()
    {
        var exhibit = _f.NewExhibit();
        var photos = _f.AddPhotos(exhibit, 4);
        _f.MakeMissing(photos[1]);

        var player = _f.Service.StartShowcase(exhibit);

        Assert.Equal([photos[0], photos[2], photos[3]], player.Items);
        Assert.Same(photos[0], _f.Service.Summarize(exhibit).CoverPhoto);
    }

    [Fact]
    public void Cover_is_the_first_photo_whose_file_exists()
    {
        var exhibit = _f.NewExhibit();
        var photos = _f.AddPhotos(exhibit, 2);
        _f.MakeMissing(photos[0]);
        Assert.Same(photos[1], _f.Service.Summarize(exhibit).CoverPhoto);
    }

    [Fact]
    public void Showcase_works_in_both_modes()
    {
        var exhibit = _f.NewExhibit();
        _f.AddPhotos(exhibit, 2);
        Assert.Equal(2, _f.Service.StartShowcase(exhibit).Count);
        _f.ToExhibitMode();
        Assert.Equal(2, _f.Service.StartShowcase(exhibit).Count);
    }

    // ---- Most loved ----

    [Fact]
    public void Most_loved_is_empty_when_nothing_is_hearted()
    {
        var exhibit = _f.NewExhibit();
        _f.AddPhotos(exhibit, 3);
        var result = _f.Service.GetMostLoved(exhibit);
        Assert.True(result.IsEmpty);
        Assert.Equal(0, result.TotalHearts);
        Assert.Equal("No hearts yet. Share the showcase to collect some.", MostLovedResult.EmptyMessage);
    }

    [Fact]
    public void Most_loved_is_the_top_5_by_hearts_highest_first_without_zero_heart_photos()
    {
        var exhibit = _f.NewExhibit();
        var p = _f.AddPhotos(exhibit, 7);
        int[] hearts = [2, 9, 0, 14, 5, 8, 6];
        for (int i = 0; i < p.Count; i++)
            _f.Heart(p[i], hearts[i]);

        var result = _f.Service.GetMostLoved(exhibit);

        Assert.Equal([p[3], p[1], p[5], p[6], p[4]], result.Photos);
        Assert.Equal(44, result.TotalHearts);
        Assert.Equal(32, result.SharePercent(p[3]));
        Assert.Equal("44 hearts across this exhibit", result.TotalText);
    }

    [Fact]
    public void Most_loved_ties_keep_the_exhibit_order()
    {
        var exhibit = _f.NewExhibit();
        var p = _f.AddPhotos(exhibit, 4);
        _f.Heart(p[2], 3);
        _f.Heart(p[0], 3);
        _f.Heart(p[3], 5);
        _f.Heart(p[1], 3);

        Assert.Equal([p[3], p[0], p[1], p[2]], _f.Service.GetMostLoved(exhibit).Photos);

        _f.Service.MovePhoto(exhibit, 2, 0); // p2 now first among the tied photos
        Assert.Equal([p[3], p[2], p[0], p[1]], _f.Service.GetMostLoved(exhibit).Photos);
    }

    [Fact]
    public void Most_loved_skips_missing_photos_but_they_keep_their_hearts()
    {
        var exhibit = _f.NewExhibit();
        var p = _f.AddPhotos(exhibit, 3);
        _f.Heart(p[0], 10);
        _f.Heart(p[1], 2);
        _f.MakeMissing(p[0]);

        var result = _f.Service.GetMostLoved(exhibit);
        Assert.Equal([p[1]], result.Photos);
        Assert.Equal(2, result.TotalHearts);
        Assert.Equal(10, p[0].Hearts.Count);
        Assert.Equal(10, _f.Restart().Gallery.Exhibits[0].Photos[0].Hearts.Count);
    }

    [Fact]
    public void Hearts_match_between_showcase_and_most_loved_after_a_restart()
    {
        var exhibit = _f.NewExhibit();
        var p = _f.AddPhotos(exhibit, 2);
        _f.ToExhibitMode();
        var player = _f.Service.StartShowcase(exhibit);
        _f.Service.AddHeart(player.Current!);
        _f.Clock.Advance(TimeSpan.FromSeconds(3));
        _f.Service.AddHeart(player.Next()!);
        _f.Clock.Advance(TimeSpan.FromSeconds(3));
        _f.Service.AddHeart(player.Current!);

        var restarted = _f.Restart();
        var loved = restarted.GetMostLoved(restarted.Gallery.Exhibits[0]);
        Assert.Equal([2, 1], loved.Photos.Select(x => x.Hearts.Count));
        Assert.Equal(p[1].Id, loved.Photos[0].Id);
    }

    // ---- Inactivity ----

    [Fact]
    public void Showcase_inactivity_expires_after_2_minutes()
    {
        var clock = new FakeClock();
        var idle = new InactivityMonitor(InactivityMonitor.ShowcaseTimeout, clock);

        clock.Advance(TimeSpan.FromSeconds(119));
        Assert.False(idle.IsExpired);
        idle.Touch();
        clock.Advance(TimeSpan.FromSeconds(119));
        Assert.False(idle.IsExpired);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(idle.IsExpired);
    }
}

public class ProfileServiceTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void First_launch_has_an_unsaved_profile_and_dark_mode_on()
    {
        using var fresh = new ServiceFixture(setUpPin: false);
        Assert.True(fresh.Startup.Load.IsFirstLaunch);
        Assert.False(fresh.Service.IsPinSetUp);
        Assert.False(fresh.Service.Gallery.Profile.IsSaved);
        Assert.True(fresh.Service.Gallery.Settings.DarkMode);
    }

    [Fact]
    public void Profile_values_are_kept_after_a_restart()
    {
        _f.Service.SetProfileName("Maya Santos");
        _f.Service.SetProfileBio("I shoot city life after dark.");
        _f.Service.SetProfileSpecialties(["Street", "Portrait", "Night"]);
        _f.Service.SetProfileEmail("maya@email.com");
        _f.Service.SetProfileSocialLink("instagram.com/mayasantos");
        _f.Service.SetProfileWebsite("mayasantos.photo");
        _f.Service.SetAvatar(_f.NewOriginal("me.png"));

        var p = _f.Restart().Gallery.Profile;
        Assert.True(p.IsSaved);
        Assert.Equal("MS", p.Initials);
        Assert.Equal("I shoot city life after dark.", p.Bio);
        Assert.Equal(["Street", "Portrait", "Night"], p.Specialties);
        Assert.Equal("maya@email.com", p.Email);
        Assert.Equal("https://instagram.com/mayasantos", p.SocialLinkUrl);
        Assert.Equal("mayasantos.photo", p.Website);
        Assert.StartsWith(_f.Paths.ProfileFolder, p.AvatarPath);
        Assert.True(File.Exists(p.AvatarPath));
    }

    [Fact]
    public void Bad_profile_values_show_their_message_and_are_not_saved()
    {
        _f.Service.SetProfileEmail("maya@email.com");

        Assert.Equal(Fields.ProfileName, Assert.Throws<RuleViolationException>(() => _f.Service.SetProfileName(" ")).Field);
        Assert.Equal(Fields.Email, Assert.Throws<RuleViolationException>(() => _f.Service.SetProfileEmail("maya")).Field);
        Assert.Equal(Fields.SocialLink, Assert.Throws<RuleViolationException>(() => _f.Service.SetProfileSocialLink("not a link")).Field);
        Assert.Equal(Fields.Specialties, Assert.Throws<RuleViolationException>(
            () => _f.Service.SetProfileSpecialties(["a", "b", "c", "d", "e", "f"])).Field);

        var p = _f.Restart().Gallery.Profile;
        Assert.Equal("maya@email.com", p.Email);
        Assert.False(p.IsSaved);
    }

    [Fact]
    public void Done_with_a_blank_name_is_refused()
    {
        Assert.Throws<RuleViolationException>(() => _f.Service.CompleteProfile());
        _f.Service.SetProfileName("Maya");
        _f.Service.CompleteProfile();
        Assert.True(_f.Service.Gallery.Profile.IsSaved);
    }
}
