using Unarchived.Core.Models;
using Unarchived.Core.Rules;

namespace Unarchived.Core.Tests;

public class ExhibitTests
{
    private static Exhibit NewExhibit(Gallery? gallery = null, string name = "Street at night") =>
        (gallery ?? new Gallery()).CreateExhibit(name);

    // ---- Same photo rules ----

    [Fact]
    public void Same_content_twice_in_one_exhibit_is_rejected_even_under_a_different_file_name()
    {
        var exhibit = NewExhibit();
        string hash = TestData.Hash();
        exhibit.AddPhoto(TestData.Photo(hash, @"C:\Photos\a.jpg"));

        var ex = Assert.Throws<InvalidPhotoException>(
            () => exhibit.AddPhoto(TestData.Photo(hash.ToUpperInvariant(), @"C:\Photos\totally-different.png")));
        Assert.Equal(RuleMessages.DuplicatePhotoInExhibit, ex.Message);
        Assert.Single(exhibit.Photos);
    }

    [Fact]
    public void Same_photo_in_two_exhibits_is_allowed()
    {
        var gallery = new Gallery();
        var a = gallery.CreateExhibit("A");
        var b = gallery.CreateExhibit("B");
        string hash = TestData.Hash();

        a.AddPhoto(TestData.Photo(hash));
        b.AddPhoto(TestData.Photo(hash));

        Assert.True(gallery.IsContentUsedElsewhere(hash, except: a));
        Assert.True(gallery.IsContentUsedElsewhere(hash, except: b));
    }

    [Fact]
    public void Content_used_only_here_is_not_used_elsewhere()
    {
        var gallery = new Gallery();
        var a = gallery.CreateExhibit("A");
        gallery.CreateExhibit("B");
        var photo = TestData.Photo();
        a.AddPhoto(photo);
        Assert.False(gallery.IsContentUsedElsewhere(photo.ContentHash, except: a));
    }

    [Fact]
    public void Duplicates_are_skipped_when_loading()
    {
        var exhibit = NewExhibit();
        string hash = TestData.Hash();
        Assert.True(exhibit.TryAddLoadedPhoto(TestData.Photo(hash)));
        Assert.False(exhibit.TryAddLoadedPhoto(TestData.Photo(hash)));
        Assert.Single(exhibit.Photos);
    }

    // ---- Ordering ----

    [Fact]
    public void Move_changes_order()
    {
        var exhibit = NewExhibit();
        var p1 = TestData.Photo(title: "1");
        var p2 = TestData.Photo(title: "2");
        var p3 = TestData.Photo(title: "3");
        exhibit.AddPhoto(p1);
        exhibit.AddPhoto(p2);
        exhibit.AddPhoto(p3);

        exhibit.MovePhoto(0, 2);
        Assert.Equal([p2, p3, p1], exhibit.Photos);

        exhibit.MovePhoto(2, 0);
        Assert.Equal([p1, p2, p3], exhibit.Photos);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(-1, 0)]
    [InlineData(3, 0)]
    [InlineData(0, -1)]
    public void Out_of_range_move_is_rejected(int from, int to)
    {
        var exhibit = NewExhibit();
        exhibit.AddPhoto(TestData.Photo());
        exhibit.AddPhoto(TestData.Photo());
        exhibit.AddPhoto(TestData.Photo());

        var ex = Assert.Throws<RuleViolationException>(() => exhibit.MovePhoto(from, to));
        Assert.Equal(Fields.Position, ex.Field);
    }

    [Fact]
    public void Remove_takes_the_photo_out_of_this_exhibit_only()
    {
        var exhibit = NewExhibit();
        var photo = TestData.Photo();
        exhibit.AddPhoto(photo);
        exhibit.RemovePhoto(photo);
        Assert.Empty(exhibit.Photos);
        Assert.Throws<RuleViolationException>(() => exhibit.RemovePhoto(photo));
    }

    // ---- Relink / replace ----

    [Fact]
    public void Replacing_the_file_keeps_hearts_and_details()
    {
        var exhibit = NewExhibit();
        var photo = TestData.Photo(hearts: 5, title: "Neon crossing", tags: ["street"]);
        photo.Caption = "Shibuya, 11pm";
        photo.Rotation = 90;
        exhibit.AddPhoto(photo);

        string newHash = TestData.Hash();
        exhibit.ReplacePhotoFile(photo, @"C:\Photos\new.jpg", newHash);

        Assert.Equal(@"C:\Photos\new.jpg", photo.FilePath);
        Assert.Equal(newHash, photo.ContentHash);
        Assert.Equal(5, photo.Hearts.Count);
        Assert.Equal("Neon crossing", photo.Title);
        Assert.Equal("Shibuya, 11pm", photo.Caption);
        Assert.Equal(90, photo.Rotation);
        Assert.Equal(["street"], photo.Tags);
    }

    [Fact]
    public void Relink_to_the_same_content_as_itself_is_allowed()
    {
        var exhibit = NewExhibit();
        var photo = TestData.Photo();
        exhibit.AddPhoto(photo);
        exhibit.ReplacePhotoFile(photo, @"C:\Photos\moved.jpg", photo.ContentHash);
        Assert.Equal(@"C:\Photos\moved.jpg", photo.FilePath);
    }

    [Fact]
    public void Relink_to_blank_or_to_another_photo_in_the_exhibit_is_rejected()
    {
        var exhibit = NewExhibit();
        var a = TestData.Photo();
        var b = TestData.Photo();
        exhibit.AddPhoto(a);
        exhibit.AddPhoto(b);

        Assert.Throws<InvalidPhotoException>(() => exhibit.ReplacePhotoFile(a, "  ", TestData.Hash()));
        Assert.Throws<InvalidPhotoException>(() => exhibit.ReplacePhotoFile(a, @"C:\x.jpg", b.ContentHash));
        Assert.NotEqual(b.ContentHash, a.ContentHash);
    }

    // ---- Showable, missing, hidden ----

    [Fact]
    public void Missing_photos_stay_in_the_exhibit_but_are_not_showable()
    {
        var exhibit = NewExhibit();
        var ok = TestData.Photo(path: @"C:\Photos\ok.jpg", hearts: 2);
        var gone = TestData.Photo(path: @"C:\Photos\gone.jpg", hearts: 3);
        exhibit.AddPhoto(ok);
        exhibit.AddPhoto(gone);
        var probe = new FakeFileProbe(@"C:\Photos\gone.jpg");

        Assert.Equal([ok], exhibit.GetShowablePhotos(probe));
        Assert.Equal([gone], exhibit.GetMissingPhotos(probe));
        Assert.Equal(2, exhibit.Photos.Count);
        Assert.Equal(5, exhibit.TotalHearts);
        Assert.Equal(3, gone.Hearts.Count);
    }

    [Fact]
    public void Two_photos_with_one_missing_is_shown()
    {
        var exhibit = NewExhibit();
        exhibit.AddPhoto(TestData.Photo(path: @"C:\a.jpg"));
        exhibit.AddPhoto(TestData.Photo(path: @"C:\b.jpg"));
        Assert.False(exhibit.IsHiddenFromVisitors(new FakeFileProbe(@"C:\b.jpg")));
    }

    [Fact]
    public void Three_photos_with_two_missing_is_hidden()
    {
        var exhibit = NewExhibit();
        exhibit.AddPhoto(TestData.Photo(path: @"C:\a.jpg"));
        exhibit.AddPhoto(TestData.Photo(path: @"C:\b.jpg"));
        exhibit.AddPhoto(TestData.Photo(path: @"C:\c.jpg"));
        Assert.True(exhibit.IsHiddenFromVisitors(new FakeFileProbe(@"C:\b.jpg", @"C:\c.jpg")));
    }

    [Fact]
    public void Exhibit_with_no_photos_is_never_hidden()
    {
        Assert.False(NewExhibit().IsHiddenFromVisitors(new FakeFileProbe()));
    }

    // ---- Calculated values ----

    [Fact]
    public void Top_tags_are_the_three_most_common_with_ties_in_first_seen_order()
    {
        var exhibit = NewExhibit();
        exhibit.AddPhoto(TestData.Photo(tags: ["rain", "night", "city"]));
        exhibit.AddPhoto(TestData.Photo(tags: ["night", "neon"]));
        exhibit.AddPhoto(TestData.Photo(tags: ["city", "night", "neon"]));
        exhibit.AddPhoto(TestData.Photo(tags: ["rain"]));

        // night 3; rain 2, city 2, neon 2 (rain seen first, then city, then neon)
        Assert.Equal(["night", "rain", "city"], exhibit.TopTags);
    }

    [Fact]
    public void Stats_over_a_subset_exclude_the_rest()
    {
        var ok = TestData.Photo(path: @"C:\ok.jpg", hearts: 4, tags: ["street"]);
        var gone = TestData.Photo(path: @"C:\gone.jpg", hearts: 10, tags: ["night"]);
        var exhibit = NewExhibit();
        exhibit.AddPhoto(ok);
        exhibit.AddPhoto(gone);
        var showable = exhibit.GetShowablePhotos(new FakeFileProbe(@"C:\gone.jpg"));

        Assert.Equal(4, PhotoStats.TotalHearts(showable));
        Assert.Equal(["street"], PhotoStats.TopTags(showable));
        Assert.Equal(14, exhibit.TotalHearts);
    }

    [Fact]
    public void Display_toggles_default_on()
    {
        var exhibit = NewExhibit();
        Assert.True(exhibit.ShowCaptions);
        Assert.True(exhibit.AmbientBackdrop);
        Assert.True(exhibit.VisitorFavorites);
    }
}
