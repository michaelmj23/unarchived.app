using System.Text;
using System.Text.RegularExpressions;
using Unarchived.Core.Models;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Tests;

public class GalleryStoreTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeClock _clock = new();

    public void Dispose() => _temp.Dispose();

    private GalleryStore Store(string? path = null) =>
        new(path ?? _temp.Combine("gallery.dat"), DpapiProtector.Instance, _clock);

    /// <summary>Writes a hand-made gallery JSON, encrypted like the real file.</summary>
    private void WriteRawJson(string json) =>
        File.WriteAllBytes(_temp.Combine("gallery.dat"), DpapiProtector.Instance.Protect(Encoding.UTF8.GetBytes(json)));

    private static Gallery SampleGallery()
    {
        var g = new Gallery();
        g.Settings.DarkMode = false;
        g.Settings.ShowContactDetails = false;
        g.Settings.ShowQrCodeInShowcase = true;
        g.Profile.Name = "Maya Santos";
        g.Profile.Bio = "I shoot city life after dark.";
        g.Profile.Specialties = ["Street", "Portrait", "Night"];
        g.Profile.Email = "maya@email.com";
        g.Profile.SocialLink = "instagram.com/mayasantos";
        g.Profile.Website = "mayasantos.photo";
        g.Profile.MarkSaved();
        g.AddTheme("Mono", "#333333");

        var street = g.CreateExhibit("Street at night");
        g.SetExhibitTheme(street, "Mono");
        street.AmbientBackdrop = false;
        var p = TestData.Photo(title: "Neon crossing", type: PhotoType.Street, hearts: 14, tags: ["street", "night"]);
        p.Caption = "Shibuya, 11pm";
        p.Story = "Waited for the rain to stop.";
        p.Camera = CameraSettings.Parse("f/1.8", "800", "1/60s", "35mm");
        p.DominantColors = ["#2F80D9", "#E8A33D"];
        p.Rotation = 270;
        street.AddPhoto(p);
        street.AddPhoto(TestData.Photo(title: "Last train", type: PhotoType.Portrait));

        g.CreateExhibit("Empty one");
        return g;
    }

    // ---- No file ----

    [Fact]
    public void No_file_gives_an_empty_gallery_and_no_backup()
    {
        var result = Store().Load();
        Assert.True(result.IsFirstLaunch);
        Assert.False(result.WasCorrupt);
        Assert.Empty(result.Gallery.Exhibits);
        Assert.Empty(Directory.GetFiles(_temp.Path));
    }

    [Fact]
    public void Missing_folder_is_created_on_save()
    {
        string path = _temp.Combine("does", "not", "exist", "gallery.dat");
        Store(path).Save(new Gallery());
        Assert.True(File.Exists(path));
    }

    // ---- Round trip ----

    [Fact]
    public void Full_round_trip_keeps_everything()
    {
        var original = SampleGallery();
        Store().Save(original);
        var loaded = Store().Load();

        Assert.False(loaded.IsFirstLaunch);
        Assert.False(loaded.WasCorrupt);
        var g = loaded.Gallery;

        Assert.False(g.Settings.DarkMode);
        Assert.True(g.Settings.ShowProfileCardAtEnd);
        Assert.False(g.Settings.ShowContactDetails);
        Assert.True(g.Settings.ShowQrCodeInShowcase);

        Assert.True(g.Profile.IsSaved);
        Assert.Equal("Maya Santos", g.Profile.Name);
        Assert.Equal("I shoot city life after dark.", g.Profile.Bio);
        Assert.Equal(["Street", "Portrait", "Night"], g.Profile.Specialties);
        Assert.Equal("maya@email.com", g.Profile.Email);
        Assert.Equal("instagram.com/mayasantos", g.Profile.SocialLink);
        Assert.Equal("mayasantos.photo", g.Profile.Website);

        Assert.Equal(["Mono"], g.CustomThemes.Select(t => t.Name));
        Assert.Equal("#333333", g.CustomThemes[0].AccentColor);

        Assert.Equal(["Street at night", "Empty one"], g.Exhibits.Select(e => e.Name));
        var street = g.Exhibits[0];
        Assert.Equal(original.Exhibits[0].Id, street.Id);
        Assert.Equal("Mono", street.ThemeName);
        Assert.False(street.AmbientBackdrop);
        Assert.True(street.ShowCaptions);
        Assert.Equal(["Neon crossing", "Last train"], street.Photos.Select(p => p.Title));

        var p = street.Photos[0];
        var o = original.Exhibits[0].Photos[0];
        Assert.IsType<StreetPhoto>(p);
        Assert.IsType<PortraitPhoto>(street.Photos[1]);
        Assert.Equal(o.Id, p.Id);
        Assert.Equal(o.FilePath, p.FilePath);
        Assert.Equal(o.ContentHash, p.ContentHash);
        Assert.Equal("Shibuya, 11pm", p.Caption);
        Assert.Equal("Waited for the rain to stop.", p.Story);
        Assert.Equal(["street", "night"], p.Tags);
        Assert.Equal("f/1.8 | ISO 800 | 1/60s | 35mm", p.Camera.Summary());
        Assert.Equal(["#2F80D9", "#E8A33D"], p.DominantColors);
        Assert.Equal(14, p.Hearts.Count);
        Assert.Equal(270, p.Rotation);
    }

    [Fact]
    public void Unsaved_profile_stays_unsaved()
    {
        Store().Save(new Gallery());
        var g = Store().Load().Gallery;
        Assert.False(g.Profile.IsSaved);
        Assert.Equal("?", g.Profile.Initials);
    }

    [Fact]
    public void Startup_always_opens_in_owner_mode()
    {
        var g = new Gallery();
        g.Settings.Mode = AppMode.Exhibit;
        Store().Save(g);
        Assert.Equal(AppMode.Owner, Store().Load().Gallery.Settings.Mode);
    }

    [Fact]
    public void Unknown_saved_theme_displays_black_and_its_name_survives_save_and_reload()
    {
        WriteRawJson("""{"exhibits":[{"name":"Old","themeName":"Sepia"}]}""");
        var g = Store().Load().Gallery;
        Assert.Same(ExhibitTheme.Black, g.ResolveTheme(g.Exhibits[0]));

        Store().Save(g);
        var again = Store().Load().Gallery;
        Assert.Equal("Sepia", again.Exhibits[0].ThemeName);
        Assert.Same(ExhibitTheme.Black, again.ResolveTheme(again.Exhibits[0]));
    }

    [Fact]
    public void No_theme_survives_save_and_reload()
    {
        var g = new Gallery();
        g.AddTheme("Mono", "#333333");
        g.SetExhibitTheme(g.CreateExhibit("A"), "Mono");
        g.DeleteTheme("Mono");
        Store().Save(g);

        var loaded = Store().Load().Gallery;
        Assert.Null(loaded.Exhibits[0].ThemeName);
        Assert.Same(ExhibitTheme.Black, loaded.ResolveTheme(loaded.Exhibits[0]));
    }

    // ---- Encryption ----

    [Fact]
    public void Save_file_is_encrypted_on_disk()
    {
        Store().Save(SampleGallery());
        byte[] bytes = File.ReadAllBytes(_temp.Combine("gallery.dat"));
        string asText = Encoding.UTF8.GetString(bytes);

        Assert.DoesNotContain("Street at night", asText);
        Assert.DoesNotContain("Maya", asText);
        Assert.DoesNotContain("exhibits", asText);
        Assert.NotEqual((byte)'{', bytes[0]);
    }

    [Fact]
    public void Save_leaves_no_temp_file_behind()
    {
        Store().Save(SampleGallery());
        Store().Save(SampleGallery());
        Assert.Equal(["gallery.dat"], Directory.GetFiles(_temp.Path).Select(Path.GetFileName));
    }

    // ---- Corrupt files ----

    [Fact]
    public void Garbage_file_is_backed_up_with_a_timestamp_name_and_the_app_starts_empty()
    {
        string path = _temp.Combine("gallery.dat");
        byte[] garbage = Encoding.UTF8.GetBytes("this is not an encrypted gallery");
        File.WriteAllBytes(path, garbage);

        var result = Store().Load();

        Assert.True(result.WasCorrupt);
        Assert.False(result.IsFirstLaunch);
        Assert.Empty(result.Gallery.Exhibits);
        Assert.Matches(new Regex(@"gallery-backup-\d{8}-\d{6}\.dat$"), result.BackupPath!);
        Assert.Equal(garbage, File.ReadAllBytes(result.BackupPath!));
        // The unreadable file itself is not overwritten during load.
        Assert.Equal(garbage, File.ReadAllBytes(path));
    }

    [Fact]
    public void Backup_name_uses_the_local_time_of_the_load()
    {
        File.WriteAllText(_temp.Combine("gallery.dat"), "junk");
        var result = Store().Load();
        string expected = $"gallery-backup-{_clock.UtcNow.ToLocalTime():yyyyMMdd-HHmmss}.dat";
        Assert.Equal(expected, Path.GetFileName(result.BackupPath));
    }

    [Fact]
    public void Saving_after_a_corrupt_load_keeps_the_backup()
    {
        File.WriteAllText(_temp.Combine("gallery.dat"), "junk");
        var result = Store().Load();
        result.Gallery.CreateExhibit("Fresh start");
        Store().Save(result.Gallery);

        Assert.Equal("junk", File.ReadAllText(result.BackupPath!));
        Assert.Equal(["Fresh start"], Store().Load().Gallery.Exhibits.Select(e => e.Name));
    }

    [Fact]
    public void Two_corrupt_loads_in_the_same_second_do_not_overwrite_the_first_backup()
    {
        File.WriteAllText(_temp.Combine("gallery.dat"), "first");
        string first = Store().Load().BackupPath!;
        File.WriteAllText(_temp.Combine("gallery.dat"), "second");
        string second = Store().Load().BackupPath!;

        Assert.NotEqual(first, second);
        Assert.Equal("first", File.ReadAllText(first));
        Assert.Equal("second", File.ReadAllText(second));
    }

    [Theory]
    [InlineData("""{"exhibits":[{"name":"A","photos":[{"type":"MacroPhoto","title":"x","filePath":"C:\\p.jpg","contentHash":"ab"}]}]}""")] // unknown photo type
    [InlineData("""{"exhibits":[{"name":"   "}]}""")] // blank exhibit name
    [InlineData("""{"exhibits":[{"name":"A","photos":[{"type":"Street","title":"x","filePath":"C:\\p.jpg","contentHash":"ab","hearts":-1}]}]}""")] // negative hearts
    [InlineData("""{"exhibits":[{"name":"A"},{"name":"a"}]}""")] // duplicate exhibit names
    [InlineData("""{"exhibits":[{"name":"A","photos":[{"type":"Street","title":"x","filePath":"C:\\p.jpg","contentHash":"ab","rotation":45}]}]}""")] // bad rotation
    [InlineData("""{"customThemes":[{"name":"Urban","accentColor":"#123456"}]}""")] // theme clashes with built-in
    [InlineData("""{"exhibits":[ {"name": "A" """)] // bad JSON
    [InlineData("null")]
    public void Broken_rules_inside_the_file_count_as_corrupt(string json)
    {
        WriteRawJson(json);
        var result = Store().Load();
        Assert.True(result.WasCorrupt);
        Assert.Empty(result.Gallery.Exhibits);
        Assert.True(File.Exists(result.BackupPath));
    }

    [Fact]
    public void Duplicate_photos_in_one_exhibit_are_skipped_on_load()
    {
        string h = TestData.Hash();
        WriteRawJson($$"""
            {"exhibits":[{"name":"A","photos":[
              {"type":"Street","title":"one","filePath":"C:\\a.jpg","contentHash":"{{h}}"},
              {"type":"Landscape","title":"two","filePath":"C:\\b.jpg","contentHash":"{{h}}"},
              {"type":"Portrait","title":"three","filePath":"C:\\c.jpg","contentHash":"{{TestData.Hash()}}"}
            ]}]}
            """);

        var result = Store().Load();
        Assert.False(result.WasCorrupt);
        Assert.Equal(["one", "three"], result.Gallery.Exhibits[0].Photos.Select(p => p.Title));
    }

    [Fact]
    public void Same_photo_in_two_exhibits_loads_in_both()
    {
        string h = TestData.Hash();
        WriteRawJson($$"""
            {"exhibits":[
              {"name":"A","photos":[{"type":"Street","title":"x","filePath":"C:\\a.jpg","contentHash":"{{h}}"}]},
              {"name":"B","photos":[{"type":"Street","title":"x","filePath":"C:\\a.jpg","contentHash":"{{h}}"}]}
            ]}
            """);
        var g = Store().Load().Gallery;
        Assert.Single(g.Exhibits[0].Photos);
        Assert.Single(g.Exhibits[1].Photos);
    }

    [Fact]
    public void Photo_type_names_like_LandscapePhoto_are_accepted()
    {
        WriteRawJson("""{"exhibits":[{"name":"A","photos":[{"type":"LandscapePhoto","title":"x","filePath":"C:\\a.jpg","contentHash":"ab"}]}]}""");
        var g = Store().Load().Gallery;
        Assert.IsType<LandscapePhoto>(g.Exhibits[0].Photos[0]);
    }

    [Fact]
    public void A_file_encrypted_for_another_purpose_cannot_be_read()
    {
        // Plain DPAPI without the app's entropy: decrypting must fail, so it counts as corrupt.
        byte[] other = System.Security.Cryptography.ProtectedData.Protect(
            Encoding.UTF8.GetBytes("{}"), null, System.Security.Cryptography.DataProtectionScope.CurrentUser);
        File.WriteAllBytes(_temp.Combine("gallery.dat"), other);
        Assert.True(Store().Load().WasCorrupt);
    }
}
