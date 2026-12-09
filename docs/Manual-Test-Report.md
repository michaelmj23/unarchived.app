# Unarchived: manual checklist report

Checklist section 7 ("Manual checks"), run on 2026-11-29 against commit after Phase 5 (Windows 11, .NET 8).

**How each check was run**

- **UI**: a scripted run of the real windows (`tests/Unarchived.App.UiChecks`). It opens the actual
  forms off-screen, types into their fields, clicks their buttons, answers dialogs by clicking the
  button a person would, and checks what the screen and the save files show afterwards.
  Result: **77 / 77 passed** (50 from the checklist, 14 from the December changes list, and 13
  from the tester suggestions: 3 for large exhibits, 2 for profile links, 3 for choosing photo
  types, 2 for removing several photos, 3 for the Showcase start screen).
- **Unit**: covered by the automated rule tests (`tests/Unarchived.Core.Tests`, **446 passed**).
- **App**: the real `Unarchived.exe` was launched and its windows read.
- **Render**: every screen was rendered in light and dark mode, in Owner and Exhibit mode, with
  generated photos (4000×3000, 300×200, portrait, rotated, missing) and checked by eye.
- **You**: needs a person (see the last section).

To rerun the scripted checks (any empty folder works; your real gallery is not touched):

```powershell
dotnet run --project tests/Unarchived.App.UiChecks -- "$env:TEMP\unarchived-uichecks"
```

## Results

| # | Checklist item | How | Result |
|---|---|---|---|
| 1 | Fresh install: first launch opens Profile with the welcome message; Home shows placeholders until saved | UI | Pass |
| 2 | Create an exhibit, add 3 photos, reorder, restart: order kept | UI (drag simulated with mouse events) | Pass |
| 3 | Exhibit editor: rename, add a photo, Done; reopen keeps changes | UI | Pass |
| 4 | Delete a copy from `Photos`, reopen: "File not found", Relink copies it back into `Photos` | UI | Pass |
| 5 | Start showcase on an exhibit with zero photos: disabled with a tooltip | UI | Pass |
| 6 | Owner mode: no heart button in the Showcase; no heart by any route | UI + Unit | Pass |
| 7 | Exhibit mode: heart in Showcase, Most loved counts match, restart keeps them | UI | Pass |
| 8 | Deleted copy: counted in Owner mode; gone from photos, counts, tags and hearts in Exhibit mode | UI + Unit | Pass |
| 9 | Unknown theme set by editing the save file: shows Black; name unchanged after saving | UI + `unarchived-savefile` tool | Pass |
| 10 | Exhibit mode: no edit controls work anywhere (incl. Profile); hearting works; restart opens Owner mode | UI + Unit | Pass |
| 11 | Dark mode survives a restart; every screen readable | UI + Render | Pass |
| 12 | Custom theme survives a restart | UI | Pass |
| 13 | Invalid camera values ("1.8", "abc"): correct messages, nothing saved | UI | Pass (see note 3) |
| 14 | PIN set on first launch; switching to Owner asks for it; wrong refused; 3 wrong lock 60 s | UI | Pass |
| 15 | Forgot PIN: wrong answer refused; 3 wrong lock 60 s; correct answer shows the PIN; no data removed | UI | Pass |
| 16 | Move or delete the original after import: the exhibit still shows the photo | UI | Pass |
| 17 | Same photo in two exhibits: one copy in `Photos` | UI + Unit | Pass |
| 18 | Batch with one corrupt file: whole batch cancelled, no new copies | UI + Unit | Pass |
| 19 | Delete a custom theme used by an exhibit: the exhibit shows Black | UI | Pass |
| 20 | Three wrong PINs, close and reopen: lock still applies | UI + Unit | Pass |
| 21 | Delete `pin.dat`, reopen: asks for a new PIN, gallery still there | UI + Unit | Pass |
| 22 | Security: change PIN with the wrong current PIN (refused), then the right one | UI | Pass |
| 23 | Rotate a sideways photo: upright everywhere; copy byte-identical to the original | UI + Render | Pass |
| 24 | Showcase idle for 2 minutes: returns to Home | UI (clock moved forward) | Pass |
| 25 | Fresh install: dark mode is on | UI | Pass |
| 26 | Remove a photo, answer No: copy kept. Another, answer Yes: copy deleted | UI | Pass |
| 27 | Copied photo matches the original (size and hash) | UI + Unit | Pass |
| 28 | Same photo under a different file name in one exhibit: rejected | UI + Unit | Pass |
| 29 | Heart twice within 3 seconds: second refused with the wait message | UI + Unit | Pass |
| 30 | Second copy of the app: "already open" and closes | App | Pass |
| 31 | `gallery.dat` in Notepad: unreadable | UI (file bytes) | Pass |
| 32 | Right-click Delete exhibit: confirms, then asks about copies (default No); originals untouched | UI | Pass |
| 33 | `.gif` / `.heic`: "Only JPG and PNG photos are supported." | UI | Pass |
| 34 | Same file twice in one exhibit: second add rejected | UI | Pass |
| 35 | Corrupt save file: starts empty, backup kept with the old content | App | Pass (see note 1) |
| 36 | 4000×3000 and 300×200 photos: both 4:3 without distortion | Render | Pass |
| 37 | Exhibit card shows the most common tags | UI | Pass |
| 38 | Photo viewer: no zoom controls; photos fit the 4:3 frame | UI + Render | Pass |
| 39 | Profile values kept after a restart | UI | Pass |
| 40 | Profile: bad email and bad link show messages, nothing saved | UI | Pass |
| 41 | Profile: scan the QR code with a phone; it opens the social link | **You** | Not run (needs a phone) |
| 42 | Profile: clear the social link; QR panel shows the disabled message | UI | Pass |
| 43 | "Show contact details" off: email and website hidden on the contact card | UI | Pass |
| 44 | Profile stats update after adding or hearting a photo | UI | Pass |
| 45 | Profile stats in Exhibit mode skip a mostly-missing exhibit and missing photos' hearts | UI + Unit | Pass |
| 46 | Most loved: auto-advance on and off | UI | Pass |

Changes list (December): Home cards keep the same width and count per row when the list scrolls
and fill the row edge to edge; the Exhibit-mode Home strip shows only the name, avatar, links and
QR code, and Scan QR opens it full screen; the Exhibit-mode Profile shows About and contact as
plain text; Settings replaces the sidebar dark mode switch and holds Appearance, Showcase,
Security and the version (visitors see only Appearance and the version); changing the UI scale is
saved and rebuilds the window at the new size; the animations switch is saved; Profile shows Best
work (most-hearted photos across all exhibits) and a tile opens the viewer; Change photo is in Edit
profile and cropping saves only the chosen square, leaving the original untouched; the sidebar
Showcase plays every exhibit and ends with Most loved across all exhibits; in Exhibit mode two idle
minutes start a self-playing Showcase everything, and a real key press takes over; the attract loop
stays off in Owner mode and when its setting is off; closing the window in Exhibit mode asks for
the PIN (Cancel keeps it open) and minimize is disabled; importing a camera JPEG fills its camera
settings from EXIF, and Photo details' "Fill from photo" refills cleared fields without touching
typed ones; pages cross-fade and the fade cleans up after itself, and with Animations off every
change is instant.

Large exhibits (Phase 14): adding 60 photos of 1600×1200 saves a preview for each one in the
same order, and deleted previews are made again by the backfill; the exhibit editor opens in about
0.2 s and fills in the photos in the background within a few seconds; the Showcase has the next
and previous photos loaded ahead, and again after stepping.

Profile links (Phase 15): a made-up website (`asdfgh.qwerty`) and social links that aren't a
profile (`instagram.com`) or aren't on a listed site (`google.com/maya`) show their messages and
are not saved; links saved under the old rules still load, are flagged under their fields, and
fixing them clears the flags.

Photo types (Phase 16): Add photos opens on "Same type for all" and gives every photo the chosen
type; "Choose for each" starts from that type, keeps each photo's choice (also after switching
away and back), and switching back to "Same type for all" uses one type again; a single photo has
no toggle.

Removing several photos (Phase 17): Select, click, Shift+click and Ctrl+A check the right photos
and the bar counts them; Esc and Cancel leave select mode without closing the editor; Remove asks
once, Cancel keeps everything, and confirming removes all checked photos in one step, asks once
about their copies (kept), and survives a restart.

Showcase start screen (Phase 18): an exhibit card's Start showcase opens on the start screen with
the exhibit's name and Play from the start; arrow keys and Enter start at the chosen photo; Esc on
the start screen leaves without playing; the sidebar's start screen groups photos under each
exhibit in play order and Play from the start begins at photo 1; the attract loop skips it.

Extra checks in the scripted run: rename to a blank or duplicate name shows the rule message;
the Showcase goes photos → contact card → Most loved; Most loved shows its empty message;
F opens the full-screen viewer; the removal question defaults to No on Enter; no unexpected
errors were written to the error log during the run.

**Notes**

1. The checklist's item says "a `.bak` file exists". Section 3.5 names the backup
   `gallery-backup-YYYYMMDD-HHMMSS.dat`, and the app follows section 3.5 (README decision 2).
   The startup message read: *"Your save file could not be read. A backup was saved to:
   …\gallery-backup-20261129-164902.dat. You are starting with an empty gallery."* The unreadable
   file itself was left untouched.
2. The save file is encrypted, so item 9 ("edit the save file") needs the helper tool:

   ```powershell
   dotnet run --project tools/Unarchived.SaveFileTool -- decrypt
   ```
   Edit `%LOCALAPPDATA%\Unarchived\gallery.json` in Notepad (with Unarchived closed), then:
   ```powershell
   dotnet run --project tools/Unarchived.SaveFileTool -- encrypt
   ```

3. The checklist's section 3.6 also says "No EXIF reading is performed". That was reversed by the
   December changes list (README decision 7): camera settings are now read from EXIF on import.
   The rule checks for typed values are unchanged and still pass.

## Still needs a person

These were not (or cannot be) checked by script. Worth doing once before the demo:

- **Scroll a 200+ photo exhibit on a slower laptop.** The speed numbers in the README come from the
  development PC. On first run of this version, older photos get their previews in the background,
  so the very first scroll may still fill in a little slower than later ones.

- **Scan the Profile QR code with a phone** (item 41). The script confirmed the code is generated
  from `https://instagram.com/mayasantos` for the link `instagram.com/mayasantos`, but it didn't
  decode the image; only a phone proves it scans.
- **Drag photos in from File Explorer** onto the editor grid. The scripted run imports through the
  same code path, but not the Windows drag-and-drop itself.
- **The file pickers** (Add photos, Relink, Replace, Change photo, Save QR as image). These are
  Windows dialogs the script can't click; the code behind them was exercised directly.
- **Real camera or phone photos.** The run used generated JPG/PNG files. Phone photos that look
  sideways are expected: the app reads camera settings from EXIF but not the orientation, so use
  Rotate. Check that the camera settings are filled in from your camera's JPEGs (phones and most
  cameras store them; edited exports sometimes strip them).
- **A look at every screen at your screen's size and scaling**, especially if Windows display
  scaling is above 100%.
