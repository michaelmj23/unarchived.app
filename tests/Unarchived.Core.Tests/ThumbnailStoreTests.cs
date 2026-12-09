using System.Drawing;
using Unarchived.Core.Imaging;
using Unarchived.Core.Rules;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Tests;

/// <summary>Saved previews (Photos\Thumbs) and the parallel import that makes them.</summary>
public class ThumbnailStoreTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly PhotoStore _store;

    public ThumbnailStoreTests()
    {
        _store = new PhotoStore(_temp.Combine("Photos"));
    }

    public void Dispose() => _temp.Dispose();

    private ThumbnailStore Thumbs => _store.Thumbnails;

    private string Original(string name, Color color, int width = 40, int height = 30) =>
        TestImages.Write(_temp.Combine("Originals", name), color, width, height);

    private static Color Shade(int i) => Color.FromArgb(20 + i * 7 % 200, 200 - i * 5 % 180, 60 + i * 11 % 190);

    private string[] FilesIn(string folder) => Directory.Exists(folder) ? Directory.GetFiles(folder) : [];

    [Fact]
    public void Import_saves_a_preview_next_to_the_copy()
    {
        var stored = _store.Import(Original("street.jpg", Color.SteelBlue, 1600, 1200));

        string? preview = Thumbs.PathFor(stored.CopyPath);
        Assert.NotNull(preview);
        Assert.True(File.Exists(preview));
        Assert.Equal(Path.Combine(_store.Folder, "Thumbs", Path.GetFileNameWithoutExtension(stored.CopyPath) + ".jpg"), preview);
        Assert.True(Thumbs.HasCurrent(stored.CopyPath));
    }

    [Fact]
    public void Preview_is_shrunk_to_480_on_the_longest_side_keeping_the_shape()
    {
        var stored = _store.Import(Original("wide.jpg", Color.Olive, 1600, 1200));

        using Bitmap? preview = Thumbs.TryLoad(stored.CopyPath);
        Assert.NotNull(preview);
        Assert.Equal(ThumbnailStore.Size, preview!.Width);
        Assert.Equal(360, preview.Height);
    }

    [Fact]
    public void Small_photos_are_not_enlarged()
    {
        var stored = _store.Import(Original("tiny.jpg", Color.Plum, 40, 30));

        using Bitmap? preview = Thumbs.TryLoad(stored.CopyPath);
        Assert.Equal(new Size(40, 30), preview!.Size);
    }

    [Fact]
    public void A_png_copy_gets_a_png_preview_so_transparency_is_kept()
    {
        var stored = _store.Import(Original("logo.png", Color.Gold));

        Assert.EndsWith(".png", Thumbs.PathFor(stored.CopyPath));
        Assert.True(File.Exists(Thumbs.PathFor(stored.CopyPath)));
    }

    [Fact]
    public void Only_copies_directly_in_the_Photos_folder_get_previews()
    {
        Assert.Null(Thumbs.PathFor(_temp.Combine("Profile", "avatar.png")));
        Assert.Null(Thumbs.PathFor(Path.Combine(Thumbs.Folder, "abc.jpg")));
        Assert.Null(Thumbs.PathFor(""));
        Assert.Null(Thumbs.PathFor(null));
        Assert.NotNull(Thumbs.PathFor(Path.Combine(_store.Folder, "abc.jpg")));
    }

    [Fact]
    public void Previews_do_not_count_as_copies()
    {
        _store.Import(Original("a.jpg", Color.Teal));

        Assert.Single(FilesIn(_store.Folder));
        Assert.Single(FilesIn(Thumbs.Folder));
    }

    [Fact]
    public void Deleting_a_copy_deletes_its_preview()
    {
        var stored = _store.Import(Original("a.jpg", Color.Teal));
        string preview = Thumbs.PathFor(stored.CopyPath)!;

        _store.DeleteCopy(stored.CopyPath);

        Assert.False(File.Exists(stored.CopyPath));
        Assert.False(File.Exists(preview));
    }

    [Fact]
    public void A_preview_older_than_its_copy_is_made_again()
    {
        var stored = _store.Import(Original("a.jpg", Color.Teal));
        string preview = Thumbs.PathFor(stored.CopyPath)!;
        File.SetLastWriteTimeUtc(preview, DateTime.UtcNow.AddDays(-2));
        File.SetLastWriteTimeUtc(stored.CopyPath, DateTime.UtcNow.AddDays(-1));

        Assert.False(Thumbs.HasCurrent(stored.CopyPath));
        Assert.Null(Thumbs.TryLoad(stored.CopyPath));

        using Bitmap? again = Thumbs.LoadOrCreate(stored.CopyPath);
        Assert.NotNull(again);
        Assert.True(Thumbs.HasCurrent(stored.CopyPath));
    }

    [Fact]
    public void A_damaged_preview_is_made_again_from_the_copy()
    {
        var stored = _store.Import(Original("a.jpg", Color.Teal, 800, 600));
        string preview = Thumbs.PathFor(stored.CopyPath)!;
        File.WriteAllBytes(preview, [1, 2, 3]);

        using Bitmap? loaded = Thumbs.LoadOrCreate(stored.CopyPath);

        Assert.NotNull(loaded);
        Assert.Equal(ThumbnailStore.Size, loaded!.Width);
        using Bitmap? saved = Thumbs.TryLoad(stored.CopyPath);
        Assert.NotNull(saved);
    }

    [Fact]
    public void No_preview_is_made_for_a_missing_copy()
    {
        string gone = Path.Combine(_store.Folder, "missing.jpg");

        Assert.Null(Thumbs.LoadOrCreate(gone));
        Assert.False(File.Exists(Thumbs.PathFor(gone)));
    }

    [Fact]
    public void Backfill_makes_previews_only_for_copies_without_one()
    {
        var a = _store.Import(Original("a.jpg", Color.Teal));
        var b = _store.Import(Original("b.jpg", Color.Coral));
        File.Delete(Thumbs.PathFor(b.CopyPath)!);
        string gone = Path.Combine(_store.Folder, "gone.jpg");

        int made = Thumbs.Backfill([a.CopyPath, b.CopyPath, b.CopyPath, gone]);

        Assert.Equal(1, made);
        Assert.True(Thumbs.HasCurrent(b.CopyPath));
        Assert.Equal(0, Thumbs.Backfill([a.CopyPath, b.CopyPath]));
    }

    [Fact]
    public void Backfill_stops_when_cancelled()
    {
        var a = _store.Import(Original("a.jpg", Color.Teal));
        File.Delete(Thumbs.PathFor(a.CopyPath)!);

        Assert.Equal(0, Thumbs.Backfill([a.CopyPath], new CancellationToken(canceled: true)));
        Assert.False(Thumbs.HasCurrent(a.CopyPath));
    }

    [Fact]
    public void Reusing_an_old_copy_without_a_preview_gives_it_one()
    {
        string original = Original("a.jpg", Color.Teal);
        var first = _store.Import(original);
        File.Delete(Thumbs.PathFor(first.CopyPath)!);

        var second = _store.Import(original);

        Assert.False(second.IsNewCopy);
        Assert.True(Thumbs.HasCurrent(second.CopyPath));
    }

    // ---- Parallel import ----

    [Fact]
    public void A_large_batch_keeps_the_order_of_the_files_and_reports_every_one()
    {
        var originals = Enumerable.Range(0, 24).Select(i => Original($"p{i:00}.jpg", Shade(i), 300, 200)).ToList();
        var reports = new List<int>();
        var progress = new SyncProgress(reports);

        var stored = _store.ImportBatch(originals, progress);

        Assert.Equal(originals, stored.Select(s => s.SourcePath));
        Assert.All(stored, s => Assert.True(s.IsNewCopy));
        Assert.Equal(24, stored.Select(s => s.CopyPath).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 24), reports);
        Assert.Equal(24, FilesIn(Thumbs.Folder).Length);
    }

    [Fact]
    public void The_same_file_twice_in_one_batch_makes_one_copy()
    {
        string original = Original("twice.jpg", Color.Navy);
        string other = Original("other.jpg", Color.Maroon);

        var stored = _store.ImportBatch([original, other, original]);

        Assert.Equal(stored[0].CopyPath, stored[2].CopyPath);
        Assert.Single(stored, s => s.CopyPath == stored[0].CopyPath && s.IsNewCopy);
        Assert.Equal(2, FilesIn(_store.Folder).Length);
    }

    [Fact]
    public void One_bad_file_in_a_large_batch_leaves_no_copies_or_previews()
    {
        var originals = Enumerable.Range(0, 16).Select(i => Original($"p{i:00}.jpg", Shade(i), 300, 200)).ToList();
        originals.Insert(9, TestImages.WriteCorrupt(_temp.Combine("Originals", "broken.jpg")));

        var ex = Assert.Throws<InvalidPhotoException>(() => _store.ImportBatch(originals));

        Assert.Contains("broken.jpg", ex.Message);
        Assert.Empty(FilesIn(_store.Folder));
        Assert.Empty(FilesIn(Thumbs.Folder));
    }

    [Fact]
    public void Colors_read_from_the_preview_match_the_full_photo()
    {
        using var full = TestImages.TwoTone(Color.FromArgb(200, 40, 40), Color.FromArgb(40, 40, 200), 1600, 900);
        string path = _temp.Combine("Originals", "two.png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        full.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        var fromFull = new DominantColorExtractor().Extract(full);

        var stored = _store.Import(path);

        Assert.Equal(fromFull.Count, stored.DominantColors.Count);
        foreach (string hex in fromFull)
            ColorAssert.ContainsNear(hex, stored.DominantColors, tolerance: 6);
    }

    /// <summary>Records reports right away (Progress&lt;T&gt; would post them to a thread-pool thread).</summary>
    private sealed class SyncProgress(List<int> reports) : IProgress<int>
    {
        public void Report(int value)
        {
            lock (reports)
                reports.Add(value);
        }
    }
}
