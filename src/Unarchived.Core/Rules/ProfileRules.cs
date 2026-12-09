using System.Text.RegularExpressions;

namespace Unarchived.Core.Rules;

/// <summary>Photographer profile checks (checklist 3.2).</summary>
public static partial class ProfileRules
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailShape();

    // One part of a host name: letters, digits and hyphens, not starting or ending with a hyphen.
    [GeneratedRegex(@"^[a-z0-9]([a-z0-9\-]{0,61}[a-z0-9])?$")]
    private static partial Regex HostLabel();

    private static readonly Lazy<HashSet<string>> TopLevelDomains = new(LoadTopLevelDomains);

    /// <summary>
    /// True when <paramref name="ending"/> (like "com", "ph" or "photo") is a real domain ending,
    /// from IANA's list (Rules\TopLevelDomains.txt, built into the app so it works offline).
    /// </summary>
    public static bool IsRealDomainEnding(string? ending) =>
        !string.IsNullOrWhiteSpace(ending) && TopLevelDomains.Value.Contains(ending.Trim().TrimStart('.'));

    private static HashSet<string> LoadTopLevelDomains()
    {
        using Stream stream = typeof(ProfileRules).Assembly.GetManifestResourceStream("Unarchived.Core.TopLevelDomains.txt")
            ?? throw new InvalidOperationException("The list of domain endings is missing from the app.");
        using var reader = new StreamReader(stream);
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.ReadLine() is string line)
        {
            line = line.Trim();
            if (line.Length > 0 && !line.StartsWith('#'))
                set.Add(line);
        }
        return set;
    }

    /// <summary>Name: required, at most 60 characters.</summary>
    public static string ValidateName(string? name)
    {
        string trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0)
            throw new RuleViolationException(RuleMessages.ProfileNameRequired, Fields.ProfileName);
        if (trimmed.Length > Limits.ProfileNameMax)
            throw new RuleViolationException(RuleMessages.ProfileNameTooLong, Fields.ProfileName);
        return trimmed;
    }

    /// <summary>Bio: optional, at most 300 characters.</summary>
    public static string ValidateBio(string? bio)
    {
        string trimmed = (bio ?? "").Trim();
        if (trimmed.Length > Limits.BioMax)
            throw new RuleViolationException(RuleMessages.BioTooLong, Fields.Bio);
        return trimmed;
    }

    /// <summary>
    /// Specialties: blanks and case-insensitive duplicates dropped, at most 5,
    /// each at most 30 characters.
    /// </summary>
    public static IReadOnlyList<string> ValidateSpecialties(IEnumerable<string?>? specialties)
    {
        var result = new List<string>();
        foreach (string? raw in specialties ?? [])
        {
            string s = (raw ?? "").Trim();
            if (s.Length == 0 || result.Any(r => NameRules.SameName(r, s)))
                continue;
            if (s.Length > Limits.SpecialtyMax)
                throw new RuleViolationException(RuleMessages.SpecialtyTooLong, Fields.Specialties);
            result.Add(s);
        }

        if (result.Count > Limits.SpecialtiesMax)
            throw new RuleViolationException(RuleMessages.TooManySpecialties, Fields.Specialties);
        return result;
    }

    /// <summary>Email: optional; if given, must look like name@example.com.</summary>
    public static string ValidateEmail(string? email)
    {
        string trimmed = (email ?? "").Trim();
        if (trimmed.Length > 0 && !EmailShape().IsMatch(trimmed))
            throw new RuleViolationException(RuleMessages.EmailInvalid, Fields.Email);
        return trimmed;
    }

    /// <summary>
    /// Social media link: optional; if given, must be a profile link on one of the
    /// <see cref="SocialSites"/>, like instagram.com/yourname.
    /// </summary>
    public static string ValidateSocialLink(string? link)
    {
        string trimmed = (link ?? "").Trim();
        if (SocialLinkProblem(trimmed) is string problem)
            throw new RuleViolationException(problem, Fields.SocialLink);
        return trimmed;
    }

    /// <summary>Website: optional; if given, must be a real-looking web address, like yourname.com.</summary>
    public static string ValidateWebsite(string? site)
    {
        string trimmed = (site ?? "").Trim();
        if (WebsiteProblem(trimmed) is string problem)
            throw new RuleViolationException(problem, Fields.Website);
        return trimmed;
    }

    /// <summary>What's wrong with a social media link, or null when it's fine (or blank).</summary>
    public static string? SocialLinkProblem(string? link)
    {
        string trimmed = (link ?? "").Trim();
        if (trimmed.Length == 0)
            return null;
        if (ParseWebAddress(trimmed) is not Uri uri)
            return RuleMessages.SocialLinkInvalid;

        string host = SocialSites.StripPrefix(uri.IdnHost.ToLowerInvariant());
        if (SocialSites.Find(host) is not SocialSite site)
            return RuleMessages.SocialLinkUnknownSite;
        return site.IsProfile(uri, host) ? null : RuleMessages.SocialLinkNotProfile(site.Name, site.Example);
    }

    /// <summary>What's wrong with a website address, or null when it's fine (or blank).</summary>
    public static string? WebsiteProblem(string? site)
    {
        string trimmed = (site ?? "").Trim();
        if (trimmed.Length == 0)
            return null;
        return ParseWebAddress(trimmed) is null ? RuleMessages.WebsiteInvalid : null;
    }

    /// <summary>
    /// True for a web address with or without http(s)://, such as "instagram.com/maya" or
    /// "https://maya.photo". The host must contain a dot, and spaces are not allowed.
    /// </summary>
    public static bool IsWebAddress(string? value) => ToAbsoluteUrl(value) is not null;

    /// <summary>
    /// The full address (adding https:// when missing) for a valid web address, used for the
    /// QR code and links. Null when it isn't valid.
    /// </summary>
    public static string? ToAbsoluteUrl(string? value)
    {
        string trimmed = (value ?? "").Trim();
        if (trimmed.Length == 0 || trimmed.Any(char.IsWhiteSpace))
            return null;

        bool hasScheme = trimmed.Contains("://", StringComparison.Ordinal);
        string candidate = hasScheme ? trimmed : "https://" + trimmed;

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri))
            return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return null;

        string host = uri.Host;
        int dot = host.LastIndexOf('.');
        if (dot <= 0 || dot == host.Length - 1)
            return null;

        return uri.AbsoluteUri;
    }

    /// <summary>
    /// The address as a URI when it looks like a real web address: http(s), no spaces, no
    /// user name or password, a host name (not an IP address) made of valid parts, and an ending of
    /// real domain ending (.com, .ph, .photo; see <see cref="IsRealDomainEnding"/>). Null otherwise.
    /// </summary>
    private static Uri? ParseWebAddress(string value)
    {
        if (ToAbsoluteUrl(value) is not string absolute || !Uri.TryCreate(absolute, UriKind.Absolute, out Uri? uri))
            return null;
        if (uri.HostNameType != UriHostNameType.Dns || uri.UserInfo.Length > 0)
            return null;

        string host = uri.IdnHost.ToLowerInvariant();
        if (host.Length > 253)
            return null;
        string[] labels = host.Split('.');
        if (labels.Length < 2 || !labels.All(l => HostLabel().IsMatch(l)) || !IsRealDomainEnding(labels[^1]))
            return null;
        return uri;
    }
}
