using Unarchived.Core.Abstractions;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Security;
using Unarchived.Core.Storage;

namespace Unarchived.Core.Services;

/// <summary>The service plus what happened while loading, for the startup screens.</summary>
public sealed record GalleryStartup(GalleryService Service, GalleryLoadResult Load);

/// <summary>
/// The single entry point for every change (checklist section 2). Screens read the gallery through
/// this service and change it only through these methods. Each method enforces the mode rules
/// (checklist 3.3), applies the change, and saves immediately (autosave). Queries are already
/// filtered for the current mode, so screens never repeat the visibility rules.
/// </summary>
public sealed class GalleryService
{
    /// <summary>The pause after each heart before the next one is accepted.</summary>
    public static readonly TimeSpan HeartCooldown = TimeSpan.FromSeconds(3);

    /// <summary>How many photos Most loved shows.</summary>
    public const int MostLovedCount = 5;

    /// <summary>How many photos the Profile's Best work section shows.</summary>
    public const int BestWorkCount = 10;

    private readonly GalleryStore _store;
    private readonly PhotoStore _photos;
    private readonly AvatarStore _avatars;
    private readonly PinService _pins;
    private readonly IClock _clock;
    private readonly IFileProbe _probe;
    private DateTimeOffset? _lastHeartAt;

    public GalleryService(
        Gallery gallery,
        GalleryStore store,
        PhotoStore photos,
        AvatarStore avatars,
        PinService pins,
        IClock? clock = null,
        IFileProbe? probe = null)
    {
        Gallery = gallery ?? throw new ArgumentNullException(nameof(gallery));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _photos = photos ?? throw new ArgumentNullException(nameof(photos));
        _avatars = avatars ?? throw new ArgumentNullException(nameof(avatars));
        _pins = pins ?? throw new ArgumentNullException(nameof(pins));
        _clock = clock ?? SystemClock.Instance;
        _probe = probe ?? DiskFileProbe.Instance;
        _photos.RegisterKnownCopies(Gallery.Exhibits.SelectMany(e => e.Photos));
    }

    /// <summary>
    /// Opens the app's data in <paramref name="paths"/>: creates missing folders, loads the gallery
    /// (backing up an unreadable file), and reads the PIN file. Always starts in Owner mode.
    /// </summary>
    public static GalleryStartup Open(AppPaths paths, IDataProtector? protector = null, IClock? clock = null, IFileProbe? probe = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        paths.EnsureFolders();
        protector ??= DpapiProtector.Instance;
        clock ??= SystemClock.Instance;

        var store = new GalleryStore(paths.GalleryFile, protector, clock);
        GalleryLoadResult load = store.Load();
        var service = new GalleryService(
            load.Gallery,
            store,
            new PhotoStore(paths.PhotosFolder),
            new AvatarStore(paths.ProfileFolder),
            new PinService(paths.PinFile, protector, clock),
            clock,
            probe);
        return new GalleryStartup(service, load);
    }

    /// <summary>Read-only view of the gallery. Change it only through this service.</summary>
    public Gallery Gallery { get; }

    public AppMode Mode => Gallery.Settings.Mode;

    public bool IsOwnerMode => Mode == AppMode.Owner;

    /// <summary>Raised after every change has been saved.</summary>
    public event EventHandler? Changed;

    /// <summary>Raised when the mode switches.</summary>
    public event EventHandler? ModeChanged;

    // =========================================================================================
    // Modes and PIN
    // =========================================================================================

    /// <summary>False on first launch (or when pin.dat was lost): the PIN must be set up.</summary>
    public bool IsPinSetUp => _pins.IsSetUp;

    public string? SecurityQuestion => _pins.SecurityQuestion;

    public TimeSpan? PinLockRemaining => _pins.PinLockRemaining;

    public TimeSpan? ForgotPinLockRemaining => _pins.AnswerLockRemaining;

    /// <summary>Sets the PIN on first launch. Refused once a PIN exists (use <see cref="ChangePin"/>).</summary>
    public void SetUpPin(string? pin, string? question, string? answer)
    {
        if (_pins.IsSetUp)
            throw new InvalidOperationException("A PIN is already set. Change it from the Profile page.");
        _pins.SetUp(pin, question, answer);
    }

    /// <summary>Switches to the view-only visitor mode. No PIN needed, but one must exist to switch back.</summary>
    public void SwitchToExhibitMode()
    {
        if (!_pins.IsSetUp)
            throw new RuleViolationException(RuleMessages.PinNotSetUp);
        SetMode(AppMode.Exhibit);
    }

    /// <summary>Switches back to Owner mode. Requires the PIN; three wrong tries lock it for 60 seconds.</summary>
    public PinCheckResult SwitchToOwnerMode(string? pin)
    {
        if (IsOwnerMode)
            return new PinCheckResult(PinOutcome.Success, "");
        var result = _pins.VerifyPin(pin);
        if (result.Succeeded)
            SetMode(AppMode.Owner);
        return result;
    }

    /// <summary>Forgot PIN: a correct answer reveals the PIN. Nothing is reset.</summary>
    public PinCheckResult AnswerSecurityQuestion(string? answer) => _pins.AnswerSecurityQuestion(answer);

    /// <summary>Profile → Security: change the PIN. Owner mode only, and the current PIN is checked.</summary>
    public PinCheckResult ChangePin(string? currentPin, string? newPin)
    {
        EnsureOwner();
        return _pins.ChangePin(currentPin, newPin);
    }

    /// <summary>Profile → Security: change the question and answer. Owner mode only, and the current PIN is checked.</summary>
    public PinCheckResult ChangeSecurityQuestion(string? currentPin, string? question, string? answer)
    {
        EnsureOwner();
        return _pins.ChangeSecurityQuestion(currentPin, question, answer);
    }

    private void SetMode(AppMode mode)
    {
        if (Gallery.Settings.Mode == mode)
            return;
        Gallery.Settings.Mode = mode;
        ModeChanged?.Invoke(this, EventArgs.Empty);
    }

    // =========================================================================================
    // Settings (allowed in both modes)
    // =========================================================================================

    public void SetDarkMode(bool on) => Change(() => Gallery.Settings.DarkMode = on);

    public void SetShowProfileCardAtEnd(bool on) => Change(() => Gallery.Settings.ShowProfileCardAtEnd = on);

    public void SetShowContactDetails(bool on) => Change(() => Gallery.Settings.ShowContactDetails = on);

    public void SetShowQrCodeInShowcase(bool on) => Change(() => Gallery.Settings.ShowQrCodeInShowcase = on);

    /// <summary>Cosmetic, so allowed in both modes. Must be one of <see cref="AppSettings.UiScales"/>.</summary>
    public void SetUiScale(int percent)
    {
        if (!AppSettings.UiScales.Contains(percent))
            throw new RuleViolationException(RuleMessages.UiScaleInvalid);
        Change(() => Gallery.Settings.UiScalePercent = percent);
    }

    /// <summary>A showcase display setting, so allowed in both modes (the screen offers it to the owner).</summary>
    public void SetAttractLoopEnabled(bool on) => Change(() => Gallery.Settings.AttractLoopEnabled = on);

    /// <summary>Cosmetic, so allowed in both modes.</summary>
    public void SetAnimationsEnabled(bool on) => Change(() => Gallery.Settings.AnimationsEnabled = on);

    // =========================================================================================
    // Exhibits and themes (Owner mode only)
    // =========================================================================================

    public Exhibit CreateExhibit(string? name) => OwnerChange(() => Gallery.CreateExhibit(name));

    public void RenameExhibit(Exhibit exhibit, string? newName) => OwnerChange(() => Gallery.RenameExhibit(exhibit, newName));

    /// <summary>
    /// Deletes the exhibit and its photo entries (and their hearts). Original files are never touched.
    /// Returns the copies no other exhibit uses, for the "Also delete its photo copies?" question.
    /// </summary>
    public CopyCleanup DeleteExhibit(Exhibit exhibit)
    {
        var paths = exhibit.Photos.Select(p => p.FilePath).ToList();
        OwnerChange(() => Gallery.DeleteExhibit(exhibit));
        return CopiesNoLongerUsed(paths);
    }

    public void SetExhibitTheme(Exhibit exhibit, string? themeName) =>
        OwnerChange(() => Gallery.SetExhibitTheme(exhibit, themeName));

    public ExhibitTheme AddTheme(string? name, string? accentColor) =>
        OwnerChange(() => Gallery.AddTheme(name, accentColor));

    /// <summary>Deletes a custom theme. Exhibits that used it get "No theme" and display as Black.</summary>
    public void DeleteTheme(string? name) => OwnerChange(() => Gallery.DeleteTheme(name));

    public void SetShowCaptions(Exhibit exhibit, bool on) => OwnerChange(() => Owned(exhibit).ShowCaptions = on);

    public void SetAmbientBackdrop(Exhibit exhibit, bool on) => OwnerChange(() => Owned(exhibit).AmbientBackdrop = on);

    public void SetVisitorFavorites(Exhibit exhibit, bool on) => OwnerChange(() => Owned(exhibit).VisitorFavorites = on);

    /// <summary>The theme to display: the saved one, or Black when it no longer exists.</summary>
    public ExhibitTheme ResolveTheme(Exhibit exhibit) => Gallery.ResolveTheme(exhibit);

    // =========================================================================================
    // Photos in an exhibit (Owner mode only)
    // =========================================================================================

    /// <summary>
    /// Imports photos into an exhibit, each with the type the owner picked. Each file is copied into
    /// the Photos folder (or an identical copy is reused) and titled from its file name. All or
    /// nothing: if any file fails, or any photo is already in this exhibit, nothing is added and
    /// the copies this batch made are deleted.
    /// </summary>
    public IReadOnlyList<Photo> ImportPhotos(Exhibit exhibit, IReadOnlyList<PhotoImport> imports, IProgress<int>? progress = null)
    {
        EnsureOwner();
        Owned(exhibit);
        if (imports is null || imports.Count == 0)
            throw new RuleViolationException(RuleMessages.NoPhotosChosen, Fields.FilePath);
        foreach (var import in imports)
        {
            if (!Enum.IsDefined(import.Type))
                throw new InvalidPhotoException(RuleMessages.PhotoTypeRequired, Fields.PhotoType);
        }

        IReadOnlyList<StoredPhoto> stored = _photos.ImportBatch(imports.Select(i => i.SourcePath).ToList(), progress);
        try
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var created = new List<Photo>();
            for (int i = 0; i < stored.Count; i++)
            {
                StoredPhoto s = stored[i];
                if (exhibit.ContainsContent(s.ContentHash) || !seen.Add(s.ContentHash))
                {
                    throw new InvalidPhotoException(
                        $"'{PhotoRules.GetFileName(s.SourcePath)}' is already in this exhibit. Nothing from this batch was added.",
                        Fields.FilePath);
                }

                var photo = PhotoFactory.Create(imports[i].Type, s.CopyPath, s.ContentHash, PhotoRules.ImportTitle(null, s.SourcePath));
                photo.DominantColors = s.DominantColors;
                photo.Camera = s.Camera; // from the file's EXIF data, if it has any
                created.Add(photo);
            }

            foreach (Photo photo in created)
                exhibit.AddPhoto(photo);
            Save();
            return created;
        }
        catch
        {
            DeleteUnusedCopies(stored.Where(s => s.IsNewCopy).Select(s => s.CopyPath));
            throw;
        }
    }

    /// <summary>
    /// Removes photos from this exhibit only. Returns the copies nothing else uses, for one
    /// "Also delete the copied photo from this computer?" question (default No).
    /// </summary>
    public CopyCleanup RemovePhotos(Exhibit exhibit, IReadOnlyCollection<Photo> photos)
    {
        EnsureOwner();
        Owned(exhibit);
        if (photos.Any(p => !exhibit.Photos.Contains(p)))
            throw new RuleViolationException(RuleMessages.PhotoNotInExhibit);

        var paths = photos.Select(p => p.FilePath).ToList();
        foreach (Photo p in photos.ToList())
            exhibit.RemovePhoto(p);
        Save();
        return CopiesNoLongerUsed(paths);
    }

    public CopyCleanup RemovePhoto(Exhibit exhibit, Photo photo) => RemovePhotos(exhibit, [photo]);

    /// <summary>Moves a photo within its exhibit. Both positions must exist.</summary>
    public void MovePhoto(Exhibit exhibit, int from, int to) => OwnerChange(() => Owned(exhibit).MovePhoto(from, to));

    /// <summary>
    /// Deletes copies after the owner answered Yes. Only copies inside the Photos folder that no
    /// photo in the gallery uses are deleted; original files are never touched.
    /// </summary>
    public void DeleteCopies(IEnumerable<string> copyPaths)
    {
        EnsureOwner();
        DeleteUnusedCopies(copyPaths);
    }

    /// <summary>
    /// Checks a file chosen to relink or replace a photo before anything is copied. Throws when the
    /// path is blank, not a JPG/PNG, missing, or matches another photo in the same exhibit.
    /// Returns true when it has the same content as the photo it replaces; when false, ask the
    /// owner to confirm before calling <see cref="ReplacePhotoFile"/>.
    /// </summary>
    public bool CheckReplacementMatches(Photo photo, string? newPath)
    {
        EnsureOwner();
        Exhibit exhibit = ExhibitOf(photo);
        string path = PhotoRules.ValidateImportPath(newPath);
        if (!File.Exists(path))
            throw new InvalidPhotoException($"'{PhotoRules.GetFileName(path)}' wasn't found.", Fields.FilePath);

        string hash = PhotoStore.ComputeHash(path);
        if (exhibit.ContainsContent(hash, except: photo))
            throw new InvalidPhotoException(RuleMessages.DuplicatePhotoInExhibit, Fields.FilePath);
        return string.Equals(hash, photo.ContentHash, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Relink (file not found) or Replace photo: copies the new file into Photos and points the photo
    /// at it. Title, tags, camera settings, rotation and hearts are kept; dominant colors are
    /// recalculated. Returns the old copy if nothing else uses it, for the removal question.
    /// </summary>
    public CopyCleanup ReplacePhotoFile(Photo photo, string? newPath)
    {
        EnsureOwner();
        Exhibit exhibit = ExhibitOf(photo);
        string path = PhotoRules.ValidateImportPath(newPath);
        string oldPath = photo.FilePath;

        StoredPhoto stored = _photos.Import(path);
        try
        {
            exhibit.ReplacePhotoFile(photo, stored.CopyPath, stored.ContentHash);
            photo.DominantColors = stored.DominantColors;
            photo.Camera = photo.Camera.FillBlanksFrom(stored.Camera); // never overwrites typed values
            Save();
        }
        catch
        {
            if (stored.IsNewCopy)
                DeleteUnusedCopies([stored.CopyPath]);
            throw;
        }
        return CopiesNoLongerUsed([oldPath]);
    }

    // ---- Photo details (each field saves on its own, so a bad field never blocks the others) ----

    public void SetPhotoTitle(Photo photo, string? title) => EditPhoto(photo, p => p.Title = title!);

    public void SetPhotoCaption(Photo photo, string? caption) => EditPhoto(photo, p => p.Caption = caption!);

    public void SetPhotoStory(Photo photo, string? story) => EditPhoto(photo, p => p.Story = story!);

    /// <summary>Validates all four fields; nothing is saved if any is invalid.</summary>
    public void SetPhotoCamera(Photo photo, string? aperture, string? iso, string? shutter, string? focalLength) =>
        EditPhoto(photo, p => p.Camera = CameraSettings.Parse(aperture, iso, shutter, focalLength));

    public void SetPhotoTags(Photo photo, IEnumerable<string?> tags) => EditPhoto(photo, p => p.SetTags(tags));

    public void AddPhotoTag(Photo photo, string? tag) => EditPhoto(photo, p => p.AddTag(tag));

    public void RemovePhotoTag(Photo photo, string? tag) => EditPhoto(photo, p => p.RemoveTag(tag));

    /// <summary>
    /// Photo details → "Fill from photo": reads the camera settings from the photo's EXIF data and
    /// fills only the fields that are still blank. Returns how many fields were filled (0 when the
    /// file has nothing new to add).
    /// </summary>
    public int FillCameraFromFile(Photo photo)
    {
        EnsureOwner();
        ExhibitOf(photo);
        if (IsMissing(photo))
            throw new RuleViolationException(RuleMessages.PhotoUnavailable);

        CameraSettings fromFile = Imaging.ExifReader.ReadCamera(File.ReadAllBytes(photo.FilePath));
        CameraSettings merged = photo.Camera.FillBlanksFrom(fromFile);
        int filled = merged.FilledCount - photo.Camera.FilledCount;
        if (filled > 0)
        {
            photo.Camera = merged;
            Save();
        }
        return filled;
    }

    /// <summary>Turns the photo 90 degrees clockwise. Saved with the photo; the file never changes.</summary>
    public void RotatePhoto(Photo photo) => EditPhoto(photo, p => p.Rotate());

    private void EditPhoto(Photo photo, Action<Photo> edit)
    {
        EnsureOwner();
        ExhibitOf(photo);
        edit(photo);
        Save();
    }

    // =========================================================================================
    // Profile (Owner mode only)
    // =========================================================================================

    /// <summary>Saving a valid name also marks the profile as saved, so Home stops showing placeholders.</summary>
    public void SetProfileName(string? name) => OwnerChange(() =>
    {
        Gallery.Profile.Name = name!;
        Gallery.Profile.MarkSaved();
    });

    public void SetProfileBio(string? bio) => OwnerChange(() => Gallery.Profile.Bio = bio!);

    public void SetProfileSpecialties(IEnumerable<string?> specialties) =>
        OwnerChange(() => Gallery.Profile.Specialties = specialties.ToList()!);

    public void SetProfileEmail(string? email) => OwnerChange(() => Gallery.Profile.Email = email!);

    public void SetProfileSocialLink(string? link) => OwnerChange(() => Gallery.Profile.SocialLink = link!);

    public void SetProfileWebsite(string? website) => OwnerChange(() => Gallery.Profile.Website = website!);

    /// <summary>Copies a JPG or PNG into the Profile folder and uses it as the avatar.</summary>
    public void SetAvatar(string? sourcePath) => OwnerChange(() =>
        Gallery.Profile.AvatarPath = _avatars.Save(sourcePath!, Gallery.Profile.AvatarPath));

    public void ClearAvatar() => OwnerChange(() => Gallery.Profile.AvatarPath = null);

    /// <summary>
    /// Uses just part of a photo as the avatar (Edit profile → Change photo → crop). The region is
    /// in fractions of the photo's width and height. The original file is never changed.
    /// </summary>
    public void SetAvatarCropped(string? sourcePath, System.Drawing.RectangleF region) => OwnerChange(() =>
        Gallery.Profile.AvatarPath = _avatars.SaveCropped(sourcePath!, region, Gallery.Profile.AvatarPath));

    /// <summary>The Profile page's Done button: the name must be filled in.</summary>
    public void CompleteProfile() => OwnerChange(() => Gallery.Profile.MarkSaved());

    // =========================================================================================
    // Hearts (Exhibit mode only)
    // =========================================================================================

    /// <summary>Time left before another heart is accepted, or null when hearting is ready.</summary>
    public TimeSpan? HeartCooldownRemaining
    {
        get
        {
            if (_lastHeartAt is not DateTimeOffset last)
                return null;
            TimeSpan left = last + HeartCooldown - _clock.UtcNow;
            return left > TimeSpan.Zero ? left : null;
        }
    }

    /// <summary>
    /// A visitor hearts a photo. Exhibit mode only, only when the exhibit has Visitor favorites on,
    /// and only for a photo visitors can see. After each heart there is a 3-second cooldown.
    /// Hearts are all-time totals and are saved immediately.
    /// </summary>
    public HeartResult AddHeart(Photo photo)
    {
        if (IsOwnerMode)
            throw new RuleViolationException(RuleMessages.HeartsExhibitModeOnly);

        Exhibit exhibit = ExhibitOf(photo);
        if (IsHidden(exhibit) || IsMissing(photo))
            throw new RuleViolationException(RuleMessages.PhotoUnavailable);
        if (!exhibit.VisitorFavorites)
            throw new RuleViolationException(RuleMessages.HeartsTurnedOff);
        if (HeartCooldownRemaining is not null)
            throw new RuleViolationException(RuleMessages.HeartCooldown);

        photo.Hearts.Add();
        _lastHeartAt = _clock.UtcNow;
        Save();
        return new HeartResult(photo.Hearts.Count, HeartCooldown);
    }

    // =========================================================================================
    // Queries, filtered for the current mode
    // =========================================================================================

    /// <summary>True when the photo's copy is gone ("File not found").</summary>
    public bool IsMissing(Photo photo) => !_probe.Exists(photo.FilePath);

    /// <summary>The small saved previews of the photo copies.</summary>
    public ThumbnailStore Thumbnails => _photos.Thumbnails;

    /// <summary>The copy path of every photo in the gallery (some copies are shared by several photos).</summary>
    public IReadOnlyList<string> PhotoCopyPaths() => Gallery.Exhibits
        .SelectMany(e => e.Photos)
        .Select(p => p.FilePath)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>True in Exhibit mode when more than half the exhibit's photos are missing. Owner mode never hides.</summary>
    public bool IsHidden(Exhibit exhibit) => !IsOwnerMode && exhibit.IsHiddenFromVisitors(_probe);

    /// <summary>Owner mode: every exhibit. Exhibit mode: hidden exhibits are left out.</summary>
    public IReadOnlyList<Exhibit> VisibleExhibits =>
        Gallery.Exhibits.Where(e => !IsHidden(e)).ToList();

    /// <summary>Owner mode: every photo (missing ones marked by <see cref="IsMissing"/>). Exhibit mode: only photos whose file exists.</summary>
    public IReadOnlyList<Photo> VisiblePhotos(Exhibit exhibit) =>
        IsOwnerMode ? exhibit.Photos.ToList() : exhibit.GetShowablePhotos(_probe);

    /// <summary>Counts, tags and cover for an exhibit card.</summary>
    public ExhibitSummary Summarize(Exhibit exhibit)
    {
        var visible = VisiblePhotos(exhibit);
        var showable = exhibit.GetShowablePhotos(_probe);
        bool canShowcase = TryGetShowcaseBlocker(exhibit, out string? reason);
        return new ExhibitSummary(
            exhibit,
            visible.Count,
            PhotoStats.TotalHearts(visible),
            PhotoStats.TopTags(visible),
            showable.FirstOrDefault(),
            exhibit.Photos.Count - showable.Count,
            canShowcase,
            reason);
    }

    /// <summary>
    /// The Profile stat tiles and Home header counts. Owner mode counts everything, including
    /// missing photos and their hearts. Exhibit mode counts only visible exhibits and showable photos.
    /// </summary>
    public GalleryStats GetStats()
    {
        var exhibits = VisibleExhibits;
        var photos = exhibits.SelectMany(VisiblePhotos).ToList();
        return new GalleryStats(exhibits.Count, photos.Count, PhotoStats.TotalHearts(photos));
    }

    /// <summary>Home search: matches exhibit names, or tags on the exhibit's visible photos. Blank shows all.</summary>
    public IReadOnlyList<Exhibit> SearchExhibits(string? query)
    {
        string q = (query ?? "").Trim();
        if (q.Length == 0)
            return VisibleExhibits;

        string tagQuery = q.TrimStart('#').Trim().ToLowerInvariant();
        return VisibleExhibits
            .Where(e => e.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (tagQuery.Length > 0 && VisiblePhotos(e).SelectMany(p => p.Tags).Any(t => t.Contains(tagQuery, StringComparison.Ordinal))))
            .ToList();
    }

    /// <summary>True when Start showcase is allowed; otherwise <paramref name="reason"/> is the tooltip text.</summary>
    public bool TryGetShowcaseBlocker(Exhibit exhibit, out string? reason)
    {
        if (IsHidden(exhibit))
        {
            reason = RuleMessages.ExhibitUnavailable;
            return false;
        }
        if (exhibit.GetShowablePhotos(_probe).Count == 0)
        {
            reason = RuleMessages.NoShowablePhotos;
            return false;
        }
        reason = null;
        return true;
    }

    /// <summary>Starts a showcase over the exhibit's showable photos (missing ones are always skipped).</summary>
    public SlideshowPlayer<Photo> StartShowcase(Exhibit exhibit)
    {
        Owned(exhibit);
        if (!TryGetShowcaseBlocker(exhibit, out string? reason))
            throw new RuleViolationException(reason!);
        return new SlideshowPlayer<Photo>(exhibit.GetShowablePhotos(_probe));
    }

    /// <summary>
    /// "Showcase everything": every showable photo of every exhibit visitors can see, exhibit by
    /// exhibit in gallery order. Hidden exhibits (Exhibit mode) and missing photos are skipped.
    /// </summary>
    public SlideshowPlayer<Photo> StartShowcaseAll()
    {
        var photos = VisibleExhibits.SelectMany(e => e.GetShowablePhotos(_probe)).ToList();
        if (photos.Count == 0)
            throw new RuleViolationException(RuleMessages.NothingToShowcase);
        return new SlideshowPlayer<Photo>(photos);
    }

    /// <summary>True when "Showcase everything" has at least one photo to show.</summary>
    public bool CanShowcaseAll => VisibleExhibits.Any(e => e.GetShowablePhotos(_probe).Count > 0);

    /// <summary>
    /// Most loved for "Showcase everything": the top 5 by hearts across every exhibit visitors can
    /// see. Same rules as <see cref="GetMostLoved"/>: no zero-heart or missing photos; ties keep
    /// gallery order.
    /// </summary>
    public MostLovedResult GetMostLovedAll()
    {
        var showable = VisibleExhibits.SelectMany(e => e.GetShowablePhotos(_probe)).ToList();
        var top = showable
            .Where(p => p.Hearts.Count > 0)
            .OrderByDescending(p => p.Hearts.Count)
            .Take(MostLovedCount)
            .ToList();
        return new MostLovedResult(top, PhotoStats.TotalHearts(showable), "all exhibits");
    }

    /// <summary>
    /// Most loved: the top 5 showable photos by hearts, highest first. Zero-heart photos are left
    /// out; ties keep the exhibit order. Missing photos are always skipped.
    /// </summary>
    public MostLovedResult GetMostLoved(Exhibit exhibit)
    {
        Owned(exhibit);
        if (IsHidden(exhibit))
            throw new RuleViolationException(RuleMessages.ExhibitUnavailable);

        var showable = exhibit.GetShowablePhotos(_probe);
        var top = showable
            .Where(p => p.Hearts.Count > 0)
            .OrderByDescending(p => p.Hearts.Count) // OrderBy is stable, so ties keep exhibit order
            .Take(MostLovedCount)
            .ToList();
        return new MostLovedResult(top, PhotoStats.TotalHearts(showable));
    }

    /// <summary>
    /// Best work: the most-hearted photos across every exhibit visitors can see, highest first, up to
    /// <paramref name="count"/>. Photos with no hearts and missing files are left out; ties keep
    /// exhibit order, then photo order. In Exhibit mode hidden exhibits are left out too.
    /// </summary>
    public IReadOnlyList<BestWorkItem> GetBestWork(int count = BestWorkCount) =>
        VisibleExhibits
            .SelectMany(e => e.GetShowablePhotos(_probe).Select(p => new BestWorkItem(p, e)))
            .Where(item => item.Photo.Hearts.Count > 0)
            .OrderByDescending(item => item.Photo.Hearts.Count) // stable, so ties keep gallery order
            .Take(count)
            .ToList();

    /// <summary>The exhibit a photo belongs to, or null.</summary>
    public Exhibit? FindExhibitOf(Photo photo) => Gallery.Exhibits.FirstOrDefault(e => e.Photos.Contains(photo));

    // =========================================================================================
    // Helpers
    // =========================================================================================

    private void EnsureOwner()
    {
        if (!IsOwnerMode)
            throw new RuleViolationException(RuleMessages.OwnerModeRequired);
    }

    private Exhibit Owned(Exhibit exhibit)
    {
        if (exhibit is null || !Gallery.Exhibits.Contains(exhibit))
            throw new RuleViolationException(RuleMessages.ExhibitNotFound);
        return exhibit;
    }

    private Exhibit ExhibitOf(Photo photo) =>
        FindExhibitOf(photo) ?? throw new RuleViolationException(RuleMessages.PhotoNotInGallery);

    private void OwnerChange(Action change)
    {
        EnsureOwner();
        Change(change);
    }

    private T OwnerChange<T>(Func<T> change)
    {
        EnsureOwner();
        T result = change();
        Save();
        return result;
    }

    private void Change(Action change)
    {
        change();
        Save();
    }

    private void Save()
    {
        _store.Save(Gallery);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Copies (from the given paths) inside the Photos folder that still exist and no photo uses.</summary>
    private CopyCleanup CopiesNoLongerUsed(IEnumerable<string> paths)
    {
        var unused = paths
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(p => _photos.IsInStore(p) && File.Exists(p) && !IsCopyInUse(p))
            .ToList();
        return unused.Count == 0 ? CopyCleanup.None : new CopyCleanup(unused);
    }

    private bool IsCopyInUse(string path)
    {
        string full = Path.GetFullPath(path);
        return Gallery.Exhibits
            .SelectMany(e => e.Photos)
            .Any(p => string.Equals(Path.GetFullPath(p.FilePath), full, StringComparison.OrdinalIgnoreCase));
    }

    private void DeleteUnusedCopies(IEnumerable<string> paths)
    {
        foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (_photos.IsInStore(path) && !IsCopyInUse(path))
                _photos.DeleteCopy(path);
        }
    }
}
