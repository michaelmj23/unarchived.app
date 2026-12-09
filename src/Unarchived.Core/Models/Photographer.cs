using Unarchived.Core.Rules;

namespace Unarchived.Core.Models;

/// <summary>
/// The photographer's profile. There is no username: the social media link replaces it.
/// Every setter validates, so a bad value is never stored.
/// </summary>
public sealed class Photographer
{
    /// <summary>Shown on the Home strip until the profile has been saved.</summary>
    public const string PlaceholderName = "Your name";
    public const string PlaceholderInitials = "?";
    public const string PlaceholderSpecialties = "Add your specialties";

    private string _name = "";
    private string _bio = "";
    private IReadOnlyList<string> _specialties = [];
    private string _email = "";
    private string _socialLink = "";
    private string _website = "";
    private string? _avatarPath;

    /// <summary>Required once set; at most 60 characters. Empty only before the profile is first saved.</summary>
    public string Name
    {
        get => _name;
        internal set => _name = ProfileRules.ValidateName(value);
    }

    public string Bio
    {
        get => _bio;
        internal set => _bio = ProfileRules.ValidateBio(value);
    }

    public IReadOnlyList<string> Specialties
    {
        get => _specialties;
        internal set => _specialties = ProfileRules.ValidateSpecialties(value);
    }

    public string Email
    {
        get => _email;
        internal set => _email = ProfileRules.ValidateEmail(value);
    }

    /// <summary>Like "instagram.com/yourname". The QR code points here.</summary>
    public string SocialLink
    {
        get => _socialLink;
        internal set => _socialLink = ProfileRules.ValidateSocialLink(value);
    }

    public string Website
    {
        get => _website;
        internal set => _website = ProfileRules.ValidateWebsite(value);
    }

    /// <summary>Path of the avatar copy in AppData\Local\Unarchived\Profile (JPG or PNG), or null for initials.</summary>
    public string? AvatarPath
    {
        get => _avatarPath;
        internal set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                _avatarPath = null;
                return;
            }
            if (!PhotoRules.IsSupportedImage(value))
                throw new InvalidPhotoException(RuleMessages.UnsupportedImage, Fields.FilePath);
            _avatarPath = value.Trim();
        }
    }

    /// <summary>False until the owner saves the profile for the first time (drives the welcome screen and placeholders).</summary>
    public bool IsSaved { get; private set; }

    /// <summary>Marks the profile as saved. The name must be filled in first.</summary>
    internal void MarkSaved()
    {
        ProfileRules.ValidateName(_name);
        IsSaved = true;
    }

    /// <summary>Restores the saved flag when loading. Not for screens.</summary>
    internal void RestoreSaved(bool isSaved) => IsSaved = isSaved && _name.Length > 0;

    /// <summary>Up to two initials ("Maya Santos" → "MS"), or "?" before the profile is saved.</summary>
    public string Initials
    {
        get
        {
            if (!IsSaved || _name.Length == 0)
                return PlaceholderInitials;
            var words = _name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string first = words[0][..1];
            string last = words.Length > 1 ? words[^1][..1] : "";
            return (first + last).ToUpperInvariant();
        }
    }

    public string DisplayName => IsSaved ? _name : PlaceholderName;

    /// <summary>
    /// Puts back the links from the save file. A link saved before the rules got stricter (Phase 15)
    /// is kept as it was instead of failing the whole load; <see cref="SocialLinkProblem"/> and
    /// <see cref="WebsiteProblem"/> say what to fix, and the next edit has to pass the rules.
    /// </summary>
    internal void RestoreSavedLinks(string? socialLink, string? website)
    {
        _socialLink = (socialLink ?? "").Trim();
        _website = (website ?? "").Trim();
    }

    /// <summary>What's wrong with the saved social media link, or null when it's fine.</summary>
    public string? SocialLinkProblem => ProfileRules.SocialLinkProblem(_socialLink);

    /// <summary>What's wrong with the saved website, or null when it's fine.</summary>
    public string? WebsiteProblem => ProfileRules.WebsiteProblem(_website);

    /// <summary>The full https:// address for the QR code, or null when no valid social link is set.</summary>
    public string? SocialLinkUrl => ProfileRules.ToAbsoluteUrl(_socialLink);
}
