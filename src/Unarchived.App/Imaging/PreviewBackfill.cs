using Unarchived.Core.Services;

namespace Unarchived.App.Imaging;

/// <summary>
/// Makes saved previews, on a low-priority background thread, for photos added before previews
/// existed (or whose preview was deleted). Runs once per app start; photos added later get their
/// preview at import.
/// </summary>
public static class PreviewBackfill
{
    private static bool _started;

    /// <summary>Points the image cache at the saved previews and starts the backfill (once).</summary>
    public static void Start(GalleryService service)
    {
        ImageCache.Thumbnails = service.Thumbnails;
        if (_started)
            return;
        _started = true;

        IReadOnlyList<string> copies = service.PhotoCopyPaths(); // read on the UI thread
        var thread = new Thread(() =>
        {
            try
            {
                service.Thumbnails.Backfill(copies);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException)
            {
                // Previews are only a speed-up: anything missed is made when it's first shown.
            }
        })
        {
            IsBackground = true,
            Priority = ThreadPriority.Lowest,
            Name = "Preview backfill",
        };
        thread.Start();
    }
}
