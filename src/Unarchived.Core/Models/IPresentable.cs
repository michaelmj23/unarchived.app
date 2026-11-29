namespace Unarchived.Core.Models;

/// <summary>Anything that can be shown in a slideshow (Showcase, Most loved, the full-screen viewer).</summary>
public interface IPresentable
{
    string Title { get; }

    /// <summary>Path of the image to show (the copy in the Photos folder).</summary>
    string FilePath { get; }

    /// <summary>0, 90, 180 or 270 degrees, applied when the photo is drawn.</summary>
    int Rotation { get; }

    /// <summary>Up to four hex colors; the first one tints the ambient backdrop.</summary>
    IReadOnlyList<string> DominantColors { get; }

    /// <summary>The line shown under the title on the caption card.</summary>
    string GetCaptionText();
}
