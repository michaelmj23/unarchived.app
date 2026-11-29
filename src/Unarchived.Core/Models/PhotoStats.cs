namespace Unarchived.Core.Models;

/// <summary>
/// Totals over a set of photos. Callers choose the set: all photos (Owner mode) or only the
/// showable ones (Exhibit mode), so the same math serves both.
/// </summary>
public static class PhotoStats
{
    public static int TotalHearts(IEnumerable<Photo> photos) => photos.Sum(p => p.Hearts.Count);

    /// <summary>
    /// The most common tags across the photos, most used first, up to <paramref name="max"/>.
    /// Ties keep the order in which the tags first appear.
    /// </summary>
    public static IReadOnlyList<string> TopTags(IEnumerable<Photo> photos, int max = Rules.Limits.TopTagsMax)
    {
        var counts = new Dictionary<string, (int Count, int FirstSeen)>();
        int position = 0;
        foreach (string tag in photos.SelectMany(p => p.Tags))
        {
            counts[tag] = counts.TryGetValue(tag, out var c) ? (c.Count + 1, c.FirstSeen) : (1, position);
            position++;
        }

        return counts
            .OrderByDescending(kv => kv.Value.Count)
            .ThenBy(kv => kv.Value.FirstSeen)
            .Take(max)
            .Select(kv => kv.Key)
            .ToList();
    }
}
