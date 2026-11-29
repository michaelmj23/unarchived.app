namespace Unarchived.Core.Rules;

/// <summary>Tag clean-up (checklist 3.2): lowercase, leading # removed, blanks and duplicates removed.</summary>
public static class TagRules
{
    /// <summary>
    /// Normalizes one tag. Returns null for a blank tag (it is dropped).
    /// Throws when it contains a space or is longer than 20 characters.
    /// </summary>
    public static string? Normalize(string? tag)
    {
        string t = (tag ?? "").Trim().TrimStart('#').Trim();
        if (t.Length == 0)
            return null;
        if (t.Any(char.IsWhiteSpace))
            throw new InvalidPhotoException(RuleMessages.TagHasSpaces, Fields.Tags);

        t = t.ToLowerInvariant();
        if (t.Length > Limits.TagMax)
            throw new InvalidPhotoException(RuleMessages.TagTooLong, Fields.Tags);
        return t;
    }

    /// <summary>Normalizes a list of tags, keeping the first occurrence of each, in order.</summary>
    public static IReadOnlyList<string> NormalizeAll(IEnumerable<string?>? tags)
    {
        var result = new List<string>();
        foreach (string? raw in tags ?? [])
        {
            string? tag = Normalize(raw);
            if (tag is not null && !result.Contains(tag))
                result.Add(tag);
        }
        return result;
    }
}
