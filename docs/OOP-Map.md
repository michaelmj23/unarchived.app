# OOP map

Where each object-oriented idea lives in the code, for the defense. Every link opens the real class.
Line numbers are as of version 1.2.0 (Phase 18).

## 1. Inheritance and polymorphism: the Photo types

| Piece | Where |
|---|---|
| `Photo` is **abstract**. It holds everything all photos share (title, tags, hearts, rotation, colors). | [Photo.cs:18](../src/Unarchived.Core/Models/Photo.cs#L18) |
| Two **abstract members** each subclass must fill in: `Type` and `GetCaptionText()`. | [Photo.cs:38](../src/Unarchived.Core/Models/Photo.cs#L38), [Photo.cs:111](../src/Unarchived.Core/Models/Photo.cs#L111) |
| `LandscapePhoto`, `PortraitPhoto`, `StreetPhoto` **override** `GetCaptionText()`. Each orders the camera settings by what matters for that kind of shot. | [Photo.cs:133](../src/Unarchived.Core/Models/Photo.cs#L133), [:147](../src/Unarchived.Core/Models/Photo.cs#L147), [:161](../src/Unarchived.Core/Models/Photo.cs#L161) |
| The **polymorphic call**: the Showcase calls `photo.GetCaptionText()` without knowing the type. The right override runs. | [SlidesView.cs:291](../src/Unarchived.App/Showcase/SlidesView.cs#L291) |
| `PhotoFactory.Create` (a **factory**) turns a `PhotoType` into the right subclass, so nothing else uses `new LandscapePhoto(...)`. | [Photo.cs:168](../src/Unarchived.Core/Models/Photo.cs#L168) |

**Example to say out loud:** the same camera settings produce a different caption for each photo
type. [PhotoRulesTests.cs:202](../tests/Unarchived.Core.Tests/PhotoRulesTests.cs#L202) checks it:

| Type | Caption |
|---|---|
| Landscape | `f/1.8 \| ISO 800 \| 1/60s \| 35mm` |
| Portrait | `35mm \| f/1.8 \| 1/60s \| ISO 800` |
| Street | `1/60s \| ISO 800 \| f/1.8 \| 35mm` |

**Other inheritance in the app (WinForms):**
- `RuleViolationException` → `InvalidPhotoException`: custom exceptions whose message is safe to show the user. In [RuleViolationException.cs](../src/Unarchived.Core/Rules/RuleViolationException.cs).
- `Form` → `ThemedForm` → `DialogForm` → every dialog:
  - `MessageDialog`
  - `PinPromptForm`
  - `CropDialog`
  - `EditProfileDialog`
  - and others.

  `DialogForm` gives them the shared layout helpers (`AddField`, buttons). In [DialogForm.cs](../src/Unarchived.App/Forms/DialogForm.cs).
- `UserControl` → `PageBase` → `HomePage`, `ProfilePage`, `SettingsPage`. `PageBase` has **virtual** hooks (`OnNavigatedTo`, `OnModeChanged`, `OnGalleryChanged`), and each page **overrides** them. In [PageBase.cs:30](../src/Unarchived.App/Pages/PageBase.cs#L30) and [HomePage.cs:97](../src/Unarchived.App/Pages/HomePage.cs#L97).
- Custom controls `: Control` override `OnPaint` to draw themselves. Examples: `PillButton`, `ToggleSwitch`, `PhotoFrame`, `ExhibitCard`. In [Controls/](../src/Unarchived.App/Controls).

## 2. Interfaces (abstraction)

| Interface | What it promises | Who implements it | Why it matters |
|---|---|---|---|
| [`IPresentable`](../src/Unarchived.Core/Models/IPresentable.cs) | Title, file, rotation, colors, caption | `Photo` (and so all three subclasses) | Anything presentable can go in a slideshow. |
| [`IColorExtractor`](../src/Unarchived.Core/Imaging/ColorExtractors.cs#L9) | `Extract(image)` → hex colors | `DominantColorExtractor`, `AverageColorExtractor` | `PhotoStore` only knows the interface ([PhotoStore.cs:48](../src/Unarchived.Core/Storage/PhotoStore.cs#L48)), so the strategy can be swapped. |
| [`IDataProtector`](../src/Unarchived.Core/Storage/IDataProtector.cs) | `Protect` / `Unprotect` bytes | `DpapiProtector` (Windows encryption) | The save file and PIN file don't depend on DPAPI directly. |
| [`IClock`](../src/Unarchived.Core/Abstractions/IClock.cs) | `UtcNow` | `SystemClock`; tests use `FakeClock` | Tests run the 3-second heart cooldown, PIN lockout and 2-minute timeout instantly. |
| [`IFileProbe`](../src/Unarchived.Core/Models/IFileProbe.cs) | `Exists(path)` | `DiskFileProbe`; tests use `FakeFileProbe` | Tests "delete" a photo file without touching the disk. |
| [`IThemedControl`](../src/Unarchived.App/Theming/ThemeManager.cs#L27) | `ApplyTheme(palette)` | The shared custom controls in `Controls/` | `ThemeManager.Apply` recolors any control the same way. |
| [`INavigator`](../src/Unarchived.App/Pages/INavigator.cs) | `Navigate(page)` | `MainForm` | Pages ask to change page without knowing about the main window. |

`IClock`, `IFileProbe` and `IDataProtector` are passed in through constructors (**dependency
injection**), with the real one as the default. Example: `GalleryStore(path, protector = null, clock = null)`.

## 3. Generics

[`SlideshowPlayer<T> where T : class, IPresentable`](../src/Unarchived.Core/Services/SlideshowPlayer.cs#L9)
handles stepping through any list of presentable things: next and previous wrap around, the position
text, and an empty list.
- The constraint means it can only hold things that can be shown.
- The same class drives three screens:
  - the Showcase ([GalleryService.cs:581](../src/Unarchived.Core/Services/GalleryService.cs#L581))
  - Most loved ([MostLovedView.cs:31](../src/Unarchived.App/Showcase/MostLovedView.cs#L31))
  - the full-screen viewer ([PhotoViewerForm.cs:23](../src/Unarchived.App/Forms/PhotoViewerForm.cs#L23))

## 4. Encapsulation

- **Validating setters.** `Photo.Title`, `Caption`, `Story`, `Rotation` and `DominantColors` check every value. A bad value throws `InvalidPhotoException` before it's stored. See [Photo.cs:55](../src/Unarchived.Core/Models/Photo.cs#L55).
- **Setters are `internal`**, not public. The UI project can read a photo but can't change one directly; it has to go through `GalleryService`.
- **Private lists, read-only views.**
  - `Exhibit` keeps `private readonly List<Photo> _photos` and exposes only `IReadOnlyList<Photo> Photos` ([Exhibit.cs:11](../src/Unarchived.Core/Models/Exhibit.cs#L11), [:42](../src/Unarchived.Core/Models/Exhibit.cs#L42)). `Gallery` does the same for exhibits and themes.
  - Adding, removing and moving photos are `internal` methods that check the rules. For example, `AddPhoto` rejects the same photo twice in one exhibit ([Exhibit.cs:55](../src/Unarchived.Core/Models/Exhibit.cs#L55)).
- **`FavoriteCounter`** can never be negative or go down: the constructor rejects negatives, and `Add()` is the only way to change it. See [FavoriteCounter.cs](../src/Unarchived.Core/Models/FavoriteCounter.cs).
- **`SlideshowPlayer.Index`** has a `private set`, so only `Next`, `Previous` and `GoTo` move it.
- **Storage classes are hidden.** `GalleryFileModel` and the other save-file classes are `internal`, so the save-file layout never leaks into the app.

## 5. One entry point: GalleryService

[`GalleryService`](../src/Unarchived.Core/Services/GalleryService.cs) is the only way the UI changes data.
- **Owner-only actions** call `EnsureOwner()` first ([GalleryService.cs:654](../src/Unarchived.Core/Services/GalleryService.cs#L654)). Some methods call it directly; the rest go through the `OwnerChange` helper, which checks, makes the change and saves.
- **Hearts** are refused in Owner mode ([:469](../src/Unarchived.Core/Services/GalleryService.cs#L469)).

So the mode rules hold even if a screen forgets to hide a button. This is the **separation of
concerns** between the two projects:

| Project | What it contains |
|---|---|
| `Unarchived.Core` | rules, models, storage; no WinForms |
| `Unarchived.App` | only screens |

## 6. Records (immutable results)

Service results are C# `record`s. They are immutable and compared by value. Examples:
`MostLovedResult`, `BestWorkItem`, `HeartResult` and `GalleryStats`, in
[ServiceResults.cs](../src/Unarchived.Core/Services/ServiceResults.cs), and `PinCheckResult`, in
[PinService.cs](../src/Unarchived.Core/Security/PinService.cs).

`CameraSettings` is immutable too. `FillBlanksFrom` returns a new object instead of changing the
existing one ([CameraSettings.cs:71](../src/Unarchived.Core/Models/CameraSettings.cs#L71)).

## 7. Exceptions

- `RuleViolationException` carries a user-facing message plus a `Field` name.
- Screens catch it and show the message next to the right input.
- Anything unexpected goes to `ErrorLog` instead of crashing.

## Quick demo order (about 3 minutes)

1. Open `Photo.cs`: abstract class → three overrides → `PhotoFactory`.
2. Open `SlidesView.cs:291`: the one polymorphic call.
3. Open `ColorExtractors.cs` and `PhotoStore.cs:48`: interface + swappable strategy.
4. Open `SlideshowPlayer.cs`: the generic constraint.
5. Open `Exhibit.cs:11-42`: private list, read-only view, internal mutators.
6. Run `dotnet test`: 446 tests passing, including the caption-order and encapsulation tests.
