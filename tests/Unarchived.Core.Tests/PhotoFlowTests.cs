using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Tests;

/// <summary>Import, relink, replace, removal and deletion through the gallery service.</summary>
public class PhotoFlowTests : IDisposable
{
    private readonly ServiceFixture _f = new();

    public void Dispose() => _f.Dispose();

    // ---- Import ----

    [Fact]
    public void Import_titles_from_the_file_name_keeps_the_chosen_types_and_saves()
    {
        var exhibit = _f.NewExhibit();
        string a = _f.NewOriginal("neon-crossing.jpg");
        string b = _f.NewOriginal("last train.png");

        var added = _f.Service.ImportPhotos(exhibit, [new PhotoImport(a, PhotoType.Street), new PhotoImport(b, PhotoType.Portrait)]);

        Assert.EndsWith("neon-crossing", added[0].Title);
        Assert.EndsWith("last train", added[1].Title);
        Assert.IsType<StreetPhoto>(added[0]);
        Assert.IsType<PortraitPhoto>(added[1]);
        Assert.All(added, p => Assert.Contains(p, _f.Service.Gallery.Exhibits[0].Photos));
        Assert.All(added, p => Assert.NotEmpty(p.DominantColors));
        Assert.All(added, p => Assert.StartsWith(_f.Paths.PhotosFolder, p.FilePath));

        var reloaded = _f.Restart().Gallery.Exhibits[0].Photos;
        Assert.Equal(added.Select(p => p.Title), reloaded.Select(p => p.Title));
    }

    [Fact]
    public void Empty_import_is_rejected()
    {
        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.ImportPhotos(_f.NewExhibit(), []));
        Assert.Equal(RuleMessages.NoPhotosChosen, ex.Message);
    }

    [Fact]
    public void Empty_path_is_rejected()
    {
        var ex = Assert.Throws<InvalidPhotoException>(
            () => _f.Service.ImportPhotos(_f.NewExhibit(), [new PhotoImport(" ", PhotoType.Street)]));
        Assert.Equal("Choose a photo file first.", ex.Message);
    }

    [Fact]
    public void Gif_and_heic_are_rejected_with_the_jpg_png_message()
    {
        var exhibit = _f.NewExhibit();
        foreach (string ext in new[] { "gif", "heic", "webp", "bmp" })
        {
            string path = Path.Combine(_f.OriginalsFolder, $"x.{ext}");
            Directory.CreateDirectory(_f.OriginalsFolder);
            File.WriteAllBytes(path, [1, 2, 3]);
            var ex = Assert.Throws<InvalidPhotoException>(
                () => _f.Service.ImportPhotos(exhibit, [new PhotoImport(path, PhotoType.Street)]));
            Assert.Equal("Only JPG and PNG photos are supported.", ex.Message);
        }
        Assert.Empty(exhibit.Photos);
    }

    [Fact]
    public void Same_photo_content_twice_in_one_exhibit_is_rejected_even_under_a_different_file_name()
    {
        var exhibit = _f.NewExhibit();
        string original = _f.NewOriginal("a.jpg");
        string renamed = Path.Combine(_f.OriginalsFolder, "renamed-copy.jpg");
        File.Copy(original, renamed);
        _f.Service.ImportPhotos(exhibit, [new PhotoImport(original, PhotoType.Street)]);

        var ex = Assert.Throws<InvalidPhotoException>(
            () => _f.Service.ImportPhotos(exhibit, [new PhotoImport(renamed, PhotoType.Landscape)]));

        Assert.Contains("renamed-copy.jpg", ex.Message);
        Assert.Contains("already in this exhibit", ex.Message);
        Assert.Single(exhibit.Photos);
        Assert.Single(_f.CopiesOnDisk());
    }

    [Fact]
    public void The_same_file_twice_in_one_batch_is_rejected_and_nothing_is_added()
    {
        var exhibit = _f.NewExhibit();
        string a = _f.NewOriginal();
        Assert.Throws<InvalidPhotoException>(() => _f.Service.ImportPhotos(exhibit,
            [new PhotoImport(_f.NewOriginal(), PhotoType.Street), new PhotoImport(a, PhotoType.Street), new PhotoImport(a, PhotoType.Street)]));

        Assert.Empty(exhibit.Photos);
        Assert.Empty(_f.CopiesOnDisk());
    }

    [Fact]
    public void Same_photo_in_two_exhibits_is_allowed_and_reuses_one_copy()
    {
        var a = _f.NewExhibit("A");
        var b = _f.NewExhibit("B");
        string original = _f.NewOriginal();

        var inA = _f.Service.ImportPhotos(a, [new PhotoImport(original, PhotoType.Street)])[0];
        var inB = _f.Service.ImportPhotos(b, [new PhotoImport(original, PhotoType.Landscape)])[0];

        Assert.Equal(inA.FilePath, inB.FilePath);
        Assert.Single(_f.CopiesOnDisk());
    }

    [Fact]
    public void Copy_reuse_works_after_a_restart()
    {
        string original = _f.NewOriginal();
        _f.Service.ImportPhotos(_f.NewExhibit("A"), [new PhotoImport(original, PhotoType.Street)]);

        var s = _f.Restart();
        s.ImportPhotos(s.CreateExhibit("B"), [new PhotoImport(original, PhotoType.Street)]);
        Assert.Single(_f.CopiesOnDisk());
    }

    [Fact]
    public void One_corrupt_file_cancels_the_whole_batch()
    {
        var exhibit = _f.NewExhibit();
        var existing = _f.AddPhoto(exhibit);
        string corrupt = TestImages.WriteCorrupt(Path.Combine(_f.OriginalsFolder, "broken.jpg"));

        Assert.Throws<InvalidPhotoException>(() => _f.Service.ImportPhotos(exhibit,
            [new PhotoImport(_f.NewOriginal(), PhotoType.Street), new PhotoImport(_f.NewOriginal(), PhotoType.Street), new PhotoImport(corrupt, PhotoType.Street)]));

        Assert.Equal([existing], exhibit.Photos);
        Assert.Equal([existing.FilePath], _f.CopiesOnDisk());
        Assert.Single(_f.Restart().Gallery.Exhibits[0].Photos);
    }

    [Fact]
    public void A_duplicate_in_a_batch_does_not_delete_a_reused_copy_from_another_exhibit()
    {
        var a = _f.NewExhibit("A");
        var b = _f.NewExhibit("B");
        string shared = _f.NewOriginal();
        var inA = _f.Service.ImportPhotos(a, [new PhotoImport(shared, PhotoType.Street)])[0];
        _f.Service.ImportPhotos(b, [new PhotoImport(shared, PhotoType.Street)]);

        // Re-importing the shared photo into B fails (duplicate); its copy is used by A and B, so it stays.
        Assert.Throws<InvalidPhotoException>(() => _f.Service.ImportPhotos(b, [new PhotoImport(shared, PhotoType.Street)]));
        Assert.True(File.Exists(inA.FilePath));
    }

    [Fact]
    public void Original_moved_or_deleted_after_import_does_not_affect_the_exhibit()
    {
        var exhibit = _f.NewExhibit();
        string original = _f.NewOriginal();
        var photo = _f.Service.ImportPhotos(exhibit, [new PhotoImport(original, PhotoType.Street)])[0];

        File.Delete(original);

        Assert.False(_f.Service.IsMissing(photo));
        Assert.True(_f.Service.TryGetShowcaseBlocker(exhibit, out _));
    }

    // ---- Relink and replace ----

    [Fact]
    public void Relinking_a_missing_photo_copies_it_back_and_keeps_hearts_and_details()
    {
        var exhibit = _f.NewExhibit();
        string original = _f.NewOriginal();
        var photo = _f.Service.ImportPhotos(exhibit, [new PhotoImport(original, PhotoType.Street)])[0];
        _f.Service.SetPhotoTitle(photo, "Neon crossing");
        _f.Service.SetPhotoCaption(photo, "Shibuya, 11pm");
        _f.Service.AddPhotoTag(photo, "night");
        _f.Service.RotatePhoto(photo);
        _f.Heart(photo, 2);
        string hash = photo.ContentHash;

        _f.MakeMissing(photo);
        Assert.True(_f.Service.IsMissing(photo));

        Assert.True(_f.Service.CheckReplacementMatches(photo, original));
        var cleanup = _f.Service.ReplacePhotoFile(photo, original);

        Assert.False(cleanup.ShouldAsk);
        Assert.False(_f.Service.IsMissing(photo));
        Assert.StartsWith(_f.Paths.PhotosFolder, photo.FilePath);
        Assert.Equal(hash, photo.ContentHash);
        Assert.Equal("Neon crossing", photo.Title);
        Assert.Equal("Shibuya, 11pm", photo.Caption);
        Assert.Equal(["night"], photo.Tags);
        Assert.Equal(90, photo.Rotation);
        Assert.Equal(2, photo.Hearts.Count);

        var reloaded = _f.Restart().Gallery.Exhibits[0].Photos[0];
        Assert.Equal(photo.FilePath, reloaded.FilePath);
        Assert.Equal(2, reloaded.Hearts.Count);
    }

    [Fact]
    public void A_different_file_is_reported_so_the_owner_can_confirm()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        Assert.False(_f.Service.CheckReplacementMatches(photo, _f.NewOriginal()));
    }

    [Fact]
    public void Relink_to_blank_is_rejected()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        Assert.Throws<InvalidPhotoException>(() => _f.Service.CheckReplacementMatches(photo, ""));
        Assert.Throws<InvalidPhotoException>(() => _f.Service.ReplacePhotoFile(photo, "  "));
    }

    [Fact]
    public void Relink_to_a_file_that_is_another_photo_in_the_exhibit_is_rejected()
    {
        var exhibit = _f.NewExhibit();
        var a = _f.AddPhoto(exhibit);
        string bOriginal = _f.NewOriginal();
        _f.Service.ImportPhotos(exhibit, [new PhotoImport(bOriginal, PhotoType.Street)]);
        int copiesBefore = _f.CopiesOnDisk().Length;
        string aPath = a.FilePath;

        Assert.Throws<InvalidPhotoException>(() => _f.Service.CheckReplacementMatches(a, bOriginal));
        Assert.Throws<InvalidPhotoException>(() => _f.Service.ReplacePhotoFile(a, bOriginal));
        Assert.Equal(aPath, a.FilePath);
        Assert.Equal(copiesBefore, _f.CopiesOnDisk().Length);
    }

    [Fact]
    public void Replacing_a_photo_offers_to_delete_the_old_unshared_copy()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        string oldCopy = photo.FilePath;

        var cleanup = _f.Service.ReplacePhotoFile(photo, _f.NewOriginal());

        Assert.Equal([oldCopy], cleanup.CopiesToAskAbout);
        Assert.True(File.Exists(oldCopy)); // still there until the owner says Yes
        _f.Service.DeleteCopies(cleanup.CopiesToAskAbout);
        Assert.False(File.Exists(oldCopy));
    }

    [Fact]
    public void Replacing_recalculates_dominant_colors()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        var before = photo.DominantColors;
        _f.Service.ReplacePhotoFile(photo, _f.NewOriginal());
        Assert.NotEqual(before, photo.DominantColors);
    }

    // ---- Removal prompts ----

    [Fact]
    public void Removing_a_photo_and_answering_no_keeps_the_copy()
    {
        var exhibit = _f.NewExhibit();
        var photo = _f.AddPhoto(exhibit);

        var cleanup = _f.Service.RemovePhoto(exhibit, photo);

        Assert.True(cleanup.ShouldAsk);
        Assert.Empty(exhibit.Photos);
        Assert.True(File.Exists(photo.FilePath));
    }

    [Fact]
    public void Removing_a_photo_and_answering_yes_deletes_only_the_copy()
    {
        var exhibit = _f.NewExhibit();
        string original = _f.NewOriginal();
        var photo = _f.Service.ImportPhotos(exhibit, [new PhotoImport(original, PhotoType.Street)])[0];

        var cleanup = _f.Service.RemovePhoto(exhibit, photo);
        _f.Service.DeleteCopies(cleanup.CopiesToAskAbout);

        Assert.False(File.Exists(photo.FilePath));
        Assert.True(File.Exists(original));
    }

    [Fact]
    public void Removing_a_photo_whose_copy_another_exhibit_uses_does_not_ask()
    {
        var a = _f.NewExhibit("A");
        var b = _f.NewExhibit("B");
        string original = _f.NewOriginal();
        var inA = _f.Service.ImportPhotos(a, [new PhotoImport(original, PhotoType.Street)])[0];
        _f.Service.ImportPhotos(b, [new PhotoImport(original, PhotoType.Street)]);

        var cleanup = _f.Service.RemovePhoto(a, inA);

        Assert.False(cleanup.ShouldAsk);
        Assert.True(File.Exists(inA.FilePath));
    }

    [Fact]
    public void Removing_many_photos_asks_once_for_the_whole_batch()
    {
        var exhibit = _f.NewExhibit();
        var photos = _f.AddPhotos(exhibit, 3);

        var cleanup = _f.Service.RemovePhotos(exhibit, photos);

        Assert.Equal(photos.Select(p => p.FilePath).Order(), cleanup.CopiesToAskAbout.Order());
        Assert.Empty(exhibit.Photos);
    }

    [Fact]
    public void Removing_an_already_missing_photo_does_not_ask()
    {
        var exhibit = _f.NewExhibit();
        var photo = _f.AddPhoto(exhibit);
        _f.MakeMissing(photo);
        Assert.False(_f.Service.RemovePhoto(exhibit, photo).ShouldAsk);
    }

    [Fact]
    public void Delete_copies_never_deletes_a_copy_still_in_use_or_an_original()
    {
        var exhibit = _f.NewExhibit();
        string original = _f.NewOriginal();
        var photo = _f.Service.ImportPhotos(exhibit, [new PhotoImport(original, PhotoType.Street)])[0];

        _f.Service.DeleteCopies([photo.FilePath]);
        Assert.True(File.Exists(photo.FilePath));

        _f.Service.DeleteCopies([original]);
        Assert.True(File.Exists(original));
    }

    [Fact]
    public void Removing_a_photo_not_in_the_exhibit_is_rejected()
    {
        var a = _f.NewExhibit("A");
        var b = _f.NewExhibit("B");
        var inB = _f.AddPhoto(b);
        Assert.Throws<RuleViolationException>(() => _f.Service.RemovePhoto(a, inB));
        Assert.Single(b.Photos);
    }

    // ---- Ordering ----

    [Fact]
    public void Reordering_is_saved()
    {
        var exhibit = _f.NewExhibit();
        var photos = _f.AddPhotos(exhibit, 3);
        _f.Service.MovePhoto(exhibit, 0, 2);

        var reloaded = _f.Restart().Gallery.Exhibits[0].Photos;
        Assert.Equal(new[] { photos[1], photos[2], photos[0] }.Select(p => p.Id), reloaded.Select(p => p.Id));
        Assert.Throws<RuleViolationException>(() => _f.Service.MovePhoto(_f.Service.Gallery.Exhibits[0], 0, 3));
    }

    // ---- Deleting exhibits ----

    [Fact]
    public void Deleting_an_exhibit_removes_it_from_the_save_file_and_leaves_files_on_disk()
    {
        var exhibit = _f.NewExhibit("Doomed");
        string original = _f.NewOriginal();
        var photo = _f.Service.ImportPhotos(exhibit, [new PhotoImport(original, PhotoType.Street)])[0];
        _f.NewExhibit("Survivor");

        var cleanup = _f.Service.DeleteExhibit(exhibit);

        Assert.Equal([photo.FilePath], cleanup.CopiesToAskAbout);
        Assert.True(File.Exists(photo.FilePath));
        Assert.True(File.Exists(original));
        Assert.Equal(["Survivor"], _f.Restart().Gallery.Exhibits.Select(e => e.Name));
    }

    [Fact]
    public void Deleting_an_exhibit_only_offers_copies_no_other_exhibit_uses()
    {
        var a = _f.NewExhibit("A");
        var b = _f.NewExhibit("B");
        string shared = _f.NewOriginal();
        var sharedInA = _f.Service.ImportPhotos(a, [new PhotoImport(shared, PhotoType.Street)])[0];
        _f.Service.ImportPhotos(b, [new PhotoImport(shared, PhotoType.Street)]);
        var onlyInA = _f.AddPhoto(a);

        var cleanup = _f.Service.DeleteExhibit(a);

        Assert.Equal([onlyInA.FilePath], cleanup.CopiesToAskAbout);
        _f.Service.DeleteCopies(cleanup.CopiesToAskAbout);
        Assert.True(File.Exists(sharedInA.FilePath));
        Assert.False(File.Exists(onlyInA.FilePath));
    }

    // ---- Photo details ----

    [Fact]
    public void Photo_details_save_field_by_field_and_bad_values_are_not_saved()
    {
        var photo = _f.AddPhoto(_f.NewExhibit());
        _f.Service.SetPhotoTitle(photo, "Neon crossing");
        _f.Service.SetPhotoCamera(photo, "f/1.8", "800", "1/60s", "35mm");

        Assert.Throws<InvalidPhotoException>(() => _f.Service.SetPhotoTitle(photo, ""));
        var bad = Assert.Throws<InvalidPhotoException>(() => _f.Service.SetPhotoCamera(photo, "1.8", "abc", "", ""));
        Assert.Equal(Fields.Aperture, bad.Field);

        var reloaded = _f.Restart().Gallery.Exhibits[0].Photos[0];
        Assert.Equal("Neon crossing", reloaded.Title);
        Assert.Equal("f/1.8 | ISO 800 | 1/60s | 35mm", reloaded.Camera.Summary());
    }

    [Fact]
    public void Rotation_is_saved_and_the_copy_bytes_never_change()
    {
        string original = _f.NewOriginal();
        var photo = _f.Service.ImportPhotos(_f.NewExhibit(), [new PhotoImport(original, PhotoType.Street)])[0];
        byte[] before = File.ReadAllBytes(photo.FilePath);

        _f.Service.RotatePhoto(photo);
        _f.Service.RotatePhoto(photo);
        _f.Service.RotatePhoto(photo);

        Assert.Equal(270, _f.Restart().Gallery.Exhibits[0].Photos[0].Rotation);
        Assert.Equal(before, File.ReadAllBytes(photo.FilePath));
        Assert.Equal(File.ReadAllBytes(original), File.ReadAllBytes(photo.FilePath));
    }

    [Fact]
    public void Editing_a_photo_that_was_removed_is_rejected()
    {
        var exhibit = _f.NewExhibit();
        var photo = _f.AddPhoto(exhibit);
        _f.Service.RemovePhoto(exhibit, photo);
        var ex = Assert.Throws<RuleViolationException>(() => _f.Service.SetPhotoTitle(photo, "x"));
        Assert.Equal(RuleMessages.PhotoNotInGallery, ex.Message);
    }
}
