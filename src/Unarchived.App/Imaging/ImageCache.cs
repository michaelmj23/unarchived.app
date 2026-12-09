using Unarchived.Core.Imaging;
using Unarchived.Core.Models;
using Unarchived.Core.Services;
using Unarchived.Core.Storage;

namespace Unarchived.App.Imaging;

/// <summary>
/// Scaled copies of photos, cached so large exhibits stay fast. Files are read into memory and
/// released immediately (never locked). Cached bitmaps are shared: callers must not dispose them.
/// <para>
/// Thumbnails come from the small saved previews (<see cref="ThumbnailStore"/>) when there is one,
/// which is about 20 times faster than shrinking the full photo. Grids and strips use
/// <see cref="GetOrQueue"/>: it never blocks, it loads on a background thread and repaints the
/// control when the image is ready. The Showcase and viewer use <see cref="Get"/> for the photo on
/// screen and <see cref="Prefetch"/> for the next and previous ones.
/// </para>
/// </summary>
public static class ImageCache
{
    /// <summary>Longest side for grid and card thumbnails (the size of the saved previews).</summary>
    public const int Thumbnail = ThumbnailStore.Size;

    /// <summary>Longest side for full-screen viewing.</summary>
    public const int Display = 2400;

    private const int MaxThumbnails = 400;
    private const int MaxDisplay = 8;
    private const int Workers = 2;

    // Everything below is only touched on the UI thread, except the queue (guarded by QueueLock).
    private static readonly Dictionary<(string Path, int Size), Bitmap> Cache = [];
    private static readonly LinkedList<(string Path, int Size)> Order = new();
    private static readonly HashSet<(string Path, int Size)> Unreadable = [];
    private static readonly Dictionary<(string Path, int Size), List<WeakReference<Control>>> Waiting = [];

    private static readonly object QueueLock = new();
    private static readonly LinkedList<(string Path, int Size)> Queue = new(); // newest first
    private static int _busyWorkers;
    private static Control? _marshal;   // hands finished images back to the UI thread
    private static int _uiThreadId;

    /// <summary>The saved previews to use for thumbnails. Set once the gallery is open.</summary>
    public static ThumbnailStore? Thumbnails { get; set; }

    /// <summary>
    /// False makes <see cref="GetOrQueue"/> load right away, like <see cref="Get"/>. The scripted
    /// checks and screenshots turn this off so every image is drawn in the first paint.
    /// </summary>
    public static bool LoadInBackground { get; set; } = true;

    /// <summary>
    /// The image scaled so its longest side is at most <paramref name="maxSide"/>, or null when the
    /// file is missing or unreadable. Loads right away if it isn't cached (this can take a moment
    /// for a large photo that has no saved preview).
    /// </summary>
    public static Bitmap? Get(string? path, int maxSide = Thumbnail)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var key = (Path.GetFullPath(path), maxSide);
        if (TryHit(key, out Bitmap? hit))
            return hit;

        Bitmap? loaded = Load(key);
        if (loaded is null)
            return null;
        Add(key, loaded);
        return loaded;
    }

    /// <summary>
    /// Returns the cached image, or null and starts loading it in the background. When it is ready,
    /// <paramref name="requester"/> is repainted. <paramref name="loading"/> is true while it is on
    /// its way, so the caller draws a plain placeholder instead of "File not found".
    /// </summary>
    public static Bitmap? GetOrQueue(string? path, int maxSide, Control requester, out bool loading)
    {
        loading = false;
        if (string.IsNullOrWhiteSpace(path))
            return null;

        var key = (Path.GetFullPath(path), maxSide);
        if (TryHit(key, out Bitmap? hit))
            return hit;
        if (Unreadable.Contains(key))
            return null;

        if (!LoadInBackground || !OnUiThread())
            return Get(path, maxSide);

        if (!Waiting.TryGetValue(key, out var waiting))
        {
            Waiting[key] = waiting = [];
            Enqueue(key);
        }
        else
        {
            Bump(key);
        }
        if (!waiting.Any(w => w.TryGetTarget(out Control? c) && ReferenceEquals(c, requester)))
            waiting.Add(new WeakReference<Control>(requester));
        loading = true;
        return null;
    }

    /// <summary>Starts loading an image in the background so it is ready when it's needed (next photo in a slideshow).</summary>
    public static void Prefetch(string? path, int maxSide = Display)
    {
        if (string.IsNullOrWhiteSpace(path) || !LoadInBackground || !OnUiThread())
            return;
        var key = (Path.GetFullPath(path), maxSide);
        if (Cache.ContainsKey(key) || Unreadable.Contains(key) || Waiting.ContainsKey(key))
            return;
        Waiting[key] = [];
        Enqueue(key);
    }

    /// <summary>True when the image is loaded and ready to draw at this size.</summary>
    public static bool IsCached(string? path, int maxSide) =>
        !string.IsNullOrWhiteSpace(path) && Cache.ContainsKey((Path.GetFullPath(path), maxSide));

    /// <summary>Starts loading the photos before and after the current one, so stepping is instant.</summary>
    public static void PrefetchAround<T>(SlideshowPlayer<T> player, int maxSide = Display) where T : class, IPresentable
    {
        if (player.Count < 2 || player.Index < 0)
            return;
        Prefetch(player.Items[(player.Index + 1) % player.Count].FilePath, maxSide);
        Prefetch(player.Items[(player.Index - 1 + player.Count) % player.Count].FilePath, maxSide);
    }

    /// <summary>Drops cached copies of a file (after it was replaced or deleted).</summary>
    public static void Forget(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;
        string full = Path.GetFullPath(path);
        bool Same((string Path, int Size) k) => string.Equals(k.Path, full, StringComparison.OrdinalIgnoreCase);
        foreach (var key in Cache.Keys.Where(Same).ToList())
        {
            Cache[key].Dispose();
            Cache.Remove(key);
            Order.Remove(key);
        }
        Unreadable.RemoveWhere(Same);
    }

    // ---- Cache ----

    private static bool TryHit((string Path, int Size) key, out Bitmap? hit)
    {
        if (Cache.TryGetValue(key, out hit))
        {
            Order.Remove(key);
            Order.AddFirst(key);
            return true;
        }
        return false;
    }

    private static void Add((string Path, int Size) key, Bitmap image)
    {
        if (Cache.Remove(key, out Bitmap? old))
        {
            old.Dispose();
            Order.Remove(key);
        }
        Cache[key] = image;
        Order.AddFirst(key);
        Unreadable.Remove(key);
        Evict(key.Size == Display ? MaxDisplay : MaxThumbnails, key.Size);
    }

    private static void Evict(int limit, int size)
    {
        var sameSize = Order.Where(k => k.Size == size).ToList();
        for (int i = limit; i < sameSize.Count; i++)
        {
            var key = sameSize[i];
            Cache[key].Dispose();
            Cache.Remove(key);
            Order.Remove(key);
        }
    }

    /// <summary>Loads and shrinks one image. Safe to call from a background thread.</summary>
    private static Bitmap? Load((string Path, int Size) key)
    {
        if (key.Size == Thumbnail && Thumbnails?.PathFor(key.Path) is not null)
            return Thumbnails.LoadOrCreate(key.Path);

        try
        {
            return ImageLoader.Decode(File.ReadAllBytes(key.Path), image => ImageLoader.Shrink(image, key.Size));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            return null;
        }
    }

    // ---- Background loading ----

    /// <summary>
    /// True on the UI thread (where the cache lives). The first call there creates a hidden control
    /// used to hand finished images back to that thread.
    /// </summary>
    private static bool OnUiThread()
    {
        if (_marshal is null)
        {
            // The UI thread is the STA thread that draws the windows; the loader threads never are.
            if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                return false;
            _marshal = new Control();
            _ = _marshal.Handle;
            _uiThreadId = Environment.CurrentManagedThreadId;
        }
        return Environment.CurrentManagedThreadId == _uiThreadId && !_marshal.IsDisposed;
    }

    private static void Enqueue((string Path, int Size) key)
    {
        lock (QueueLock)
        {
            Queue.AddFirst(key);
            if (_busyWorkers >= Workers)
                return;
            _busyWorkers++;
        }
        var thread = new Thread(WorkLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Image loader" };
        thread.Start();
    }

    /// <summary>Moves a queued image to the front: the newest request is usually what's on screen.</summary>
    private static void Bump((string Path, int Size) key)
    {
        lock (QueueLock)
        {
            if (Queue.Remove(key))
                Queue.AddFirst(key);
        }
    }

    private static void WorkLoop()
    {
        while (true)
        {
            (string Path, int Size) key;
            lock (QueueLock)
            {
                if (Queue.First is null)
                {
                    _busyWorkers--;
                    return;
                }
                key = Queue.First.Value;
                Queue.RemoveFirst();
            }

            Bitmap? image = null;
            try
            {
                image = Load(key);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
            {
                image = null;
            }
            try
            {
                _marshal!.BeginInvoke(() => Arrived(key, image));
            }
            catch (InvalidOperationException)
            {
                image?.Dispose(); // the app is closing
            }
        }
    }

    /// <summary>On the UI thread: store the loaded image and repaint whoever asked for it.</summary>
    private static void Arrived((string Path, int Size) key, Bitmap? image)
    {
        Waiting.Remove(key, out var waiting);
        if (image is null)
            Unreadable.Add(key);
        else
            Add(key, image);

        foreach (var weak in waiting ?? [])
        {
            if (weak.TryGetTarget(out Control? control) && !control.IsDisposed && control.IsHandleCreated)
                control.Invalidate();
        }
    }
}
