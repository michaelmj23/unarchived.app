# Unarchived

A gallery exhibit app for photographers (CIS 2103 final project). Build themed exhibits,
then show them full screen to visitors, who can heart their favourite photos.

- **Tech:** C# on .NET 8 (`net8.0-windows`), WinForms
- **Spec:** [`docs/Unarchived_Builder_Checklist.pdf`](docs/Unarchived_Builder_Checklist.pdf), with
  [`docs/Unarchived_Wireframes_v2.pdf`](docs/Unarchived_Wireframes_v2.pdf) for layout

## Layout

| Folder | What it holds |
|---|---|
| `src/Unarchived.Core` | Rules layer: models, validation, saving. No WinForms. Every change goes through it. |
| `src/Unarchived.App` | WinForms screens. They call the rules layer and never repeat its rules. |
| `tests/Unarchived.Core.Tests` | xUnit tests for the rules layer (checklist section 3.6). |
| `tests/Unarchived.App.UiChecks` | Scripted run of the manual checklist (section 7) against the real windows. |
| `tools/Unarchived.SaveFileTool` | Decrypts `gallery.dat` to JSON and back, for the "edit the save file" check. |
| `docs` | Pitch, wireframes, builder checklist, the [manual test report](docs/Manual-Test-Report.md), the [OOP map](docs/OOP-Map.md) (where each OOP concept lives, for the defense) and the [release steps](docs/Release-Steps.md). |

## Build and test

Requires Windows and the .NET 8 SDK or newer (Visual Studio 2022+ with the .NET desktop workload).

```powershell
dotnet build
dotnet test
dotnet run --project src/Unarchived.App
```

The app keeps its data in `%LOCALAPPDATA%\Unarchived`. To try it without touching your real
gallery, point it at another folder first:

```powershell
$env:UNARCHIVED_DATA_DIR = "$env:TEMP\unarchived-test"
dotnet run --project src/Unarchived.App
```

Scripted manual checks (opens the real windows off-screen; use any empty folder):

```powershell
dotnet run --project tests/Unarchived.App.UiChecks -- "$env:TEMP\unarchived-uichecks"
```

## Sharing a build with testers

Testers who won't touch the code can use a single self-contained `Unarchived.exe` (about 70 MB,
.NET included, nothing to install; Windows 10/11 x64 only). To build it:

```powershell
dotnet publish src/Unarchived.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/Unarchived-win-x64
```

The `dist` folder is not committed. Share the zip as a GitHub release; step-by-step instructions
and a description template are in [docs/Release-Steps.md](docs/Release-Steps.md). Because the file isn't code-signed, Windows SmartScreen will warn on first run:
click **More info**, then **Run anyway**.

## Decisions where the docs disagree

1. An exhibit whose saved theme no longer exists displays as **Black** (section 1), not Urban.
2. A corrupt save file is backed up as `gallery-backup-YYYYMMDD-HHMMSS.dat` (section 3.5), not `.bak`.
3. The PIN is asked when switching **to Owner mode**; switching to Exhibit mode is free.
4. Each Home card has its own Start showcase action; the sidebar Showcase item opens the last viewed exhibit.
5. The 3-second heart cooldown is app-wide, not per photo.
6. In Exhibit mode, the Profile photo count leaves out photos inside hidden exhibits.

## Changes to checklist decisions (December changes list)

7. **Camera settings are read from EXIF.** The checklist decided "entered manually only; the app never
   reads EXIF data". The December changes list asked for automatic camera settings, so on import
   the app now fills aperture, ISO, shutter and focal length from the photo's EXIF data. Values
   that break the rules are left blank, Replace/Relink fill only blank fields, Photo details has a
   "Fill from photo" button, and every value can still be typed over. Orientation is still not
   read (sideways photos use Rotate). *Confirm this change with the instructor.*
8. **The sidebar Showcase plays every exhibit**, not one exhibit (exhibit cards still play one).
