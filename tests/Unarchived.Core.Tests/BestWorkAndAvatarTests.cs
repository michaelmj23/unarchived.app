using System.Drawing;
using Unarchived.Core.Imaging;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.Core.Tests;

public class BestWorkTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    [Fact]
    public void Best_work_is_the_most_hearted_photos_across_all_exhibits()
    {
        var a = _f.NewExhibit("A");
        var b = _f.NewExhibit("B");
        var pa = _f.AddPhotos(a, 3);
        var pb = _f.AddPhotos(b, 2);
        _f.Heart(pa[0], 2);
        _f.Heart(pa[2], 5);
        _f.Heart(pb[1], 7);

        var best = _f.Service.GetBestWork();

        Assert.Equal([pb[1], pa[2], pa[0]], best.Select(x => x.Photo));
        Assert.Equal([b, a, a], best.Select(x => x.Exhibit));
    }

    [Fact]
    public void Best_work_is_empty_when_nothing_is_hearted()
    {
        _f.AddPhotos(_f.NewExhibit(), 3);
        Assert.Empty(_f.Service.GetBestWork());
    }

    [Fact]
    public void Best_work_shows_at_most_10_and_ties_keep_gallery_order()
    {
        var a = _f.NewExhibit("A");
        var b = _f.NewExhibit("B");
        var pa = _f.AddPhotos(a, 6);
        var pb = _f.AddPhotos(b, 6);
        foreach (var p in pa.Concat(pb))
            _f.Heart(p, 1);

        var best = _f.Service.GetBestWork();

        Assert.Equal(GalleryService.BestWorkCount, best.Count);
        Assert.Equal(pa.Concat(pb).Take(10), best.Select(x => x.Photo));
    }

    [Fact]
    public void Best_work_skips_missing_photos_and_hidden_exhibits_for_visitors()
    {
        var shown = _f.NewExhibit("Shown");
        var hidden = _f.NewExhibit("Hidden");
        var ps = _f.AddPhotos(shown, 2);
        var ph = _f.AddPhotos(hidden, 3);
        _f.Heart(ps[0], 1);
        _f.Heart(ps[1], 9);
        _f.Heart(ph[2], 4);
        _f.MakeMissing(ps[1]);
        _f.MakeMissing(ph[0]);
        _f.MakeMissing(ph[1]);

        // Owner mode: the missing photo can't be shown, but the hidden exhibit's photo can.
        Assert.Equal([ph[2], ps[0]], _f.Service.GetBestWork().Select(x => x.Photo));

        _f.ToExhibitMode();
        Assert.Equal([ps[0]], _f.Service.GetBestWork().Select(x => x.Photo));
    }
}

public class AvatarCropTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    /// <summary>A 400×200 photo: left half red, right half blue.</summary>
    private string TwoTonePhoto()
    {
        string path = Path.Combine(_f.OriginalsFolder, "me.png");
        Directory.CreateDirectory(_f.OriginalsFolder);
        using var bmp = TestImages.TwoTone(Color.Red, Color.Blue, 400, 200);
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return path;
    }

    [Fact]
    public void Cropping_saves_just_that_part_as_a_square_png_and_leaves_the_original_alone()
    {
        string original = TwoTonePhoto();
        byte[] before = File.ReadAllBytes(original);

        // The right half's centre square: 200×200 starting at x=200 → all blue.
        _f.Service.SetAvatarCropped(original, new RectangleF(0.5f, 0f, 0.5f, 1f));

        string? avatar = _f.Service.Gallery.Profile.AvatarPath;
        Assert.NotNull(avatar);
        Assert.StartsWith(_f.Paths.ProfileFolder, avatar);
        Assert.EndsWith(".png", avatar);
        using (var saved = ImageLoader.Load(avatar!))
        {
            Assert.Equal(saved.Width, saved.Height);
            Assert.Equal(200, saved.Width); // smaller than 512, so not enlarged
            Color centre = saved.GetPixel(100, 100);
            Assert.True(centre.B > 200 && centre.R < 40, $"expected blue, got {centre}");
        }
        Assert.Equal(before, File.ReadAllBytes(original));
    }

    [Fact]
    public void Large_crops_are_saved_at_512_pixels()
    {
        string path = Path.Combine(_f.OriginalsFolder, "big.jpg");
        TestImages.Write(path, Color.Green, 2000, 1500);
        _f.Service.SetAvatarCropped(path, new RectangleF(0.1f, 0f, 0.75f, 1f));
        using var saved = ImageLoader.Load(_f.Service.Gallery.Profile.AvatarPath!);
        Assert.Equal(512, saved.Width);
        Assert.Equal(512, saved.Height);
    }

    [Fact]
    public void A_new_crop_replaces_the_previous_avatar_file()
    {
        string original = TwoTonePhoto();
        _f.Service.SetAvatarCropped(original, new RectangleF(0f, 0f, 0.5f, 1f));
        string first = _f.Service.Gallery.Profile.AvatarPath!;
        _f.Service.SetAvatarCropped(original, new RectangleF(0.5f, 0f, 0.5f, 1f));

        Assert.False(File.Exists(first));
        Assert.True(File.Exists(_f.Service.Gallery.Profile.AvatarPath));
        Assert.Equal(_f.Service.Gallery.Profile.AvatarPath, _f.Restart().Gallery.Profile.AvatarPath);
    }

    [Theory]
    [InlineData(0f, 0f, 0f, 1f)]
    [InlineData(-0.2f, 0f, 0.5f, 1f)]
    [InlineData(0.8f, 0f, 0.5f, 1f)]
    [InlineData(0f, 0.5f, 0.5f, 0.8f)]
    public void Regions_outside_the_photo_are_rejected(float x, float y, float w, float h)
    {
        var ex = Assert.Throws<RuleViolationException>(
            () => _f.Service.SetAvatarCropped(TwoTonePhoto(), new RectangleF(x, y, w, h)));
        Assert.Equal(RuleMessages.CropRegionInvalid, ex.Message);
        Assert.Null(_f.Service.Gallery.Profile.AvatarPath);
    }

    [Fact]
    public void Only_jpg_and_png_and_only_in_owner_mode()
    {
        string gif = Path.Combine(_f.OriginalsFolder, "me.gif");
        Directory.CreateDirectory(_f.OriginalsFolder);
        File.WriteAllBytes(gif, [1, 2, 3]);
        Assert.Throws<InvalidPhotoException>(() => _f.Service.SetAvatarCropped(gif, new RectangleF(0, 0, 1, 1)));

        string photo = TwoTonePhoto();
        _f.ToExhibitMode();
        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.SetAvatarCropped(photo, new RectangleF(0, 0, 0.5f, 1)));
        Assert.Equal(RuleMessages.OwnerModeRequired, ex.Message);
    }
}
