using System.Text.RegularExpressions;

namespace Unarchived.Core.Rules;

/// <summary>Photographer profile checks (checklist 3.2).</summary>
public static partial class ProfileRules
{
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailShape();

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

    /// <summary>Social media link: optional; if given, must be a valid web address.</summary>
    public static string ValidateSocialLink(string? link) =>
        ValidateWebAddress(link, RuleMessages.SocialLinkInvalid, Fields.SocialLink);

    /// <summary>Website: optional; if given, must be a valid web address.</summary>
    public static string ValidateWebsite(string? site) =>
        ValidateWebAddress(site, RuleMessages.WebsiteInvalid, Fields.Website);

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

    private static string ValidateWebAddress(string? value, string message, string field)
    {
        string trimmed = (value ?? "").Trim();
        if (trimmed.Length > 0 && !IsWebAddress(trimmed))
            throw new RuleViolationException(message, field);
        return trimmed;
    }
}
