using System.Text.RegularExpressions;

namespace Unarchived.Core.Rules;

/// <summary>One social site the social media link may point to.</summary>
/// <param name="Name">How the site is named in messages ("Instagram").</param>
/// <param name="Domains">Its addresses, without "www." ("instagram.com").</param>
/// <param name="Example">A profile link to show in messages ("instagram.com/yourname").</param>
/// <param name="ProfilePath">Matches the path of a profile link ("/yourname"), not a post or the home page.</param>
public sealed record SocialSite(string Name, string[] Domains, string Example, Regex ProfilePath)
{
    /// <summary>True when the link (already checked to be a web address) is a profile on this site.</summary>
    internal bool IsProfile(Uri uri, string host)
    {
        // Tumblr blogs also live at yourname.tumblr.com.
        if (host != Domains[0] && host.EndsWith("." + Domains[0], StringComparison.Ordinal))
            return uri.AbsolutePath is "/" or "";

        if (Name == "Facebook" && uri.AbsolutePath.Equals("/profile.php", StringComparison.OrdinalIgnoreCase))
            return Regex.IsMatch(uri.Query, @"[?&]id=\d+");

        return ProfilePath.IsMatch(uri.AbsolutePath);
    }
}

/// <summary>The social sites a social media link may point to (checklist 3.2, tightened in Phase 15).</summary>
public static class SocialSites
{
    private static Regex P(string pattern) => new("^" + pattern + "/?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Every accepted site, in the order messages list them.</summary>
    public static readonly IReadOnlyList<SocialSite> All =
    [
        new("Instagram", ["instagram.com", "instagr.am"], "instagram.com/yourname", P(@"/[a-z0-9._]{1,30}")),
        new("Facebook", ["facebook.com", "fb.com"], "facebook.com/yourname", P(@"/[a-z0-9.\-]{2,50}")),
        new("X", ["x.com", "twitter.com"], "x.com/yourname", P(@"/@?[a-z0-9_]{1,15}")),
        new("TikTok", ["tiktok.com"], "tiktok.com/@yourname", P(@"/@[a-z0-9._]{2,24}")),
        new("Threads", ["threads.net", "threads.com"], "threads.net/@yourname", P(@"/@[a-z0-9._]{1,30}")),
        new("YouTube", ["youtube.com"], "youtube.com/@yourname", P(@"/(@[a-z0-9._\-]{3,30}|c/[^/]+|channel/[a-z0-9_\-]+|user/[^/]+)")),
        new("LinkedIn", ["linkedin.com"], "linkedin.com/in/yourname", P(@"/(in|company)/[^/]+")),
        new("Behance", ["behance.net"], "behance.net/yourname", P(@"/[a-z0-9_\-]{3,}")),
        new("Flickr", ["flickr.com"], "flickr.com/photos/yourname", P(@"/(photos|people)/[^/]+")),
        new("VSCO", ["vsco.co"], "vsco.co/yourname", P(@"/[a-z0-9_\-]+(/gallery)?")),
        new("500px", ["500px.com"], "500px.com/p/yourname", P(@"/(p/)?[a-z0-9_.\-]+")),
        new("Pinterest", ["pinterest.com"], "pinterest.com/yourname", P(@"/[a-z0-9_]{3,30}")),
        new("Bluesky", ["bsky.app"], "bsky.app/profile/yourname.bsky.social", P(@"/profile/[^/]+")),
        new("Tumblr", ["tumblr.com"], "yourname.tumblr.com", P(@"/[a-z0-9\-]+")),
        new("DeviantArt", ["deviantart.com"], "deviantart.com/yourname", P(@"/[a-z0-9\-]+")),
        new("Unsplash", ["unsplash.com"], "unsplash.com/@yourname", P(@"/@[a-z0-9_]+")),
        new("Dribbble", ["dribbble.com"], "dribbble.com/yourname", P(@"/[a-z0-9_\-]+")),
    ];

    /// <summary>"Instagram, Facebook, X, … or Dribbble", for messages.</summary>
    public static string NameList => string.Join(", ", All.Take(All.Count - 1).Select(s => s.Name)) + " or " + All[^1].Name;

    /// <summary>The site a host belongs to ("www.instagram.com" → Instagram), or null.</summary>
    public static SocialSite? Find(string host)
    {
        string h = StripPrefix(host.ToLowerInvariant());
        return All.FirstOrDefault(s => s.Domains.Any(d => h == d || h.EndsWith("." + d, StringComparison.Ordinal) && s.Name == "Tumblr"));
    }

    /// <summary>Drops "www.", "m.", "mobile." and "web." from the front of a host.</summary>
    internal static string StripPrefix(string host)
    {
        foreach (string prefix in new[] { "www.", "m.", "mobile.", "web." })
        {
            if (host.StartsWith(prefix, StringComparison.Ordinal))
                return host[prefix.Length..];
        }
        return host;
    }
}
