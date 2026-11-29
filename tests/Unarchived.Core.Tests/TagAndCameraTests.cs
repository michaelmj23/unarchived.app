using Unarchived.Core.Models;
using Unarchived.Core.Rules;

namespace Unarchived.Core.Tests;

public class TagTests
{
    [Fact]
    public void Tags_are_normalized()
    {
        var tags = TagRules.NormalizeAll(["#Street", "night", "", "  ", "NIGHT", "##Rain", null]);
        Assert.Equal(["street", "night", "rain"], tags);
    }

    [Fact]
    public void Tag_with_space_is_rejected()
    {
        var ex = Assert.Throws<InvalidPhotoException>(() => TagRules.Normalize("golden hour"));
        Assert.Contains("no spaces", ex.Message);
        Assert.Equal(Fields.Tags, ex.Field);
    }

    [Fact]
    public void Tag_longer_than_20_is_rejected()
    {
        Assert.Equal(20, TagRules.Normalize(new string('a', 20))!.Length);
        Assert.Throws<InvalidPhotoException>(() => TagRules.Normalize(new string('a', 21)));
    }

    [Fact]
    public void Photo_add_and_remove_tag()
    {
        var photo = TestData.Photo();
        photo.AddTag("#Street");
        photo.AddTag("street");
        photo.AddTag("night");
        Assert.Equal(["street", "night"], photo.Tags);

        photo.RemoveTag("#STREET");
        Assert.Equal(["night"], photo.Tags);
    }
}

public class CameraSettingsTests
{
    [Fact]
    public void Valid_values_are_accepted_and_tidied()
    {
        var c = CameraSettings.Parse("F/1.8", "800", "1/60", "35");
        Assert.Equal("f/1.8", c.Aperture);
        Assert.Equal(800, c.Iso);
        Assert.Equal("1/60s", c.ShutterSpeed);
        Assert.Equal("35mm", c.FocalLength);
        Assert.Equal("f/1.8 | ISO 800 | 1/60s | 35mm", c.Summary());
    }

    [Theory]
    [InlineData("f/16", "100", "2s", "35mm")]
    [InlineData("f/2", "102400", "0.5s", "24")]
    [InlineData("f/11", "1", "1/8000S", "50MM")]
    public void More_valid_values(string aperture, string iso, string shutter, string focal)
    {
        CameraSettings.Parse(aperture, iso, shutter, focal);
    }

    [Fact]
    public void All_blank_is_allowed()
    {
        var c = CameraSettings.Parse("", " ", null, "");
        Assert.True(c.IsEmpty);
        Assert.Equal("", c.Summary());
    }

    [Theory]
    [InlineData("1.8")]
    [InlineData("f1.8")]
    [InlineData("f/")]
    [InlineData("f/abc")]
    public void Bad_aperture_is_rejected(string aperture)
    {
        var ex = Assert.Throws<InvalidPhotoException>(() => CameraSettings.Parse(aperture, "", "", ""));
        Assert.Equal(Fields.Aperture, ex.Field);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("abc")]
    [InlineData("800a")]
    [InlineData("102401")]
    [InlineData("-100")]
    [InlineData("99999999999")]
    public void Bad_iso_is_rejected(string iso)
    {
        var ex = Assert.Throws<InvalidPhotoException>(() => CameraSettings.Parse("", iso, "", ""));
        Assert.Equal(Fields.Iso, ex.Field);
    }

    [Theory]
    [InlineData("fast")]
    [InlineData("1/")]
    [InlineData("1/60ss")]
    public void Bad_shutter_is_rejected(string shutter)
    {
        var ex = Assert.Throws<InvalidPhotoException>(() => CameraSettings.Parse("", "", shutter, ""));
        Assert.Equal(Fields.Shutter, ex.Field);
    }

    [Theory]
    [InlineData("35 mm")]
    [InlineData("wide")]
    [InlineData("mm")]
    public void Bad_focal_length_is_rejected(string focal)
    {
        var ex = Assert.Throws<InvalidPhotoException>(() => CameraSettings.Parse("", "", "", focal));
        Assert.Equal(Fields.FocalLength, ex.Field);
    }
}

public class FavoriteCounterTests
{
    [Fact]
    public void Hearts_start_at_zero_and_only_go_up()
    {
        var counter = new FavoriteCounter();
        Assert.Equal(0, counter.Count);
        counter.Add();
        counter.Add();
        Assert.Equal(2, counter.Count);
    }

    [Fact]
    public void Negative_hearts_are_rejected()
    {
        Assert.Throws<RuleViolationException>(() => new FavoriteCounter(-1));
        Assert.Equal(7, new FavoriteCounter(7).Count);
    }
}
