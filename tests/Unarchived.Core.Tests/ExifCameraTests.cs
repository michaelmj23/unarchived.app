using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using Unarchived.Core.Imaging;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.Core.Tests;

/// <summary>Writes JPEGs that carry camera settings in their EXIF data, like a camera does.</summary>
internal static class ExifImages
{
    public static string Write(string path, (uint Num, uint Den)? fNumber = null, (uint Num, uint Den)? exposure = null,
        (uint Num, uint Den)? focal = null, ushort? iso = null, Color? color = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var bmp = new Bitmap(64, 48);
        using (var g = Graphics.FromImage(bmp))
            g.Clear(color ?? Color.FromArgb(Random.Shared.Next(256), Random.Shared.Next(256), Random.Shared.Next(256)));
        if (fNumber is { } f) bmp.SetPropertyItem(RationalItem(0x829D, f.Num, f.Den));
        if (exposure is { } e) bmp.SetPropertyItem(RationalItem(0x829A, e.Num, e.Den));
        if (focal is { } l) bmp.SetPropertyItem(RationalItem(0x920A, l.Num, l.Den));
        if (iso is { } i) bmp.SetPropertyItem(Item(0x8827, 3, BitConverter.GetBytes(i)));
        bmp.Save(path, ImageFormat.Jpeg);
        return path;
    }

    private static PropertyItem RationalItem(int id, uint num, uint den) =>
        Item(id, 5, [.. BitConverter.GetBytes(num), .. BitConverter.GetBytes(den)]);

    private static PropertyItem Item(int id, short type, byte[] value)
    {
        // PropertyItem has no public constructor; GDI+ only needs these four fields.
        var item = (PropertyItem)RuntimeHelpers.GetUninitializedObject(typeof(PropertyItem));
        item.Id = id;
        item.Type = type;
        item.Len = value.Length;
        item.Value = value;
        return item;
    }
}

public class ExifReaderTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private CameraSettings Read(string path) => ExifReader.ReadCamera(File.ReadAllBytes(path));

    [Fact]
    public void Reads_aperture_iso_shutter_and_focal_length()
    {
        string path = ExifImages.Write(_temp.Combine("a.jpg"), fNumber: (18, 10), exposure: (1, 60), focal: (35, 1), iso: 800);
        Assert.Equal("f/1.8 | ISO 800 | 1/60s | 35mm", Read(path).Summary());
    }

    [Theory]
    [InlineData(8u, 1u, "f/8")]
    [InlineData(28u, 10u, "f/2.8")]
    [InlineData(56u, 10u, "f/5.6")]
    public void Apertures_are_written_like_a_photographer_would(uint num, uint den, string expected)
    {
        Assert.Equal(expected, Read(ExifImages.Write(_temp.Combine("f.jpg"), fNumber: (num, den))).Aperture);
    }

    [Theory]
    [InlineData(1u, 60u, "1/60s")]
    [InlineData(1u, 4000u, "1/4000s")]
    [InlineData(10u, 600u, "1/60s")]
    [InlineData(2u, 1u, "2s")]
    [InlineData(3u, 10u, "0.3s")]
    [InlineData(15u, 10u, "1.5s")]
    public void Shutter_speeds_read_as_fractions_or_seconds(uint num, uint den, string expected)
    {
        Assert.Equal(expected, Read(ExifImages.Write(_temp.Combine("s.jpg"), exposure: (num, den))).ShutterSpeed);
    }

    [Fact]
    public void Phone_focal_lengths_keep_their_decimal()
    {
        Assert.Equal("4.2mm", Read(ExifImages.Write(_temp.Combine("p.jpg"), focal: (42, 10))).FocalLength);
    }

    [Fact]
    public void A_value_that_breaks_the_rules_is_left_blank_and_the_rest_are_kept()
    {
        string path = ExifImages.Write(_temp.Combine("odd.jpg"), fNumber: (18, 10), iso: 0, focal: (50, 0));
        CameraSettings c = Read(path);
        Assert.Equal("f/1.8", c.Aperture);
        Assert.Null(c.Iso);
        Assert.Equal("", c.FocalLength);
    }

    [Fact]
    public void Photos_without_exif_give_blank_settings()
    {
        Assert.True(Read(TestImages.Write(_temp.Combine("plain.png"), Color.Teal)).IsEmpty);
        Assert.True(Read(TestImages.Write(_temp.Combine("plain.jpg"), Color.Teal)).IsEmpty);
        Assert.True(ExifReader.ReadCamera([1, 2, 3]).IsEmpty);
    }

    [Fact]
    public void Reading_never_changes_the_file()
    {
        string path = ExifImages.Write(_temp.Combine("a.jpg"), fNumber: (18, 10), iso: 800);
        byte[] before = File.ReadAllBytes(path);
        Read(path);
        Assert.Equal(before, File.ReadAllBytes(path));
    }
}

public class ExifImportTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    private string CameraPhoto(string name, ushort iso = 800) =>
        ExifImages.Write(Path.Combine(_f.OriginalsFolder, name), fNumber: (18, 10), exposure: (1, 60), focal: (35, 1), iso: iso);

    [Fact]
    public void Import_fills_camera_settings_from_the_file()
    {
        var photo = _f.Service.ImportPhotos(_f.NewExhibit(), [new PhotoImport(CameraPhoto("cam.jpg"), PhotoType.Street)])[0];
        Assert.Equal("f/1.8 | ISO 800 | 1/60s | 35mm", photo.Camera.Summary());
        Assert.Equal("f/1.8 | ISO 800 | 1/60s | 35mm", _f.Restart().Gallery.Exhibits[0].Photos[0].Camera.Summary());
    }

    [Fact]
    public void Import_of_a_photo_without_exif_leaves_them_blank()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        Assert.True(photo.Camera.IsEmpty);
    }

    [Fact]
    public void Filled_values_can_still_be_typed_over()
    {
        var photo = _f.Service.ImportPhotos(_f.NewExhibit(), [new PhotoImport(CameraPhoto("cam.jpg"), PhotoType.Street)])[0];
        _f.Service.SetPhotoCamera(photo, "f/2", "", "1/125", "50");
        Assert.Equal("f/2 | 1/125s | 50mm", photo.Camera.Summary());
    }

    [Fact]
    public void Replacing_a_photo_fills_only_blank_fields_and_keeps_typed_ones()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        _f.Service.SetPhotoCamera(photo, "f/4", "", "", "");

        _f.Service.ReplacePhotoFile(photo, CameraPhoto("new.jpg", iso: 3200));

        Assert.Equal("f/4", photo.Camera.Aperture);   // typed, kept
        Assert.Equal(3200, photo.Camera.Iso);         // blank, filled
        Assert.Equal("1/60s", photo.Camera.ShutterSpeed);
        Assert.Equal("35mm", photo.Camera.FocalLength);
    }

    [Fact]
    public void Fill_from_photo_adds_only_missing_values_and_reports_how_many()
    {
        var photo = _f.Service.ImportPhotos(_f.NewExhibit(), [new PhotoImport(CameraPhoto("cam.jpg"), PhotoType.Street)])[0];
        _f.Service.SetPhotoCamera(photo, "f/2", "", "", "");

        int filled = _f.Service.FillCameraFromFile(photo);

        Assert.Equal(3, filled);
        Assert.Equal("f/2 | ISO 800 | 1/60s | 35mm", photo.Camera.Summary());
        Assert.Equal(0, _f.Service.FillCameraFromFile(photo));
    }

    [Fact]
    public void Fill_from_photo_finds_nothing_in_a_photo_without_exif()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        Assert.Equal(0, _f.Service.FillCameraFromFile(photo));
        Assert.True(photo.Camera.IsEmpty);
    }

    [Fact]
    public void Fill_from_photo_is_owner_only_and_needs_the_file()
    {
        var photo = _f.Service.ImportPhotos(_f.NewExhibit(), [new PhotoImport(CameraPhoto("cam.jpg"), PhotoType.Street)])[0];
        _f.ToExhibitMode();
        Assert.Equal(RuleMessages.OwnerModeRequired, Assert.Throws<RuleViolationException>(() => _f.Service.FillCameraFromFile(photo)).Message);
        _f.ToOwnerMode();
        _f.MakeMissing(photo);
        Assert.Equal(RuleMessages.PhotoUnavailable, Assert.Throws<RuleViolationException>(() => _f.Service.FillCameraFromFile(photo)).Message);
    }

    [Fact]
    public void Importing_the_same_photo_into_a_second_exhibit_still_reads_its_settings()
    {
        string path = CameraPhoto("shared.jpg");
        _f.Service.ImportPhotos(_f.NewExhibit("A"), [new PhotoImport(path, PhotoType.Street)]);
        var second = _f.Service.ImportPhotos(_f.NewExhibit("B"), [new PhotoImport(path, PhotoType.Street)])[0];
        Assert.Equal("f/1.8 | ISO 800 | 1/60s | 35mm", second.Camera.Summary());
    }
}
