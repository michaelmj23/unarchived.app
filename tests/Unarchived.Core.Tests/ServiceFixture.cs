using System.Drawing;
using Unarchived.Core.Models;
using Unarchived.Core.Services;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Tests;

/// <summary>
/// A real gallery service on a temporary AppData folder, with real files, real DPAPI and a fake clock.
/// The PIN is "1234".
/// </summary>
internal sealed class ServiceFixture : IDisposable
{
    public const string Pin = "1234";

    private static int _colorSeed;
    private readonly TempFolder _temp = new();

    public ServiceFixture(bool setUpPin = true)
    {
        Paths = new AppPaths(_temp.Combine("AppData"));
        Startup = GalleryService.Open(Paths, DpapiProtector.Instance, Clock);
        if (setUpPin)
            Service.SetUpPin(Pin, "First camera?", "Pentax K1000");
    }

    public FakeClock Clock { get; } = new();

    public AppPaths Paths { get; }

    public GalleryStartup Startup { get; private set; }

    public GalleryService Service => Startup.Service;

    public void Dispose() => _temp.Dispose();

    /// <summary>Simulates closing and reopening the app.</summary>
    public GalleryService Restart()
    {
        Startup = GalleryService.Open(Paths, DpapiProtector.Instance, Clock);
        return Service;
    }

    /// <summary>Writes a new, unique image file outside AppData (an "original").</summary>
    public string NewOriginal(string name = "photo.jpg")
    {
        int seed = Interlocked.Increment(ref _colorSeed);
        var color = Color.FromArgb(255, (seed * 53) % 256, (seed * 97) % 256, (seed * 151) % 256);
        return TestImages.Write(_temp.Combine("Originals", $"{seed}-{name}"), color);
    }

    public string OriginalsFolder => _temp.Combine("Originals");

    public Exhibit NewExhibit(string name = "Street at night") => Service.CreateExhibit(name);

    /// <summary>Imports one new unique photo.</summary>
    public Photo AddPhoto(Exhibit exhibit, PhotoType type = PhotoType.Street, string name = "photo.jpg") =>
        Service.ImportPhotos(exhibit, [new PhotoImport(NewOriginal(name), type)])[0];

    public List<Photo> AddPhotos(Exhibit exhibit, int count) =>
        Enumerable.Range(0, count).Select(i => AddPhoto(exhibit, name: $"p{i}.jpg")).ToList();

    /// <summary>Deletes the photo's copy, as if removed in Explorer.</summary>
    public void MakeMissing(Photo photo) => File.Delete(photo.FilePath);

    public string[] CopiesOnDisk() => Directory.GetFiles(Paths.PhotosFolder);

    public void ToExhibitMode() => Service.SwitchToExhibitMode();

    public void ToOwnerMode() => Assert.True(Service.SwitchToOwnerMode(Pin).Succeeded);

    /// <summary>Hearts a photo n times as visitors, waiting out the cooldown each time, then returns to Owner mode.</summary>
    public void Heart(Photo photo, int times)
    {
        bool wasOwner = Service.IsOwnerMode;
        if (wasOwner)
            ToExhibitMode();
        for (int i = 0; i < times; i++)
        {
            Service.AddHeart(photo);
            Clock.Advance(GalleryService.HeartCooldown);
        }
        if (wasOwner)
            ToOwnerMode();
    }
}
