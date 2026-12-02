# Publishing a release for testers

Teammates download one zip from the repo's **Releases** page, unzip it and run `Unarchived.exe`.
They don't need .NET, Visual Studio or Git.

## 1. Build the exe

Run these from the repo folder, on the commit you want to release (commit everything first: the
exe's version shows that commit, in **Settings → About**).

```powershell
dotnet test
```

```powershell
dotnet publish src/Unarchived.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/Unarchived-win-x64
```

```powershell
Compress-Archive dist/Unarchived-win-x64/* dist/Unarchived-win-x64.zip -Force
```

You get `dist/Unarchived-win-x64.zip`, about 63 MB. GitHub allows up to 2 GB per file.

**Check before uploading:**
- **The version.** Run this:
  ```powershell
  (Get-Item dist/Unarchived-win-x64/Unarchived.exe).VersionInfo.ProductVersion
  ```
  It should print `1.1.0+<commit>`, and the commit should match `git log -1 --format=%h`.
- **A quick test run.** Double-click the exe and check that it opens (on a fresh PC it starts with "Set up your PIN"). Then close it.

## 2. Push the code

The release tag has to point at a commit that's already on GitHub:

```powershell
git push origin main
```

```powershell
git push xrlsndr main
```

## 3. Create the release (github.com, no extra tools)

1. Open the repo on GitHub. Then open **Releases** (right sidebar) and click **Draft a new release**.
2. **Choose a tag:** type `v1.1.0` and pick **Create new tag on publish**. Target: `main`.
3. **Title:** `Unarchived 1.1.0`.
4. **Description:** paste the template below.
5. Drag `dist/Unarchived-win-x64.zip` into the **Attach binaries** box. Wait for the upload to finish.
6. Leave **Set as a pre-release** ticked while it's only for testers. Then click **Publish release**.

To release on both repos, repeat step 3 on the other one with the same zip.

**Next version:** raise `<Version>` in `src/Unarchived.App/Unarchived.App.csproj` (for example to
`1.2.0`), commit, and use the tag `v1.2.0`.

### Description template

```markdown
Test build for Windows 10/11 (64-bit). Nothing to install.

**How to run**
1. Download `Unarchived-win-x64.zip` below and unzip it anywhere.
2. Double-click `Unarchived.exe`.
3. Windows may show "Windows protected your PC" because the app isn't signed.
   Click **More info**, then **Run anyway**.

**Your data** is saved in `%LOCALAPPDATA%\Unarchived` (encrypted, tied to your Windows account).
Deleting that folder starts over from first-time setup.

**What to test:** see docs/Manual-Test-Report.md, under "Still needs a person".
Report problems as GitHub issues, with steps and a screenshot.
```

## If something goes wrong

| Problem | Fix |
|---|---|
| SmartScreen blocks it with no **Run anyway** | Right-click the zip, choose **Properties**, tick **Unblock**, then unzip again. |
| The app opens and closes at once | Check `%LOCALAPPDATA%\Unarchived\ErrorLogs` for the error log and attach it to the issue. |
| The tester wants to start fresh | Close the app and delete `%LOCALAPPDATA%\Unarchived`. |
