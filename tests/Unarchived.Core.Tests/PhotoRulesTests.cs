using Unarchived.Core.Models;
using Unarchived.Core.Rules;

namespace Unarchived.Core.Tests;

public class PhotoRulesTests
{
    // ---- Import titles ----

    [Fact]
    public void Blank_title_falls_back_to_file_name_without_extension()
    {
        Assert.Equal("neon-crossing", PhotoRules.ImportTitle("  ", @"C:\Users\me\Pictures\neon-crossing.jpg"));
    }

    [Fact]
    public void File_name_handles_forward_slashes()
    {
        Assert.Equal("rain", PhotoRules.ImportTitle(null, "/home/me/pics/rain.png"));
        Assert.Equal("rain", PhotoRules.ImportTitle(null, @"C:/mixed\folders/rain.png"));
    }

    [Theory]
    [InlineData(@"C:\Photos\.jpg")]
    [InlineData(@"C:\Photos\   .png")]
    [InlineData("")]
    public void No_usable_name_becomes_untitled_photo(string path)
    {
        Assert.Equal("Untitled photo", PhotoRules.ImportTitle("", path));
    }

    [Fact]
    public void Typed_title_is_used_when_given()
    {
        Assert.Equal("Neon crossing", PhotoRules.ImportTitle("  Neon crossing ", @"C:\x\IMG_001.jpg"));
    }

    [Fact]
    public void Long_file_name_title_is_cut_to_120()
    {
        string longName = new('a', 200);
        string title = PhotoRules.ImportTitle(null, $@"C:\Photos\{longName}.jpg");
        Assert.Equal(120, title.Length);
    }

    [Fact]
    public void Long_edited_title_is_rejected()
    {
        var ex = Assert.Throws<InvalidPhotoException>(() => PhotoRules.ValidateTitle(new string('a', 121)));
        Assert.Equal(Fields.Title, ex.Field);
        Assert.Equal("Abc", PhotoRules.ValidateTitle(" Abc "));
        Assert.Equal(120, PhotoRules.ValidateTitle(new string('a', 120)).Length);
    }

    [Fact]
    public void Blank_edited_title_is_rejected()
    {
        var photo = TestData.Photo();
        Assert.Throws<InvalidPhotoException>(() => photo.Title = "   ");
        Assert.Equal("Photo", photo.Title);
    }

    // ---- File path and type ----

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Empty_path_is_rejected(string? path)
    {
        var ex = Assert.Throws<InvalidPhotoException>(() => PhotoRules.ValidateImportPath(path));
        Assert.Equal("Choose a photo file first.", ex.Message);
    }

    [Theory]
    [InlineData(@"C:\a\b.jpg")]
    [InlineData(@"C:\a\b.JPG")]
    [InlineData(@"C:\a\b.jpeg")]
    [InlineData(@"C:\a\b.png")]
    [InlineData("/a/b.PNG")]
    public void Jpg_jpeg_and_png_are_accepted(string path)
    {
        Assert.Equal(path, PhotoRules.ValidateImportPath(path));
    }

    [Theory]
    [InlineData(@"C:\a\b.gif")]
    [InlineData(@"C:\a\b.heic")]
    [InlineData(@"C:\a\b.webp")]
    [InlineData(@"C:\a\b.bmp")]
    [InlineData(@"C:\a\jpg")]
    [InlineData(@"C:\a.jpg\b")]
    public void Other_file_types_are_rejected(string path)
    {
        var ex = Assert.Throws<InvalidPhotoException>(() => PhotoRules.ValidateImportPath(path));
        Assert.Equal("Only JPG and PNG photos are supported.", ex.Message);
    }

    // ---- Caption and story ----

    [Fact]
    public void Caption_and_story_are_optional_with_limits()
    {
        var photo = TestData.Photo();
        photo.Caption = "";
        photo.Story = "";
        photo.Caption = new string('c', 300);
        photo.Story = new string('s', 2000);
        Assert.Throws<InvalidPhotoException>(() => photo.Caption = new string('c', 301));
        Assert.Throws<InvalidPhotoException>(() => photo.Story = new string('s', 2001));
        Assert.Equal(300, photo.Caption.Length);
    }

    // ---- Rotation ----

    [Theory]
    [InlineData(0)]
    [InlineData(90)]
    [InlineData(180)]
    [InlineData(270)]
    public void Rotation_accepts_quarter_turns(int degrees)
    {
        var photo = TestData.Photo();
        photo.Rotation = degrees;
        Assert.Equal(degrees, photo.Rotation);
    }

    [Theory]
    [InlineData(45)]
    [InlineData(-90)]
    [InlineData(360)]
    [InlineData(1)]
    public void Rotation_rejects_other_values(int degrees)
    {
        var photo = TestData.Photo();
        Assert.Throws<InvalidPhotoException>(() => photo.Rotation = degrees);
        Assert.Equal(0, photo.Rotation);
    }

    [Fact]
    public void Rotate_steps_by_90_and_wraps()
    {
        var photo = TestData.Photo();
        int[] seen = [.. Enumerable.Range(0, 4).Select(_ => { photo.Rotate(); return photo.Rotation; })];
        Assert.Equal([90, 180, 270, 0], seen);
    }

    // ---- Dominant colors ----

    [Fact]
    public void Dominant_colors_hold_up_to_four_hex_values()
    {
        var photo = TestData.Photo();
        photo.DominantColors = ["#2f80d9", "#E8A33D", "#000000", "#FFFFFF"];
        Assert.Equal("#2F80D9", photo.DominantColors[0]);
        Assert.Throws<InvalidPhotoException>(() => photo.DominantColors = ["#1", "#2", "#3", "#4", "#5"]);
        Assert.Throws<InvalidPhotoException>(() => photo.DominantColors = ["blue"]);
    }

    // ---- Types ----

    [Theory]
    [InlineData(PhotoType.Landscape, typeof(LandscapePhoto), "Landscape photo")]
    [InlineData(PhotoType.Portrait, typeof(PortraitPhoto), "Portrait photo")]
    [InlineData(PhotoType.Street, typeof(StreetPhoto), "Street photo")]
    public void Factory_creates_the_matching_subclass(PhotoType type, Type expected, string description)
    {
        var photo = TestData.Photo(type: type);
        Assert.IsType(expected, photo);
        Assert.Equal(type, photo.Type);
        Assert.Equal(description, photo.TypeDescription);
    }

    [Theory]
    [InlineData("LandscapePhoto", PhotoType.Landscape)]
    [InlineData("portrait", PhotoType.Portrait)]
    [InlineData("StreetPhoto", PhotoType.Street)]
    public void Photo_type_names_parse(string name, PhotoType expected)
    {
        Assert.Equal(expected, PhotoFactory.ParseType(name));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("Macro")]
    [InlineData("1")]
    public void Unknown_photo_type_is_rejected(string? name)
    {
        Assert.Throws<InvalidPhotoException>(() => PhotoFactory.ParseType(name));
    }

    [Fact]
    public void Each_type_presents_its_camera_details_in_its_own_order()
    {
        var camera = CameraSettings.Parse("f/1.8", "800", "1/60", "35");
        Photo landscape = TestData.Photo(type: PhotoType.Landscape);
        Photo portrait = TestData.Photo(type: PhotoType.Portrait);
        Photo street = TestData.Photo(type: PhotoType.Street);
        landscape.Camera = portrait.Camera = street.Camera = camera;

        Assert.Equal("f/1.8 | ISO 800 | 1/60s | 35mm", landscape.GetCaptionText());
        Assert.Equal("35mm | f/1.8 | 1/60s | ISO 800", portrait.GetCaptionText());
        Assert.Equal("1/60s | ISO 800 | f/1.8 | 35mm", street.GetCaptionText());
    }
}
