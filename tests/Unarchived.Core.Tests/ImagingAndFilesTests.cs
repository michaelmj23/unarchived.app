using System.Drawing;
using Unarchived.Core.Imaging;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Tests;

public class ImagingTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Dominant_colors_find_both_halves_most_common_first()
    {
        using var image = TestImages.TwoTone(Color.FromArgb(200, 30, 30), Color.FromArgb(30, 30, 200), width: 120);
        var colors = new DominantColorExtractor().Extract(image);

        Assert.InRange(colors.Count, 2, 4);
        ColorAssert.ContainsNear("#C81E1E", colors.Take(2));
        ColorAssert.ContainsNear("#1E1EC8", colors.Take(2));
    }

    [Fact]
    public void Dominant_colors_return_at_most_the_requested_count()
    {
        using var image = TestImages.TwoTone(Color.Red, Color.Blue);
        Assert.Single(new DominantColorExtractor().Extract(image, count: 1));
    }

    [Fact]
    public void Average_color_is_a_single_blend()
    {
        using var image = TestImages.TwoTone(Color.FromArgb(0, 0, 0), Color.FromArgb(200, 200, 200), width: 160);
        var colors = new AverageColorExtractor().Extract(image);
        Assert.Single(colors);
        ColorAssert.Near("#646464", colors[0]);
    }

    [Fact]
    public void Loading_does_not_lock_the_file()
    {
        string path = TestImages.Write(_temp.Combine("a.png"), Color.Red);
        using var bitmap = ImageLoader.Load(path);

        File.Delete(path);

        Assert.False(File.Exists(path));
        Assert.Equal(40, bitmap.Width);
    }

    [Fact]
    public void TryLoad_returns_null_for_missing_or_corrupt_files()
    {
        Assert.Null(ImageLoader.TryLoad(_temp.Combine("missing.jpg")));
        Assert.Null(ImageLoader.TryLoad(TestImages.WriteCorrupt(_temp.Combine("bad.jpg"))));
    }

    [Theory]
    [InlineData(0, 40, 30)]
    [InlineData(90, 30, 40)]
    [InlineData(180, 40, 30)]
    [InlineData(270, 30, 40)]
    public void Rotation_turns_the_displayed_image_but_never_the_file(int degrees, int width, int height)
    {
        string path = TestImages.Write(_temp.Combine("r.png"), Color.Red);
        byte[] before = File.ReadAllBytes(path);

        using var source = ImageLoader.Load(path);
        using var rotated = ImageLoader.Rotated(source, degrees);

        Assert.Equal((width, height), (rotated.Width, rotated.Height));
        Assert.Equal(before, File.ReadAllBytes(path));
    }
}

public class FileHelpersTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Atomic_write_replaces_the_file_and_leaves_no_temp_files()
    {
        string path = _temp.Combine("data.bin");
        AtomicFile.WriteAllBytes(path, [1, 2, 3]);
        AtomicFile.WriteAllBytes(path, [4, 5]);

        Assert.Equal([4, 5], File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(_temp.Path));
    }

    [Fact]
    public void App_paths_live_under_the_root_and_folders_are_created()
    {
        var paths = new AppPaths(_temp.Combine("Unarchived"));
        paths.EnsureFolders();

        Assert.Equal(Path.Combine(paths.Root, "gallery.dat"), paths.GalleryFile);
        Assert.Equal(Path.Combine(paths.Root, "pin.dat"), paths.PinFile);
        Assert.True(Directory.Exists(paths.PhotosFolder));
        Assert.True(Directory.Exists(paths.ProfileFolder));
        Assert.True(Directory.Exists(paths.ErrorLogsFolder));
        Assert.EndsWith(Path.Combine("AppData", "Local", "Unarchived"), AppPaths.Default.Root);
    }

    [Fact]
    public void Error_log_writes_to_a_dated_file()
    {
        var clock = new FakeClock();
        var log = new ErrorLog(_temp.Combine("ErrorLogs"), clock);
        string? file = log.Write(new InvalidOperationException("boom"), "Saving gallery");

        Assert.NotNull(file);
        Assert.Matches(@"errors-\d{8}\.log$", file);
        string text = File.ReadAllText(file!);
        Assert.Contains("boom", text);
        Assert.Contains("Saving gallery", text);
    }

    [Fact]
    public void Error_log_never_throws()
    {
        // A folder path that can't be created (a file is in the way).
        string blocker = _temp.Combine("blocker");
        File.WriteAllText(blocker, "x");
        var log = new ErrorLog(Path.Combine(blocker, "ErrorLogs"));
        Assert.Null(log.Write(new Exception("boom")));
    }

    [Fact]
    public void Avatar_is_copied_into_the_profile_folder_and_the_old_one_removed()
    {
        var avatars = new AvatarStore(_temp.Combine("Profile"));
        string original = TestImages.Write(_temp.Combine("me.png"), Color.Pink);

        string first = avatars.Save(original, previousAvatarPath: null);
        string second = avatars.Save(TestImages.Write(_temp.Combine("me2.jpg"), Color.Teal), first);

        Assert.StartsWith(avatars.Folder, second);
        Assert.False(File.Exists(first));
        Assert.True(File.Exists(second));
        Assert.True(File.Exists(original));
    }

    [Fact]
    public void Avatar_must_be_a_readable_jpg_or_png()
    {
        var avatars = new AvatarStore(_temp.Combine("Profile"));
        string gif = _temp.Combine("me.gif");
        File.WriteAllBytes(gif, [1]);
        Assert.Throws<Rules.InvalidPhotoException>(() => avatars.Save(gif, null));
        Assert.Throws<Rules.InvalidPhotoException>(() => avatars.Save(TestImages.WriteCorrupt(_temp.Combine("bad.png")), null));
    }

    [Fact]
    public void Avatar_store_never_deletes_a_previous_path_outside_its_folder()
    {
        var avatars = new AvatarStore(_temp.Combine("Profile"));
        string outside = TestImages.Write(_temp.Combine("outside.png"), Color.Pink);
        avatars.Save(TestImages.Write(_temp.Combine("new.png"), Color.Teal), outside);
        Assert.True(File.Exists(outside));
    }
}
