using Unarchived.Core.Models;

namespace Unarchived.Core.Services;

/// <summary>One file chosen for import, with the type the owner picked for it.</summary>
public sealed record PhotoImport(string SourcePath, PhotoType Type);

/// <summary>
/// Photo copies that are no longer used anywhere after a removal, replace or exhibit deletion.
/// The screen asks "Also delete the copied photo from this computer?" (default No) once for the
/// whole list, and calls <see cref="GalleryService.DeleteCopies"/> only on Yes. When the list is
/// empty (for example the copy is shared with another exhibit) the question is not asked.
/// </summary>
public sealed record CopyCleanup(IReadOnlyList<string> CopiesToAskAbout)
{
    public static CopyCleanup None { get; } = new([]);

    public bool ShouldAsk => CopiesToAskAbout.Count > 0;
}

/// <summary>What a screen shows for an exhibit card, already filtered for the current mode.</summary>
/// <param name="CoverPhoto">The first photo whose file exists, or null.</param>
/// <param name="CanShowcase">False when there is no showable photo (Start showcase is disabled).</param>
/// <param name="ShowcaseBlockedReason">Tooltip text for the disabled Start showcase button.</param>
public sealed record ExhibitSummary(
    Exhibit Exhibit,
    int PhotoCount,
    int HeartCount,
    IReadOnlyList<string> TopTags,
    Photo? CoverPhoto,
    int MissingCount,
    bool CanShowcase,
    string? ShowcaseBlockedReason)
{
    public string CountsText => $"{Plural(PhotoCount, "photo")} | {Plural(HeartCount, "heart")}";

    internal static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";
}

/// <summary>The three Profile stat tiles, already filtered for the current mode.</summary>
public sealed record GalleryStats(int Exhibits, int Photos, int Hearts)
{
    /// <summary>"3 exhibits | 35 photos" for the Home header.</summary>
    public string HeaderText => $"{ExhibitSummary.Plural(Exhibits, "exhibit")} | {ExhibitSummary.Plural(Photos, "photo")}";
}

/// <summary>Most loved: the top photos by hearts plus the total they are a share of.</summary>
/// <param name="TotalHearts">All hearts across the exhibit's showable photos.</param>
/// <param name="Scope">What the total covers, for <see cref="TotalText"/>: "this exhibit" or "all exhibits".</param>
public sealed record MostLovedResult(IReadOnlyList<Photo> Photos, int TotalHearts, string Scope = "this exhibit")
{
    public bool IsEmpty => Photos.Count == 0;

    public const string EmptyMessage = "No hearts yet. Share the showcase to collect some.";

    /// <summary>"42 hearts across this exhibit".</summary>
    public string TotalText => $"{ExhibitSummary.Plural(TotalHearts, "heart")} across {Scope}";

    /// <summary>The photo's share of all hearts, 0 to 100, rounded.</summary>
    public int SharePercent(Photo photo) =>
        TotalHearts == 0 ? 0 : (int)Math.Round(photo.Hearts.Count * 100.0 / TotalHearts, MidpointRounding.AwayFromZero);
}

/// <summary>One of the most-hearted photos across all exhibits, with the exhibit it is in.</summary>
public sealed record BestWorkItem(Photo Photo, Exhibit Exhibit);

/// <summary>What happened when a visitor hearted a photo.</summary>
public sealed record HeartResult(int NewCount, TimeSpan Cooldown);
