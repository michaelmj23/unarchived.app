using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Tests;

/// <summary>Phase 15: the website must be a real address, the social link a profile on a known site.</summary>
public class LinkRulesTests
{
    // ---- Website ----

    [Theory]
    [InlineData("yourname.com")]
    [InlineData("https://maya.photo")]
    [InlineData("http://maya.photography/portfolio")]
    [InlineData("www.maya.com.ph")]
    [InlineData("studio-maya.co.uk/about?lang=en#top")]
    [InlineData("maya.com:8080")]
    [InlineData("bücher.de")]
    [InlineData("MAYA.COM")]
    public void Real_website_addresses_are_accepted(string site)
    {
        Assert.Null(ProfileRules.WebsiteProblem(site));
        Assert.Equal(site, new Photographer { Website = "  " + site + " " }.Website);
    }

    [Theory]
    [InlineData("asdfgh.qwerty")]       // not a real ending
    [InlineData("lol.x")]
    [InlineData("hello.123")]
    [InlineData("random")]
    [InlineData("a..com")]
    [InlineData(".com")]
    [InlineData("-maya.com")]
    [InlineData("maya-.com")]
    [InlineData("maya_photo.com")]
    [InlineData("192.168.1.10")]
    [InlineData("http://[::1]/")]
    [InlineData("user:pass@maya.com")]
    [InlineData("ftp://maya.com")]
    [InlineData("maya .com")]
    [InlineData("just some words")]
    public void Made_up_website_addresses_are_rejected(string site)
    {
        var ex = Assert.Throws<RuleViolationException>(() => new Photographer { Website = site });
        Assert.Equal(Fields.Website, ex.Field);
        Assert.Equal(RuleMessages.WebsiteInvalid, ex.Message);
    }

    [Fact]
    public void Blank_website_is_allowed()
    {
        Assert.Null(ProfileRules.WebsiteProblem(""));
        Assert.Equal("", new Photographer { Website = "   " }.Website);
    }

    [Theory]
    [InlineData("com", true)]
    [InlineData("ph", true)]
    [InlineData(".photo", true)]
    [InlineData("XN--P1AI", true)]   // .рф written the way addresses store it
    [InlineData("qwerty", false)]
    [InlineData("x", false)]
    [InlineData("", false)]
    public void Domain_endings_come_from_the_built_in_list(string ending, bool real) =>
        Assert.Equal(real, ProfileRules.IsRealDomainEnding(ending));

    // ---- Social media link ----

    [Theory]
    [InlineData("instagram.com/mayasantos")]
    [InlineData("https://www.instagram.com/maya.santos_/")]
    [InlineData("instagram.com/maya?igsh=abc123")]
    [InlineData("facebook.com/maya.santos")]
    [InlineData("https://m.facebook.com/profile.php?id=100012345")]
    [InlineData("x.com/maya_snaps")]
    [InlineData("twitter.com/@maya")]
    [InlineData("tiktok.com/@maya.shoots")]
    [InlineData("threads.net/@maya")]
    [InlineData("youtube.com/@MayaFilms")]
    [InlineData("youtube.com/channel/UC1234abcd")]
    [InlineData("linkedin.com/in/maya-santos")]
    [InlineData("behance.net/mayasantos")]
    [InlineData("flickr.com/photos/maya")]
    [InlineData("vsco.co/maya/gallery")]
    [InlineData("500px.com/p/maya")]
    [InlineData("pinterest.com/maya_pins")]
    [InlineData("bsky.app/profile/maya.bsky.social")]
    [InlineData("maya.tumblr.com")]
    [InlineData("deviantart.com/maya-art")]
    [InlineData("unsplash.com/@maya")]
    [InlineData("dribbble.com/maya")]
    public void Profile_links_on_social_sites_are_accepted(string link)
    {
        Assert.Null(ProfileRules.SocialLinkProblem(link));
        Assert.Equal(link, new Photographer { SocialLink = link }.SocialLink);
    }

    [Theory]
    [InlineData("mayasantos.photo")]
    [InlineData("google.com/maya")]
    [InlineData("instagram.co/maya")]
    [InlineData("instagramm.com/maya")]
    public void Links_to_other_sites_are_rejected_and_point_to_Website(string link)
    {
        var ex = Assert.Throws<RuleViolationException>(() => new Photographer { SocialLink = link });
        Assert.Equal(Fields.SocialLink, ex.Field);
        Assert.Equal(RuleMessages.SocialLinkUnknownSite, ex.Message);
        Assert.Contains("Instagram", ex.Message);
        Assert.Contains("Website", ex.Message);
    }

    [Theory]
    [InlineData("instagram.com", "Instagram", "instagram.com/yourname")]
    [InlineData("instagram.com/p/C0abc123/", "Instagram", "instagram.com/yourname")]
    [InlineData("tiktok.com/maya", "TikTok", "tiktok.com/@yourname")]
    [InlineData("youtube.com/watch?v=abc", "YouTube", "youtube.com/@yourname")]
    [InlineData("linkedin.com/maya", "LinkedIn", "linkedin.com/in/yourname")]
    [InlineData("facebook.com/profile.php", "Facebook", "facebook.com/yourname")]
    [InlineData("x.com/averyveryverylongname", "X", "x.com/yourname")]
    [InlineData("www.tumblr.com", "Tumblr", "yourname.tumblr.com")]
    public void Links_to_a_site_but_not_a_profile_say_how_a_profile_link_looks(string link, string site, string example)
    {
        var ex = Assert.Throws<RuleViolationException>(() => new Photographer { SocialLink = link });
        Assert.Equal(Fields.SocialLink, ex.Field);
        Assert.Equal(RuleMessages.SocialLinkNotProfile(site, example), ex.Message);
    }

    [Theory]
    [InlineData("instagram")]
    [InlineData("insta gram.com/maya")]
    [InlineData("instagram.qwerty/maya")]
    public void Links_that_are_not_web_addresses_get_the_basic_message(string link)
    {
        var ex = Assert.Throws<RuleViolationException>(() => new Photographer { SocialLink = link });
        Assert.Equal(RuleMessages.SocialLinkInvalid, ex.Message);
    }

    [Fact]
    public void The_message_lists_every_site()
    {
        foreach (SocialSite site in SocialSites.All)
            Assert.Contains(site.Name, RuleMessages.SocialLinkUnknownSite);
    }

    // ---- Older saved links ----

    [Fact]
    public void Links_saved_under_the_old_rules_still_load_and_are_flagged()
    {
        using var temp = new TempFolder();
        string file = temp.Combine("gallery.dat");
        var store = new GalleryStore(file, DpapiProtector.Instance);
        var gallery = new Gallery();
        gallery.Profile.Name = "Maya";
        store.Save(gallery);

        // Write links the old rules allowed (any address with a dot) straight into the file.
        var json = System.Text.Json.Nodes.JsonNode.Parse(DpapiProtector.Instance.Unprotect(File.ReadAllBytes(file)))!;
        var profile = json.AsObject().First(kv => kv.Key.Equals("Profile", StringComparison.OrdinalIgnoreCase)).Value!.AsObject();
        profile[profile.First(kv => kv.Key.Equals("SocialLink", StringComparison.OrdinalIgnoreCase)).Key] = "lol.x";
        profile[profile.First(kv => kv.Key.Equals("Website", StringComparison.OrdinalIgnoreCase)).Key] = "asdf.qwerty";
        File.WriteAllBytes(file, DpapiProtector.Instance.Protect(System.Text.Encoding.UTF8.GetBytes(json.ToJsonString())));

        GalleryLoadResult load = new GalleryStore(file, DpapiProtector.Instance).Load();

        Assert.Null(load.BackupPath); // not treated as a damaged file
        Assert.Equal("Maya", load.Gallery.Profile.Name);
        Assert.Equal("lol.x", load.Gallery.Profile.SocialLink);
        Assert.Equal("asdf.qwerty", load.Gallery.Profile.Website);
        Assert.Equal(RuleMessages.SocialLinkInvalid, load.Gallery.Profile.SocialLinkProblem);
        Assert.Equal(RuleMessages.WebsiteInvalid, load.Gallery.Profile.WebsiteProblem);
        Assert.Throws<RuleViolationException>(() => load.Gallery.Profile.Website = "asdf.qwerty");
    }

    [Fact]
    public void Good_saved_links_are_not_flagged()
    {
        var p = new Photographer { SocialLink = "instagram.com/maya", Website = "maya.photo" };
        Assert.Null(p.SocialLinkProblem);
        Assert.Null(p.WebsiteProblem);
    }
}
