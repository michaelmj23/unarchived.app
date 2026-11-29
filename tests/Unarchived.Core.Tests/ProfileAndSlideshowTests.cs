using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.Core.Tests;

public class ProfileTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_name_is_rejected(string name)
    {
        var profile = new Photographer();
        var ex = Assert.Throws<RuleViolationException>(() => profile.Name = name);
        Assert.Equal(Fields.ProfileName, ex.Field);
        Assert.Throws<RuleViolationException>(() => profile.MarkSaved());
    }

    [Fact]
    public void Name_and_bio_limits()
    {
        var profile = new Photographer { Name = new string('n', 60), Bio = new string('b', 300) };
        Assert.Throws<RuleViolationException>(() => profile.Name = new string('n', 61));
        Assert.Throws<RuleViolationException>(() => profile.Bio = new string('b', 301));
        Assert.Equal(60, profile.Name.Length);
    }

    [Theory]
    [InlineData("maya")]
    [InlineData("maya@")]
    [InlineData("maya@email")]
    [InlineData("maya @email.com")]
    public void Bad_email_is_rejected(string email)
    {
        var ex = Assert.Throws<RuleViolationException>(() => new Photographer().Email = email);
        Assert.Equal(Fields.Email, ex.Field);
    }

    [Theory]
    [InlineData("instagram")]
    [InlineData("not a link")]
    [InlineData("ftp://site.com")]
    [InlineData("http://")]
    [InlineData("instagram.")]
    public void Bad_links_are_rejected(string link)
    {
        var profile = new Photographer();
        Assert.Equal(Fields.SocialLink, Assert.Throws<RuleViolationException>(() => profile.SocialLink = link).Field);
        Assert.Equal(Fields.Website, Assert.Throws<RuleViolationException>(() => profile.Website = link).Field);
    }

    [Fact]
    public void Valid_contact_details_are_kept_and_blanks_allowed()
    {
        var profile = new Photographer
        {
            Email = "maya@email.com",
            SocialLink = "instagram.com/mayasantos",
            Website = "https://mayasantos.photo",
        };
        Assert.Equal("https://instagram.com/mayasantos", profile.SocialLinkUrl);

        profile.Email = "";
        profile.SocialLink = " ";
        profile.Website = "";
        Assert.Null(profile.SocialLinkUrl);
    }

    [Fact]
    public void More_than_five_specialties_is_rejected()
    {
        var profile = new Photographer { Specialties = ["Street", "Portrait", "Night", "Event", "Travel"] };
        var ex = Assert.Throws<RuleViolationException>(
            () => profile.Specialties = ["a", "b", "c", "d", "e", "f"]);
        Assert.Equal(Fields.Specialties, ex.Field);
        Assert.Equal(5, profile.Specialties.Count);
    }

    [Fact]
    public void Specialties_drop_blanks_and_duplicates()
    {
        var profile = new Photographer { Specialties = ["Street", " ", "street", "Night"] };
        Assert.Equal(["Street", "Night"], profile.Specialties);
    }

    [Fact]
    public void Placeholders_show_until_the_profile_is_saved()
    {
        var profile = new Photographer { Name = "Maya Santos" };
        Assert.Equal("?", profile.Initials);
        Assert.Equal("Your name", profile.DisplayName);

        profile.MarkSaved();
        Assert.Equal("MS", profile.Initials);
        Assert.Equal("Maya Santos", profile.DisplayName);
    }

    [Fact]
    public void Avatar_must_be_jpg_or_png()
    {
        var profile = new Photographer { AvatarPath = @"C:\Profile\me.png" };
        Assert.Throws<InvalidPhotoException>(() => profile.AvatarPath = @"C:\Profile\me.gif");
        Assert.Equal(@"C:\Profile\me.png", profile.AvatarPath);
        profile.AvatarPath = null;
        Assert.Null(profile.AvatarPath);
    }
}

public class SlideshowPlayerTests
{
    [Fact]
    public void Next_and_previous_wrap_both_ways()
    {
        var a = TestData.Photo(title: "a");
        var b = TestData.Photo(title: "b");
        var c = TestData.Photo(title: "c");
        var player = new SlideshowPlayer<Photo>([a, b, c]);

        Assert.Same(a, player.Current);
        Assert.Same(c, player.Previous());
        Assert.Same(a, player.Next());
        player.Next();
        Assert.Same(c, player.Next());
        Assert.True(player.IsAtLast);
        Assert.Equal("3 / 3", player.PositionText);
        Assert.Same(a, player.Next());
    }

    [Fact]
    public void Empty_list_is_safe()
    {
        var player = new SlideshowPlayer<Photo>([]);
        Assert.True(player.IsEmpty);
        Assert.Null(player.Current);
        Assert.Null(player.Next());
        Assert.Null(player.Previous());
        Assert.Null(player.GoTo(0));
        Assert.Null(player.Restart());
        Assert.False(player.IsAtLast);
        Assert.Equal(-1, player.Index);
    }

    [Fact]
    public void GoTo_jumps_and_ignores_bad_positions()
    {
        var photos = Enumerable.Range(0, 4).Select(_ => TestData.Photo()).ToList();
        var player = new SlideshowPlayer<Photo>(photos);
        Assert.Same(photos[2], player.GoTo(2));
        Assert.Same(photos[2], player.GoTo(9));
        Assert.Same(photos[0], player.Restart());
    }
}
