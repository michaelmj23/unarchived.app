using System.Drawing;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Tests;

public class PhotoStoreTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly PhotoStore _store;

    public PhotoStoreTests()
    {
        _store = new PhotoStore(_temp.Combine("Photos"));
    }

    public void Dispose() => _temp.Dispose();

    private string Original(string name, Color color) => TestImages.Write(_temp.Combine("Originals", name), color);

    private string[] CopiesOnDisk() =>
        Directory.Exists(_store.Folder) ? Directory.GetFiles(_store.Folder) : [];

    [Fact]
    public void Copy_is_byte_identical_to_the_original()
    {
        string original = Original("neon.jpg", Color.SteelBlue);
        var stored = _store.Import(original);

        Assert.True(stored.IsNewCopy);
        Assert.True(_store.IsInStore(stored.CopyPath));
        Assert.Equal(File.ReadAllBytes(original), File.ReadAllBytes(stored.CopyPath));
        Assert.Equal(PhotoStore.ComputeHash(original), stored.ContentHash);
        Assert.Equal(64, stored.ContentHash.Length);
    }

    [Fact]
    public void Copy_is_named_with_a_random_id_and_the_original_extension()
    {
        var stored = _store.Import(Original("My Photo.PNG", Color.Gold));
        string name = Path.GetFileName(stored.CopyPath);
        Assert.Matches("^[0-9a-f]{32}\\.png$", name);
    }

    [Fact]
    public void Moving_or_deleting_the_original_does_not_affect_the_copy()
    {
        string original = Original("a.jpg", Color.Tomato);
        byte[] bytes = File.ReadAllBytes(original);
        var stored = _store.Import(original);

        File.Delete(original);

        Assert.True(File.Exists(stored.CopyPath));
        Assert.Equal(bytes, File.ReadAllBytes(stored.CopyPath));
    }

    [Fact]
    public void Importing_an_identical_photo_again_reuses_the_existing_copy()
    {
        string a = Original("a.jpg", Color.SeaGreen);
        string sameUnderAnotherName = _temp.Combine("Elsewhere", "renamed.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(sameUnderAnotherName)!);
        File.Copy(a, sameUnderAnotherName);

        var first = _store.Import(a);
        var second = _store.Import(sameUnderAnotherName);

        Assert.False(second.IsNewCopy);
        Assert.Equal(first.CopyPath, second.CopyPath);
        Assert.Single(CopiesOnDisk());
    }

    [Fact]
    public void A_fresh_store_finds_copies_already_in_the_folder()
    {
        var first = _store.Import(Original("a.jpg", Color.Orchid));

        var restarted = new PhotoStore(_store.Folder);
        var again = restarted.Import(Original("a-again.jpg", Color.Orchid));

        Assert.False(again.IsNewCopy);
        Assert.Equal(first.CopyPath, again.CopyPath);
    }

    [Fact]
    public void Registered_copies_are_reused_without_scanning()
    {
        var stored = _store.Import(Original("a.jpg", Color.Teal));
        var photo = PhotoFactory.Create(PhotoType.Street, stored.CopyPath, stored.ContentHash, "x");

        var restarted = new PhotoStore(_store.Folder);
        restarted.RegisterKnownCopies([photo]);
        Assert.False(restarted.Import(Original("b.jpg", Color.Teal)).IsNewCopy);
    }

    [Fact]
    public void One_failing_photo_cancels_the_whole_batch_and_deletes_its_new_copies()
    {
        var earlier = _store.Import(Original("earlier.jpg", Color.Navy));
        string good1 = Original("good1.jpg", Color.Red);
        string reused = Original("earlier-again.jpg", Color.Navy);
        string good2 = Original("good2.png", Color.Green);
        string corrupt = TestImages.WriteCorrupt(_temp.Combine("Originals", "broken.jpg"));

        var ex = Assert.Throws<InvalidPhotoException>(
            () => _store.ImportBatch([good1, reused, good2, corrupt]));

        Assert.Contains("broken.jpg", ex.Message);
        // Only the copy that existed before the batch remains.
        Assert.Equal([earlier.CopyPath], CopiesOnDisk());
        Assert.True(File.Exists(good1));
        Assert.True(File.Exists(corrupt));
    }

    [Fact]
    public void A_missing_source_file_cancels_the_batch()
    {
        string good = Original("good.jpg", Color.Red);
        Assert.Throws<InvalidPhotoException>(
            () => _store.ImportBatch([good, _temp.Combine("Originals", "nope.jpg")]));
        Assert.Empty(CopiesOnDisk());
    }

    [Fact]
    public void Unsupported_type_in_a_batch_is_rejected_before_anything_is_copied()
    {
        string good = Original("good.jpg", Color.Red);
        string gif = _temp.Combine("Originals", "anim.gif");
        File.WriteAllBytes(gif, [1, 2, 3]);

        var ex = Assert.Throws<InvalidPhotoException>(() => _store.ImportBatch([good, gif]));
        Assert.Equal(RuleMessages.UnsupportedImage, ex.Message);
        Assert.Empty(CopiesOnDisk());
    }

    [Fact]
    public void Batch_reports_progress_and_returns_one_result_per_file()
    {
        var files = new[] { Original("1.jpg", Color.Red), Original("2.jpg", Color.Blue), Original("3.png", Color.Lime) };
        var seen = new List<int>();
        var results = _store.ImportBatch(files, new SyncProgress(seen.Add));

        Assert.Equal(3, results.Count);
        Assert.Equal([1, 2, 3], seen);
        Assert.Equal(3, CopiesOnDisk().Length);
    }

    [Fact]
    public void Same_file_twice_in_one_batch_makes_one_copy()
    {
        string a = Original("a.jpg", Color.Red);
        var results = _store.ImportBatch([a, a]);
        Assert.True(results[0].IsNewCopy);
        Assert.False(results[1].IsNewCopy);
        Assert.Single(CopiesOnDisk());
    }

    [Fact]
    public void Dominant_colors_are_worked_out_at_import()
    {
        var stored = _store.Import(TestImages.Write(_temp.Combine("Originals", "red.png"), Color.FromArgb(220, 20, 20)));
        Assert.NotEmpty(stored.DominantColors);
        Assert.All(stored.DominantColors, c => Assert.True(ColorRules.IsHexColor(c)));
        ColorAssert.Near("#DC1414", stored.DominantColors[0]);
    }

    // ---- Deleting copies ----

    [Fact]
    public void Deleting_a_copy_removes_only_the_copy_never_the_original()
    {
        string original = Original("keep-me.jpg", Color.Purple);
        var stored = _store.Import(original);

        _store.DeleteCopy(stored.CopyPath);

        Assert.False(File.Exists(stored.CopyPath));
        Assert.True(File.Exists(original));
    }

    [Fact]
    public void Not_deleting_keeps_the_copy_on_disk()
    {
        var stored = _store.Import(Original("a.jpg", Color.Purple));
        // Answering "No" simply means DeleteCopy is never called.
        Assert.True(File.Exists(stored.CopyPath));
    }

    [Fact]
    public void Deleting_a_path_outside_the_photos_folder_is_refused()
    {
        string original = Original("outside.jpg", Color.Purple);
        Assert.Throws<InvalidOperationException>(() => _store.DeleteCopy(original));
        Assert.Throws<InvalidOperationException>(() => _store.DeleteCopy(Path.Combine(_store.Folder, "..", "Originals", "outside.jpg")));
        Assert.True(File.Exists(original));
    }

    [Fact]
    public void After_deleting_a_copy_the_same_photo_gets_a_fresh_copy()
    {
        string original = Original("a.jpg", Color.Brown);
        var first = _store.Import(original);
        _store.DeleteCopy(first.CopyPath);

        var second = _store.Import(original);
        Assert.True(second.IsNewCopy);
        Assert.True(File.Exists(second.CopyPath));
    }

    private sealed class SyncProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }
}
