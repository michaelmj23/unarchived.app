// Drives the real Unarchived windows through the builder checklist's manual checks (section 7).
// It reaches into private fields by name, so renaming a field in a screen may need a matching change here.

using System.Drawing.Imaging;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Unarchived.App;
using Unarchived.App.Controls;
using Unarchived.App.Forms;
using Unarchived.App.Imaging;
using Unarchived.App.Pages;
using Unarchived.App.Showcase;
using Unarchived.App.Theming;
using Unarchived.Core.Abstractions;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;
using Unarchived.Core.Storage;

/// <summary>
/// Drives the real Unarchived windows through the builder checklist's manual checks (section 7).
/// Modal dialogs are answered by a scripted responder that clicks buttons by their text.
/// </summary>
static class UiCheck
{
    static string Root = "";
    static readonly List<string> Results = [];
    static readonly Queue<(string Expect, Action<Form> Act)> Script = new();
    static readonly List<string> DialogLog = [];
    static readonly HashSet<Form> Handled = [];
    static int _seed;

    sealed class FakeClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;
        public void Advance(double seconds) => UtcNow = UtcNow.AddSeconds(seconds);
    }

    [STAThread]
    static int Main(string[] args)
    {
        Root = args[0];
        if (Directory.Exists(Root)) Directory.Delete(Root, true);
        Directory.CreateDirectory(Root);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        UiErrors.Log = new ErrorLog(Path.Combine(Root, "harness-errors"));

        var responder = new System.Windows.Forms.Timer { Interval = 60 };
        responder.Tick += (_, _) => Respond();
        responder.Start();

        RunAll();

        File.WriteAllLines(Path.Combine(Root, "results.txt"), Results);
        File.WriteAllLines(Path.Combine(Root, "dialogs.txt"), DialogLog);
        Console.WriteLine(string.Join(Environment.NewLine, Results));
        return Results.Any(r => r.StartsWith("FAIL")) ? 1 : 0;
    }

    // =====================================================================================

    static void RunAll()
    {
        // ---------- Fresh install ----------
        var f = new Fixture("fresh");
        Check("Fresh install: first launch, no PIN yet, dark mode on", () =>
            f.Load.IsFirstLaunch && !f.S.IsPinSetUp && f.S.Gallery.Settings.DarkMode && ThemeManager.Current.IsDark);

        Check("Set a 4-digit PIN on first launch (PIN setup form)", () =>
        {
            using var setup = new PinSetupForm(f.S, firstLaunch: true);
            Show(setup);
            SetText(setup, "_pin", "12a3");          // letters are filtered by the box only on key press; rule still rejects
            SetText(setup, "_confirm", "12a3");
            Click(setup, "Save PIN");
            bool rejected = !f.S.IsPinSetUp && LabelVisible(setup, "_pinError");
            SetText(setup, "_pin", "1234");
            SetText(setup, "_confirm", "9999");
            Click(setup, "Save PIN");
            bool mismatch = !f.S.IsPinSetUp && LabelText(setup, "_confirmError").Contains("don't match");
            SetText(setup, "_confirm", "1234");
            SetText(setup, "_question", "First camera?");
            SetText(setup, "_answer", "Pentax K1000");
            Click(setup, "Save PIN");
            return rejected && mismatch && f.S.IsPinSetUp && setup.DialogResult == DialogResult.OK;
        });

        MainForm main = null!;
        Check("First launch opens Profile with the welcome message", () =>
        {
            main = new MainForm(f.S, showWelcome: true);
            Show(main);
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            return main.CurrentPage == PageKind.Profile && Get<Panel>(profile, "_banner").Visible;
        });

        Check("Home shows placeholder profile data until the profile is saved", () =>
        {
            main.Navigate(PageKind.Home);
            Pump();
            var home = Page<HomePage>(main, PageKind.Home);
            object strip = Get<object>(home, "_strip");
            return Get<Label>(strip, "_name").Text == "Your name"
                && Get<LinkLabel>(strip, "_complete").Visible
                && f.S.Gallery.Profile.Initials == "?";
        });

        // ---------- Exhibits and photos ----------
        Exhibit street = null!;
        List<string> originals = [];
        Check("Create an exhibit with the name prompt", () =>
        {
            Expect("New exhibit", d => { SetText(d, "_box", "Street at night"); Click(d, "Create"); });
            Expect("Edit exhibit", d => d.Close());   // the editor opens after creating
            main.CreateExhibit();
            street = f.S.Gallery.Exhibits.Single();
            return street.Name == "Street at night";
        });

        Check("Add 3 photos (type picker + progress), reorder by dragging, restart keeps the order", () =>
        {
            originals = [f.Image("a.jpg", 1600, 1200), f.Image("b.jpg", 1200, 900), f.Image("c.png", 800, 600)];
            Expect("Add 3 photos", d => Click(d, "Add photos"));
            bool added = PhotoFlows.ImportPhotos(main, f.S, street, originals);
            var ids = street.Photos.Select(p => p.Id).ToList();

            using var editor = new ExhibitEditorForm(f.S, street);
            Show(editor);
            var grid = Get<PhotoGrid>(editor, "_grid");
            Drag(grid, from: 0, to: 2);
            Pump();
            var expected = new[] { ids[1], ids[2], ids[0] };
            bool moved = street.Photos.Select(p => p.Id).SequenceEqual(expected);
            editor.Close();

            var reloaded = f.Restart();
            return added && ids.Count == 3 && moved
                && reloaded.Gallery.Exhibits[0].Photos.Select(p => p.Id).SequenceEqual(expected);
        });
        main.Close();
        main = f.NewMain();
        street = f.S.Gallery.Exhibits[0];

        Check("Editor: rename with the pencil, add a photo, Done; reopen keeps the changes", () =>
        {
            using (var editor = new ExhibitEditorForm(f.S, street))
            {
                Show(editor);
                Expect("Rename exhibit", d => { SetText(d, "_box", "Street at midnight"); Click(d, "Save"); });
                Call(editor, "Rename");
                Expect("Add 1 photo", d => Click(d, "Add photos"));
                PhotoFlows.ImportPhotos(editor, f.S, street, [f.Image("d.jpg", 1000, 750)]);
                Click(editor, "Done");
            }
            var reloaded = f.Restart();
            main.Close();
            main = f.NewMain();
            street = f.S.Gallery.Exhibits[0];
            return reloaded.Gallery.Exhibits[0].Name == "Street at midnight" && reloaded.Gallery.Exhibits[0].Photos.Count == 4;
        });

        Check("Rename to a blank or duplicate name shows the rule message", () =>
        {
            f.S.CreateExhibit("Golden hour");
            using var editor = new ExhibitEditorForm(f.S, street);
            Show(editor);
            string? blank = null, dup = null;
            Expect("Rename exhibit", d =>
            {
                SetText(d, "_box", "  ");
                Click(d, "Save");
                blank = LabelText(d, "_error");
                SetText(d, "_box", "golden HOUR");
                Click(d, "Save");
                dup = LabelText(d, "_error");
                Click(d, "Cancel");
            });
            Call(editor, "Rename");
            return blank == RuleMessages.ExhibitNameRequired && dup == RuleMessages.ExhibitNameTaken && street.Name == "Street at midnight";
        });

        Check("Delete a photo copy in Explorer: 'File not found' + Relink copies it back into Photos", () =>
        {
            Photo p = street.Photos[0];
            string original = originals.First(o => PhotoStore.ComputeHash(o) == p.ContentHash);
            File.Delete(p.FilePath);
            var s = f.Restart();
            var photo = s.Gallery.Exhibits[0].Photos[0];
            using var editor = new ExhibitEditorForm(s, s.Gallery.Exhibits[0]);
            Show(editor);
            bool missingShown = s.IsMissing(photo) && LabelText(editor, "_status").Contains("1 not found");
            s.ReplacePhotoFile(photo, original);
            Pump();
            bool back = !s.IsMissing(photo) && photo.FilePath.StartsWith(f.Paths.PhotosFolder) && File.Exists(photo.FilePath);
            bool statusCleared = !LabelText(editor, "_status").Contains("not found");
            main.Close();
            main = f.NewMain();
            street = f.S.Gallery.Exhibits.First(e => e.Name == "Street at midnight");
            return missingShown && back && statusCleared;
        });

        Check("Start showcase on an exhibit with zero photos: button disabled with a tooltip reason", () =>
        {
            var empty = f.S.CreateExhibit("Empty");
            main.Navigate(PageKind.Home);
            Pump();
            var card = Cards(main).Single(c => c.Summary.Exhibit == empty);
            var button = Get<PillButton>(card, "_start");
            return !button.Enabled && card.Summary.ShowcaseBlockedReason == RuleMessages.NoShowablePhotos;
        });

        Check("Owner mode: the Showcase has no heart button and H/Space add nothing", () =>
        {
            using var sc = new ShowcaseForm(f.S, street, f.S.StartShowcase(street));
            Show(sc);
            var slides = Get<SlidesView>(sc, "_slides");
            int before = street.Photos.Sum(p => p.Hearts.Count);
            Key(sc, Keys.H);
            Key(sc, Keys.Space);
            slides.Heart();
            return !slides.HeartsAvailable && street.Photos.Sum(p => p.Hearts.Count) == before;
        });

        Check("Exhibit mode: heart photos in the Showcase; Most loved matches; restart keeps them", () =>
        {
            f.S.SwitchToExhibitMode();
            using var sc = new ShowcaseForm(f.S, street, f.S.StartShowcase(street));
            Show(sc);
            var slides = Get<SlidesView>(sc, "_slides");
            Key(sc, Keys.H);
            f.Clock.Advance(3.1);
            Key(sc, Keys.H);
            f.Clock.Advance(3.1);
            Key(sc, Keys.Right);
            Key(sc, Keys.H);
            f.Clock.Advance(3.1);
            var shown = f.S.StartShowcase(street).Items;
            var loved = f.S.GetMostLoved(street);
            bool match = loved.Photos.Count == 2 && loved.Photos[0].Id == shown[0].Id && loved.Photos[0].Hearts.Count == 2
                && loved.Photos[1].Hearts.Count == 1 && loved.TotalHearts == 3;
            sc.Close();
            var s = f.Restart();
            var reloaded = s.GetMostLoved(s.Gallery.Exhibits.First(e => e.Id == street.Id));
            main.Close();
            main = f.NewMain();
            street = f.S.Gallery.Exhibits.First(e => e.Id == street.Id);
            return slides.HeartsAvailable && match && reloaded.TotalHearts == 3 && f.S.IsOwnerMode;
        });

        Check("Heart again within 3 seconds is refused with the wait message", () =>
        {
            f.S.SwitchToExhibitMode();
            using var sc = new ShowcaseForm(f.S, street, f.S.StartShowcase(street));
            Show(sc);
            var slides = Get<SlidesView>(sc, "_slides");
            int before = slides is null ? 0 : street.Photos.Sum(p => p.Hearts.Count);
            Key(sc, Keys.H);
            f.Clock.Advance(1);
            Key(sc, Keys.H);
            string? toast = Get<string?>(slides!, "_toast");
            bool ok = street.Photos.Sum(p => p.Hearts.Count) == before + 1 && toast == RuleMessages.HeartCooldown;
            sc.Close();
            Assert(f.S.SwitchToOwnerMode("1234").Succeeded);
            return ok;
        });

        Check("Missing photo: counted with 'File not found' in Owner mode, gone in Exhibit mode", () =>
        {
            Photo victim = street.Photos.Last();
            f.S.AddPhotoTag(victim, "onlyhere");
            File.Delete(victim.FilePath);
            main.Navigate(PageKind.Home);
            Pump();
            var owner = Cards(main).Single(c => c.Summary.Exhibit == street).Summary;
            f.S.SwitchToExhibitMode();
            Pump();
            var visitor = Cards(main).Single(c => c.Summary.Exhibit == street).Summary;
            Assert(f.S.SwitchToOwnerMode("1234").Succeeded);
            return owner.PhotoCount == 4 && owner.MissingCount == 1 && owner.TopTags.Contains("onlyhere")
                && visitor.PhotoCount == 3 && !visitor.TopTags.Contains("onlyhere");
        });

        Check("Unknown saved theme (edited save file) shows Black; name unchanged after saving", () =>
        {
            main.Close();
            string json = Encoding.UTF8.GetString(DpapiProtector.Instance.Unprotect(File.ReadAllBytes(f.Paths.GalleryFile)));
            json = json.Replace("\"themeName\":\"Urban\"", "\"themeName\":\"Sepia\"");
            File.WriteAllBytes(f.Paths.GalleryFile, DpapiProtector.Instance.Protect(Encoding.UTF8.GetBytes(json)));
            var s = f.Restart();
            var e = s.Gallery.Exhibits.First(x => x.Id == street.Id);
            bool black = s.ResolveTheme(e).IsFallback;
            using (var editor = new ExhibitEditorForm(s, e))
            {
                Show(editor);
                black &= Get<Label>(editor, "_themeNote").Visible;
            }
            s.SetDarkMode(true); // any change saves the file again
            var again = f.Restart();
            main = f.NewMain();
            street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);
            return black && again.Gallery.Exhibits.First(x => x.Id == street.Id).ThemeName == "Sepia";
        });

        Check("Exhibit mode: no edit controls anywhere (Home, cards, editor, Profile); restart opens Owner mode", () =>
        {
            f.S.SwitchToExhibitMode();
            main.Navigate(PageKind.Home);
            Pump();
            var home = Page<HomePage>(main, PageKind.Home);
            bool homeOk = !Get<PillButton>(home, "_newExhibit").Visible && Cards(main).All(c => c.ContextMenuStrip is null);
            main.OpenExhibitEditor(street);                // must do nothing
            bool noEditor = !Application.OpenForms.OfType<ExhibitEditorForm>().Any();
            main.Navigate(PageKind.Profile);
            Pump();
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            bool profileOk = Get<TextBox>(profile, "_bio").ReadOnly && Get<TextBox>(profile, "_email").ReadOnly
                && !Get<PillButton>(profile, "_edit").Visible;
            main.Navigate(PageKind.Settings);
            Pump();
            var settings = Page<SettingsPage>(main, PageKind.Settings);
            profileOk &= !Get<CardPanel>(settings, "_showcaseCard").Visible && !Get<CardPanel>(settings, "_securityCard").Visible
                && !Get<PillButton>(settings, "_openFolder").Visible && Get<ToggleSwitch>(settings, "_darkMode").Visible;
            bool viewOnly = Get<TagLabel>(main, "_viewOnly").Visible && main.Text == "Unarchived - Exhibit";
            var s = f.Restart();
            main.Close();
            main = f.NewMain();
            street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);
            return homeOk && noEditor && profileOk && viewOnly && s.IsOwnerMode;
        });

        Check("Dark mode (Settings) off survives a restart and every screen recolors", () =>
        {
            main.Navigate(PageKind.Settings);
            Pump();
            var toggle = Get<ToggleSwitch>(Page<SettingsPage>(main, PageKind.Settings), "_darkMode");
            toggle.Checked = false;
            Pump();
            bool light = !ThemeManager.Current.IsDark && main.BackColor == Palette.Light.Background;
            var s = f.Restart();
            bool saved = !s.Gallery.Settings.DarkMode;
            toggle.Checked = true;
            Pump();
            return light && saved && ThemeManager.Current.IsDark && main.BackColor == Palette.Dark.Background;
        });

        Check("Add a custom theme from the editor; it is still listed after a restart", () =>
        {
            street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);
            using (var editor = new ExhibitEditorForm(f.S, street))
            {
                Show(editor);
                Expect("New theme", d => { SetText(d, "_name", "Monochrome"); Click(d, "Charcoal"); Click(d, "Save theme"); });
                Call(editor, "NewTheme");
            }
            var s = f.Restart();
            return s.Gallery.CustomThemes.Any(t => t.Name == "Monochrome" && t.AccentColor == "#333333")
                && s.Gallery.Exhibits.First(x => x.Id == street.Id).ThemeName == "Monochrome";
        });

        Check("Invalid camera values show the right messages and nothing is saved", () =>
        {
            street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);
            Photo p = street.Photos[0];
            var before = p.Camera.Summary();
            using var details = new PhotoDetailsForm(f.S, street, p);
            Show(details);
            SetText(details, "_aperture", "1.8");
            SetText(details, "_iso", "abc");
            bool ok1 = !(bool)Call(details, "SaveCamera")! && LabelText(details, "Camera") == RuleMessages.ApertureInvalid;
            SetText(details, "_aperture", "f/1.8");
            bool ok2 = !(bool)Call(details, "SaveCamera")! && LabelText(details, "Camera") == RuleMessages.IsoInvalid;
            SetText(details, "_iso", "800");
            SetText(details, "_shutter", "1/60");
            bool ok3 = (bool)Call(details, "SaveCamera")! && !ErrorVisible(details, "Camera");
            bool tidied = Get<TextBox>(details, "_shutter").Text == "1/60s";
            return ok1 && ok2 && ok3 && tidied && before == "" && f.Restart().Gallery.Exhibits.First(x => x.Id == street.Id)
                .Photos.First(x => x.Id == p.Id).Camera.Summary() == "f/1.8 | ISO 800 | 1/60s";
        });
        main.Close();
        main = f.NewMain();
        street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);

        Check("Switching to Owner mode asks for the PIN; wrong refused; 3 wrong lock it for 60 s (across restart)", () =>
        {
            f.S.SwitchToExhibitMode();
            using (var prompt = new PinPromptForm(f.S))
            {
                Show(prompt);
                SetText(prompt, "_pin", "0000");
                Click(prompt, "Unlock");
                bool wrong = LabelText(prompt, "_error") == "Wrong PIN. 2 tries left." && !f.S.IsOwnerMode;
                SetText(prompt, "_pin", "1111"); Click(prompt, "Unlock");
                SetText(prompt, "_pin", "2222"); Click(prompt, "Unlock");
                bool locked = LabelText(prompt, "_error").StartsWith("Too many wrong PINs") && !Get<PillButton>(prompt, "_unlock").Enabled
                    && !Get<TextBox>(prompt, "_pin").Enabled;
                if (!wrong || !locked) return false;
            }
            var s = f.Restart();
            s.SwitchToExhibitMode();
            using var again = new PinPromptForm(s);
            Show(again);
            Pump(700);
            bool stillLocked = !Get<PillButton>(again, "_unlock").Enabled;
            f.Clock.Advance(61);
            Pump(700);
            SetText(again, "_pin", "1234");
            Click(again, "Unlock");
            main.Close();
            main = f.NewMain();
            street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);
            return stillLocked && again.DialogResult == DialogResult.OK && s.IsOwnerMode;
        });

        Check("Forgot PIN: wrong answer refused, 3 wrong lock it, the correct answer shows the PIN; no data removed", () =>
        {
            int exhibits = f.S.Gallery.Exhibits.Count;
            using (var forgot = new ForgotPinForm(f.S))
            {
                Show(forgot);
                SetText(forgot, "_answer", "Canon");
                Click(forgot, "Show PIN");
                bool wrong = LabelText(forgot, "_error").StartsWith("That answer doesn't match");
                SetText(forgot, "_answer", "Nikon"); Click(forgot, "Show PIN");
                SetText(forgot, "_answer", "Leica"); Click(forgot, "Show PIN");
                bool locked = !Get<PillButton>(forgot, "_show").Enabled && LabelText(forgot, "_error").StartsWith("Too many wrong answers");
                if (!wrong || !locked) return false;
            }
            f.Clock.Advance(61);
            using var ok = new ForgotPinForm(f.S);
            Show(ok);
            Pump(700);
            SetText(ok, "_answer", "  pentax   k1000 ");
            Click(ok, "Show PIN");
            return LabelText(ok, "_result") == "Your PIN is 1234." && f.S.Gallery.Exhibits.Count == exhibits && f.S.IsPinSetUp;
        });

        Check("Moving or deleting the original after import: the exhibit still shows the photo", () =>
        {
            string original = f.Image("moveme.jpg", 900, 600);
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, street, [original]);
            Photo p = street.Photos.Last();
            File.Move(original, original + ".moved");
            File.Delete(original + ".moved");
            return !f.S.IsMissing(p) && File.Exists(p.FilePath);
        });

        Check("Import the same photo into two exhibits: only one copy in Photos", () =>
        {
            string original = f.Image("shared.jpg", 900, 600);
            var golden = f.S.Gallery.Exhibits.First(e => e.Name == "Golden hour");
            int before = Directory.GetFiles(f.Paths.PhotosFolder).Length;
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, street, [original]);
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, golden, [original]);
            return Directory.GetFiles(f.Paths.PhotosFolder).Length == before + 1
                && street.Photos.Last().FilePath == golden.Photos.Last().FilePath;
        });

        Check("A batch with one corrupt file is cancelled and no new copies remain", () =>
        {
            int before = Directory.GetFiles(f.Paths.PhotosFolder).Length;
            int photos = street.Photos.Count;
            string bad = Path.Combine(f.Originals, "broken.jpg");
            File.WriteAllBytes(bad, [1, 2, 3, 4, 5, 6]);
            Expect("Add 3 photos", d => Click(d, "Add photos"));
            Expect("broken.jpg", d => Click(d, "OK"));
            bool added = PhotoFlows.ImportPhotos(main, f.S, street, [f.Image("ok1.jpg", 400, 300), f.Image("ok2.jpg", 400, 300), bad]);
            return !added && street.Photos.Count == photos && Directory.GetFiles(f.Paths.PhotosFolder).Length == before
                && DialogLog.Last().Contains("Nothing from this batch was added");
        });

        Check("Delete a custom theme used by an exhibit (right-click chip): the exhibit shows Black", () =>
        {
            street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);
            using var editor = new ExhibitEditorForm(f.S, street);
            Show(editor);
            Expect("Delete the theme", d => Click(d, "Delete"));
            Call(editor, "DeleteTheme", "Monochrome");
            return f.S.ResolveTheme(street).IsFallback && street.ThemeName is null && Get<Label>(editor, "_themeNote").Visible;
        });

        Check("Delete pin.dat: the app asks for a new PIN and the gallery is still there", () =>
        {
            main.Close();
            File.Delete(f.Paths.PinFile);
            var s = f.Restart();
            bool ask = !s.IsPinSetUp && !f.Load.IsFirstLaunch && s.Gallery.Exhibits.Count >= 2;
            using var setup = new PinSetupForm(s, firstLaunch: f.Load.IsFirstLaunch);
            Show(setup);
            bool reassuring = AllText(setup).Contains("Your gallery is safe");
            SetText(setup, "_pin", "1234"); SetText(setup, "_confirm", "1234");
            SetText(setup, "_question", "First camera?"); SetText(setup, "_answer", "Pentax K1000");
            Click(setup, "Save PIN");
            main = f.NewMain();
            street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);
            return ask && reassuring && s.IsPinSetUp;
        });

        Check("Profile Security: change PIN with the wrong current PIN (refused), then the right one", () =>
        {
            using var dialog = new ChangePinDialog(f.S);
            Show(dialog);
            SetText(dialog, "_current", "9999"); SetText(dialog, "_new", "5678"); SetText(dialog, "_confirm", "5678");
            Click(dialog, "Change PIN");
            bool refused = LabelText(dialog, "_currentError").StartsWith("Wrong PIN") && dialog.DialogResult != DialogResult.OK;
            SetText(dialog, "_current", "1234");
            Expect("PIN was changed", d => Click(d, "OK"));
            Click(dialog, "Change PIN");
            f.S.SwitchToExhibitMode();
            bool newWorks = !f.S.SwitchToOwnerMode("1234").Succeeded && f.S.SwitchToOwnerMode("5678").Succeeded;
            f.S.ChangePin("5678", "1234");
            return refused && dialog.DialogResult == DialogResult.OK && newWorks;
        });

        Check("Rotate a sideways photo: shown upright everywhere, the copy stays byte-identical", () =>
        {
            Photo p = street.Photos[0];
            byte[] before = File.ReadAllBytes(p.FilePath);
            using var details = new PhotoDetailsForm(f.S, street, p);
            Show(details);
            Click(details, "↻  Rotate");
            var s = f.Restart();
            var q = s.Gallery.Exhibits.First(x => x.Id == street.Id).Photos.First(x => x.Id == p.Id);
            return q.Rotation == 90 && File.ReadAllBytes(p.FilePath).SequenceEqual(before);
        });
        main.Close();
        main = f.NewMain();
        street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);

        Check("Leave the Showcase idle for 2 minutes: it returns to Home", () =>
        {
            main.Navigate(PageKind.Profile);
            var sc = new ShowcaseForm(f.S, street, f.S.StartShowcase(street), f.Clock);
            Show(sc);
            f.Clock.Advance(119);
            Pump(1300);
            bool stillOpen = sc.Visible;
            f.Clock.Advance(2);
            // The idle check runs once a second; give it room on a busy PC.
            for (int waited = 0; sc.Visible && waited < 4000; waited += 100)
                Pump(100);
            return stillOpen && !sc.Visible && sc.Outcome == ShowcaseOutcome.TimedOut;
        });

        Check("Remove a photo and answer No: copy stays. Remove another and answer Yes: copy deleted, original kept", () =>
        {
            string o1 = f.Image("rm1.jpg", 500, 400), o2 = f.Image("rm2.jpg", 500, 400);
            Expect("Add 2 photos", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, street, [o1, o2]);
            Photo p1 = street.Photos[^2], p2 = street.Photos[^1];
            Expect("Also delete the copied photo", d => Click(d, "Keep it"));
            PhotoFlows.RemovePhotos(main, f.S, street, [p1]);
            Expect("Also delete the copied photo", d => Click(d, "Delete copy"));
            PhotoFlows.RemovePhotos(main, f.S, street, [p2]);
            return File.Exists(p1.FilePath) && !File.Exists(p2.FilePath) && File.Exists(o1) && File.Exists(o2)
                && !street.Photos.Contains(p1) && !street.Photos.Contains(p2);
        });

        Check("Removal question defaults to No (Enter and Esc keep the copy)", () =>
        {
            string o = f.Image("rm3.jpg", 500, 400);
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, street, [o]);
            Photo p = street.Photos[^1];
            Expect("Also delete the copied photo", d => { Key(d, Keys.Enter); });
            PhotoFlows.RemovePhotos(main, f.S, street, [p]);
            return File.Exists(p.FilePath);
        });

        Check("The copy in Photos matches the original (size and SHA-256)", () =>
        {
            string o = f.Image("hash.jpg", 1234, 777);
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, street, [o]);
            Photo p = street.Photos[^1];
            return new FileInfo(o).Length == new FileInfo(p.FilePath).Length && PhotoStore.ComputeHash(o) == PhotoStore.ComputeHash(p.FilePath);
        });

        Check("Add the same photo under a different file name to one exhibit: rejected", () =>
        {
            string o = street.Photos[^1].FilePath;
            string renamed = Path.Combine(f.Originals, "renamed-copy.jpg");
            File.Copy(o, renamed, overwrite: true);
            int count = street.Photos.Count;
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            Expect("already in this exhibit", d => Click(d, "OK"));
            PhotoFlows.ImportPhotos(main, f.S, street, [renamed]);
            return street.Photos.Count == count;
        });

        Check("gallery.dat is not readable as plain text", () =>
        {
            string text = Encoding.UTF8.GetString(File.ReadAllBytes(f.Paths.GalleryFile));
            return !text.Contains("Street at midnight") && !text.Contains("exhibits") && !text.TrimStart().StartsWith('{');
        });

        Check("Right-click Delete exhibit: confirms, then asks about copies (default No); originals untouched", () =>
        {
            var doomed = f.S.CreateExhibit("Doomed");
            string o = f.Image("doomed.jpg", 640, 480);
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, doomed, [o]);
            string copy = doomed.Photos[0].FilePath;
            main.Navigate(PageKind.Home);
            Pump();
            var card = Cards(main).Single(c => c.Summary.Exhibit == doomed);
            Expect("Delete 'Doomed'? The exhibit and its hearts will be removed.", d => Click(d, "Delete"));
            Expect("Also delete its photo copies from this computer? Your original files are not affected.", d => Key(d, Keys.Escape));
            card.ContextMenuStrip!.Items[0].PerformClick();
            Pump();
            return !f.S.Gallery.Exhibits.Contains(doomed) && File.Exists(copy) && File.Exists(o);
        });

        Check("Try to add a .gif or .heic file: 'Only JPG and PNG photos are supported.'", () =>
        {
            string gif = Path.Combine(f.Originals, "anim.gif");
            string heic = Path.Combine(f.Originals, "phone.heic");
            File.WriteAllBytes(gif, [1]);
            File.WriteAllBytes(heic, [1]);
            Expect(RuleMessages.UnsupportedImage, d => Click(d, "OK"));
            Expect(RuleMessages.UnsupportedImage, d => Click(d, "OK"));
            int count = street.Photos.Count;
            PhotoFlows.ImportPhotos(main, f.S, street, [gif]);
            PhotoFlows.ImportPhotos(main, f.S, street, [heic]);
            return street.Photos.Count == count;
        });

        Check("Add the same file twice to one exhibit: the second add is rejected", () =>
        {
            string o = f.Image("twice.jpg", 640, 480);
            int count = street.Photos.Count;
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, street, [o]);
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            Expect("already in this exhibit", d => Click(d, "OK"));
            PhotoFlows.ImportPhotos(main, f.S, street, [o]);
            return street.Photos.Count == count + 1;
        });

        Check("Exhibit cards show the most common tags across their photos", () =>
        {
            foreach (var p in street.Photos.Take(3)) f.S.AddPhotoTag(p, "night");
            f.S.AddPhotoTag(street.Photos[0], "rain");
            main.Navigate(PageKind.Home);
            Pump();
            var tags = Cards(main).Single(c => c.Summary.Exhibit == street).Summary.TopTags;
            return tags.Count <= 3 && tags[0] == "night";
        });

        Check("Profile: name, specialties, email, link and website are kept after a restart", () =>
        {
            Expect("Edit profile", d => { SetText(d, "_name", "Maya Santos"); SetText(d, "_specialties", "Street, Portrait, Night"); Click(d, "Save"); });
            main.Navigate(PageKind.Profile);
            Pump();
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            Call(profile, "EditProfile");
            SetText(profile, "_email", "maya@email.com");
            SetText(profile, "_social", "instagram.com/mayasantos");
            SetText(profile, "_website", "mayasantos.photo");
            foreach (string field in new[] { "_email", "_social", "_website" })
                Leave(Get<TextBox>(profile, field));
            var p = f.Restart().Gallery.Profile;
            return p.IsSaved && p.Name == "Maya Santos" && p.Specialties.SequenceEqual(["Street", "Portrait", "Night"])
                && p.Email == "maya@email.com" && p.SocialLink == "instagram.com/mayasantos" && p.Website == "mayasantos.photo";
        });

        Check("Profile: a bad email and a bad link show their messages and are not saved", () =>
        {
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            SetText(profile, "_email", "maya");
            Leave(Get<TextBox>(profile, "_email"));
            SetText(profile, "_website", "not a link");
            Leave(Get<TextBox>(profile, "_website"));
            bool shown = LabelText(profile, Fields.Email) == RuleMessages.EmailInvalid && LabelText(profile, Fields.Website) == RuleMessages.WebsiteInvalid;
            var p = f.Restart().Gallery.Profile;
            return shown && p.Email == "maya@email.com" && p.Website == "mayasantos.photo";
        });
        main.Close();
        main = f.NewMain();
        street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);

        Check("Profile QR code points at the social link; clearing the link shows the disabled message", () =>
        {
            main.Navigate(PageKind.Profile);
            Pump();
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            bool hasQr = Get<PictureBox>(profile, "_qr").Image is not null && Get<PillButton>(profile, "_saveQr").Enabled;
            SetText(profile, "_social", "");
            Leave(Get<TextBox>(profile, "_social"));
            Pump();
            bool disabled = Get<Label>(profile, "_qrNote").Text == "Add a social media link to create a QR code"
                && !Get<PillButton>(profile, "_generateQr").Enabled && !Get<PillButton>(profile, "_saveQr").Enabled;
            f.S.SetProfileSocialLink("instagram.com/mayasantos");
            return hasQr && disabled && f.S.Gallery.Profile.SocialLinkUrl == "https://instagram.com/mayasantos";
        });

        Check("'Show contact details' off: email and website are hidden on the contact card", () =>
        {
            f.S.SetShowContactDetails(false);
            var off = new ContactCardView(f.S.Gallery.Profile, f.S.Gallery.Settings, Color.Black, () => { }, () => { });
            string offText = AllText(off);
            f.S.SetShowContactDetails(true);
            var on = new ContactCardView(f.S.Gallery.Profile, f.S.Gallery.Settings, Color.Black, () => { }, () => { });
            string onText = AllText(on);
            return !offText.Contains("maya@email.com") && !offText.Contains("mayasantos.photo") && offText.Contains("instagram.com/mayasantos")
                && onText.Contains("maya@email.com") && onText.Contains("mayasantos.photo");
        });

        Check("Showcase runs to the end: contact card (if on), then Most loved", () =>
        {
            using var sc = new ShowcaseForm(f.S, street, f.S.StartShowcase(street));
            Show(sc);
            int n = f.S.StartShowcase(street).Count;
            for (int i = 0; i < n; i++)
                Key(sc, Keys.Right);
            bool card = Get<Control>(sc, "_stage") is ContactCardView;
            Key(sc, Keys.Right);
            bool loved = Get<Control>(sc, "_stage") is MostLovedView;
            return card && loved;
        });

        Check("Profile stats update after adding and hearting a photo", () =>
        {
            main.Navigate(PageKind.Profile);
            Pump();
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            string Stat(string field) => Get<Label>(Get<object>(profile, field), "_value").Text;
            int photos = int.Parse(Stat("_photos")), hearts = int.Parse(Stat("_hearts"));
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, street, [f.Image("stat.jpg", 600, 450)]);
            f.S.SwitchToExhibitMode();
            f.Clock.Advance(4);
            f.S.AddHeart(street.Photos[^1]);
            Assert(f.S.SwitchToOwnerMode("1234").Succeeded);
            Pump();
            return int.Parse(Stat("_photos")) == photos + 1 && int.Parse(Stat("_hearts")) == hearts + 1;
        });

        Check("Profile stats in Exhibit mode: a mostly-missing exhibit and missing photos' hearts are not counted", () =>
        {
            var sparse = f.S.CreateExhibit("Mostly missing");
            Expect("Add 3 photos", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, sparse, [f.Image("m1.jpg", 400, 300), f.Image("m2.jpg", 400, 300), f.Image("m3.jpg", 400, 300)]);
            f.S.SwitchToExhibitMode();
            f.Clock.Advance(4);
            f.S.AddHeart(sparse.Photos[2]);
            Assert(f.S.SwitchToOwnerMode("1234").Succeeded);
            File.Delete(sparse.Photos[0].FilePath);
            File.Delete(sparse.Photos[1].FilePath);
            var owner = f.S.GetStats();
            f.S.SwitchToExhibitMode();
            main.Navigate(PageKind.Profile);
            Pump();
            var visitor = f.S.GetStats();
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            string shownExhibits = Get<Label>(Get<object>(profile, "_exhibits"), "_value").Text;
            Assert(f.S.SwitchToOwnerMode("1234").Succeeded);
            int missingElsewhere = f.S.Gallery.Exhibits.Where(e => e != sparse).SelectMany(e => e.Photos).Count(f.S.IsMissing);
            return visitor.Exhibits == owner.Exhibits - 1 && shownExhibits == visitor.Exhibits.ToString()
                && visitor.Photos == owner.Photos - 3 - missingElsewhere;
        });

        Check("Most loved auto-advances every 5 s, and pause/play works", () =>
        {
            using var sc = new ShowcaseForm(f.S, street, f.S.StartShowcase(street));
            Show(sc);
            Call(sc, "ShowMostLoved");
            var view = (MostLovedView)Get<Control>(sc, "_stage");
            var timer = Get<System.Windows.Forms.Timer>(view, "_auto");
            bool running = timer.Enabled && timer.Interval == 5000 && Get<Label>(view, "_position").Text.StartsWith("Auto-advance every 5 s");
            Key(sc, Keys.Space);
            bool paused = !timer.Enabled && Get<Label>(view, "_position").Text.StartsWith("Paused");
            Key(sc, Keys.Space);
            return running && paused && timer.Enabled;
        });

        Check("Most loved with nothing hearted shows the empty message", () =>
        {
            var fresh = f.S.CreateExhibit("Unloved");
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, fresh, [f.Image("unloved.jpg", 400, 300)]);
            var view = new MostLovedView(f.S.GetMostLoved(fresh), _ => fresh.Name, Color.Blue, () => { });
            return AllText(view).Contains(MostLovedResult.EmptyMessage);
        });

        Check("Photo viewer: Esc closes, arrows move, no zoom controls", () =>
        {
            var photos = f.S.VisiblePhotos(street);
            using var viewer = new PhotoViewerForm(street.Name, photos, 0, f.S.IsMissing);
            Show(viewer);
            var player = Get<SlideshowPlayer<Photo>>(viewer, "_player");
            Key(viewer, Keys.Right);
            bool moved = player.Index == 1;
            Key(viewer, Keys.Left);
            Key(viewer, Keys.Left);
            bool wrapped = player.Index == photos.Count - 1;
            Key(viewer, Keys.Escape);
            return moved && wrapped && !viewer.Visible && viewer.Controls.Count == 0;
        });

        Check("Photo details: F opens the full-screen viewer", () =>
        {
            using var details = new PhotoDetailsForm(f.S, street, street.Photos[0]);
            Show(details);
            Get<Control>(details, "_preview").Focus();
            bool opened = false;
            Expect("", d => { }); // placeholder so responder doesn't close the viewer (it isn't a DialogForm anyway)
            Script.Clear();
            var t = new System.Windows.Forms.Timer { Interval = 300 };
            t.Tick += (_, _) =>
            {
                var v = Application.OpenForms.OfType<PhotoViewerForm>().FirstOrDefault();
                if (v is not null) { opened = true; v.Close(); t.Stop(); }
            };
            t.Start();
            Key(details, Keys.F);
            t.Dispose();
            return opened || DialogLog.Last().Contains("Photo viewer") || DialogLog.Any(l => l.EndsWith("/ Photo viewer"));
        });

        // ---------- Changes list (Phase 7): layout and the visitor view ----------

        Check("Home cards: same width, rows fill the page edge to edge, and the count per row doesn't change when the list scrolls", () =>
        {
            main.Navigate(PageKind.Home);
            Pump();
            var home = Page<HomePage>(main, PageKind.Home);
            var panel = Get<Panel>(home, "_cards");
            (int PerRow, int Width, int Right) Measure()
            {
                var cards = Cards(main);
                int perRow = cards.Count(c => c.Top == cards[0].Top);
                int right = cards.Take(perRow).Max(c => c.Right);
                return (perRow, cards[0].Width, right);
            }
            var before = Measure();
            for (int i = 0; i < 12; i++) f.S.CreateExhibit($"Filler {i}");
            Pump(300);
            var after = Measure();
            bool sameWidth = Cards(main).All(c => c.Width == after.Width);
            bool fills = Math.Abs(after.Right - panel.ClientSize.Width) <= 3;
            foreach (var e in f.S.Gallery.Exhibits.Where(e => e.Name.StartsWith("Filler")).ToList()) f.S.DeleteExhibit(e);
            return before.PerRow == after.PerRow && sameWidth && fills;
        });

        Check("Exhibit mode Home strip: only name, avatar, links and QR (no View profile, no specialties); Scan QR opens it full screen", () =>
        {
            f.S.SwitchToExhibitMode();
            main.Navigate(PageKind.Home);
            Pump();
            var home = Page<HomePage>(main, PageKind.Home);
            object strip = Get<object>(home, "_strip");
            bool basics = !Get<PillButton>(strip, "_view").Visible && !Get<FlowLayoutPanel>(strip, "_chips").Visible
                && Get<PictureBox>(strip, "_qr").Visible && Get<PictureBox>(strip, "_qr").Image is not null
                && Get<FlowLayoutPanel>(strip, "_links").Controls.OfType<LinkLabel>().Any(l => l.Text.Contains("instagram.com/mayasantos"));
            bool bigger = Get<Label>(strip, "_name").Font.Size >= Fonts.Display.Size;
            Expect("Scan QR", d => d.Close());
            Get<PillButton>(strip, "_scan").PerformClick();
            Pump();
            bool scanned = DialogLog.Any(l => l.Contains("Scan QR"));
            Assert(f.S.SwitchToOwnerMode("1234").Succeeded);
            Pump();
            bool ownerBack = Get<PillButton>(strip, "_view").Visible && !Get<PictureBox>(strip, "_qr").Visible;
            return basics && bigger && scanned && ownerBack;
        });

        Check("Exhibit mode Profile: About and contact show as plain text (no input boxes); Scan QR is there", () =>
        {
            f.S.SwitchToExhibitMode();
            main.Navigate(PageKind.Profile);
            Pump();
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            bool noBoxes = new[] { "_bio", "_email", "_social", "_website" }.All(n => !Get<TextBox>(profile, n).Visible && Get<TextBox>(profile, n).ReadOnly);
            bool text = Get<Label>(profile, "_socialView").Visible && Get<Label>(profile, "_socialView").Text == "instagram.com/mayasantos";
            bool scan = Get<PillButton>(profile, "_scanQr").Visible && !Get<PillButton>(profile, "_generateQr").Visible;
            Assert(f.S.SwitchToOwnerMode("1234").Succeeded);
            Pump();
            bool ownerBoxes = Get<TextBox>(profile, "_email").Visible && !Get<Label>(profile, "_emailView").Visible && !Get<PillButton>(profile, "_scanQr").Visible;
            return noBoxes && text && scan && ownerBoxes;
        });

        // ---------- Changes list (Phase 8): Settings ----------

        Check("Settings replaces the sidebar dark mode switch; it shows Appearance, Showcase, Security and the version", () =>
        {
            Panel sidebar = main.Controls.OfType<Panel>().First(p => p.Dock == DockStyle.Left && p.Width > 100);
            bool noSidebarSwitch = !Descendants(sidebar).OfType<ToggleSwitch>().Any()
                && Descendants(sidebar).OfType<NavItem>().Any(n => n.Text == "Settings");
            main.Navigate(PageKind.Settings);
            Pump();
            var settings = Page<SettingsPage>(main, PageKind.Settings);
            string text = AllText(settings);
            bool sections = text.Contains("Appearance") && text.Contains("UI scale") && text.Contains("Animations")
                && Get<CardPanel>(settings, "_showcaseCard").Visible && Get<CardPanel>(settings, "_securityCard").Visible;
            bool version = text.Contains("Version " + AppInfo.Version);
            bool notOnProfile = !AllText(Page<ProfilePage>(main, PageKind.Profile)).Contains("Change PIN");
            return noSidebarSwitch && sections && version && notOnProfile && main.CurrentPage == PageKind.Settings;
        });

        Check("Changing the UI scale saves it and rebuilds the window at the new size", () =>
        {
            main.Navigate(PageKind.Settings);
            Pump();
            var settings = Page<SettingsPage>(main, PageKind.Settings);
            int sidebarBefore = Descendants(main).OfType<NavItem>().First().Height;
            Get<SegmentedControl>(settings, "_uiScale").RequestSelection(3); // 130%
            Pump(300);
            bool restarted = main.RestartRequested && !main.Visible && Math.Abs(UiScale.Factor - 1.3f) < 0.01f;
            bool saved = f.Restart().Gallery.Settings.UiScalePercent == 130;
            var bigger = new MainForm(f.S, showWelcome: false, startPage: PageKind.Settings);
            Show(bigger);
            bool onSettings = bigger.CurrentPage == PageKind.Settings;
            bool scaled = Descendants(bigger).OfType<NavItem>().First().Height >= sidebarBefore * 1.25;
            f.S.SetUiScale(100);
            Pump(300);
            bigger.Close();
            UiScale.Set(100);
            main = f.NewMain();
            return restarted && saved && onSettings && scaled;
        });

        Check("Animations switch is saved", () =>
        {
            main.Navigate(PageKind.Settings);
            Pump();
            Get<ToggleSwitch>(Page<SettingsPage>(main, PageKind.Settings), "_animations").Checked = false;
            Pump();
            bool off = !f.Restart().Gallery.Settings.AnimationsEnabled;
            f.S.SetAnimationsEnabled(true);
            main.Close();
            main = f.NewMain();
            return off;
        });

        // ---------- Changes list (Phase 9): Best work, photo in Edit profile, cropping ----------

        Check("Profile shows Best work: the most-hearted photos across all exhibits, and a tile opens the viewer", () =>
        {
            main.Navigate(PageKind.Profile);
            Pump();
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            var grid = Get<BestWorkGrid>(profile, "_bestWork");
            var items = Get<IReadOnlyList<BestWorkItem>>(profile, "_bestItems");
            bool ordered = items.Count > 0 && items.Zip(items.Skip(1)).All(pair => pair.First.Photo.Hearts.Count >= pair.Second.Photo.Hearts.Count)
                && items.Count == f.S.GetBestWork().Count && grid.Visible && !Get<Label>(profile, "_bestEmpty").Visible;
            Expect("Photo viewer", d => d.Close());
            Call(profile, "OpenBestWork", 0);
            return ordered && DialogLog.Any(l => l.Contains("Photo viewer"));
        });

        Check("Change photo is in Edit profile (not on the Profile page); cropping saves just the chosen square", () =>
        {
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            bool notOnPage = !AllText(profile).Contains("Change photo");
            string photo = f.Image("portrait-crop.png", 800, 600);
            using var dialog = new EditProfileDialog(f.S);
            Show(dialog);
            bool inDialog = AllText(dialog).Contains("Change photo");
            using var crop = new CropDialog(Image.FromFile(photo));
            Show(crop);
            RectangleF region = crop.CropRegion;
            bool square = Math.Abs(region.Width * 800 - region.Height * 600) < 1 && Math.Abs(region.Height - 1f) < 0.001f;
            f.S.SetAvatarCropped(photo, region);
            Pump();
            string? avatar = f.S.Gallery.Profile.AvatarPath;
            bool saved = avatar is not null && avatar.StartsWith(f.Paths.ProfileFolder) && File.Exists(avatar) && File.Exists(photo);
            using var again = new EditProfileDialog(f.S);
            Show(again);
            bool removable = Get<PillButton>(again, "_removePhoto").Visible;
            return notOnPage && inDialog && square && saved && removable;
        });

        // ---------- Changes list (Phase 10): Showcase everything, attract loop, PIN to close ----------

        Check("Sidebar Showcase plays every exhibit's photos (not just one), then Most loved across all exhibits", () =>
        {
            var everything = f.S.StartShowcaseAll();
            int expected = f.S.VisibleExhibits.Sum(e => f.S.VisiblePhotos(e).Count(p => !f.S.IsMissing(p)));
            int exhibitsInRun = everything.Items.Select(p => f.S.FindExhibitOf(p)).Distinct().Count();
            using var sc = new ShowcaseForm(f.S, null, everything, f.Clock);
            Show(sc);
            for (int i = 0; i < everything.Count; i++)
                Key(sc, Keys.Right);
            bool card = Get<Control>(sc, "_stage") is ContactCardView;
            Key(sc, Keys.Right);
            var view = Get<Control>(sc, "_stage") as MostLovedView;
            bool lovedAll = view is not null && AllText(view).Contains("across all exhibits");
            return everything.Count == expected && exhibitsInRun >= 2 && card && lovedAll;
        });

        Check("Exhibit mode attract loop: two idle minutes start a self-playing Showcase everything; a key press takes over", () =>
        {
            main.Close();
            var kiosk = new MainForm(f.S, showWelcome: false, startPage: PageKind.Home, clock: f.Clock);
            Show(kiosk);
            f.S.SwitchToExhibitMode();
            ShowcaseForm? started = null;
            bool autoplaying = false, advanced = false, tookOver = false;
            Expect("Unarchived - Showcase", form =>
            {
                var sc = (ShowcaseForm)form;
                started = sc;
                autoplaying = sc.IsAutoplaying && !sc.OnStartScreen; // the attract loop skips the start screen
                var slides = Get<SlidesView>(sc, "_slides");
                int before = slides.Player.Index;
                Call(sc, "AutoplayStep");
                advanced = slides.Player.Index == before + 1;
                // A visitor presses a key: a real key message, so it goes through the message loop.
                PostMessage(sc.Handle, 0x0100, (IntPtr)Keys.Right, IntPtr.Zero);
                Pump(300);
                tookOver = !sc.IsAutoplaying;
                sc.Close();
            });
            f.Clock.Advance(119);
            Pump(1300);
            bool notYet = started is null;
            f.Clock.Advance(2);
            Pump(2000);
            Assert(f.S.SwitchToOwnerMode("1234").Succeeded);
            kiosk.Close();
            main = f.NewMain();
            DialogLog.Add($"    attract: notYet={notYet} started={started is not null} autoplaying={autoplaying} advanced={advanced} tookOver={tookOver}");
            return notYet && started is not null && autoplaying && advanced && tookOver;
        });

        Check("Attract loop stays off in Owner mode and when turned off in Settings", () =>
        {
            main.Close();
            var kiosk = new MainForm(f.S, showWelcome: false, startPage: PageKind.Home, clock: f.Clock);
            Show(kiosk);
            f.Clock.Advance(300);
            Pump(1300);
            bool ownerQuiet = !Application.OpenForms.OfType<ShowcaseForm>().Any();
            f.S.SetAttractLoopEnabled(false);
            f.S.SwitchToExhibitMode();
            f.Clock.Advance(300);
            Pump(1300);
            bool offQuiet = !Application.OpenForms.OfType<ShowcaseForm>().Any();
            foreach (var sc in Application.OpenForms.OfType<ShowcaseForm>().ToList()) sc.Close();
            Assert(f.S.SwitchToOwnerMode("1234").Succeeded);
            f.S.SetAttractLoopEnabled(true);
            kiosk.Close();
            main = f.NewMain();
            return ownerQuiet && offQuiet;
        });

        Check("Exhibit mode: closing the window asks for the PIN; Cancel keeps it open, the right PIN closes it", () =>
        {
            const int WmSysCommand = 0x0112, ScClose = 0xF060;
            f.S.SwitchToExhibitMode();
            Pump();
            bool noMinimize = !main.MinimizeBox;
            Expect("Close Unarchived", d => Click(d, "Cancel"));
            SendMessage(main.Handle, WmSysCommand, (IntPtr)ScClose, IntPtr.Zero);
            Pump();
            bool stillOpen = main.Visible && !main.IsDisposed;
            Expect("Close Unarchived", d => { SetText(d, "_pin", "1234"); Click(d, "Close app"); });
            SendMessage(main.Handle, WmSysCommand, (IntPtr)ScClose, IntPtr.Zero);
            Pump();
            bool closed = main.IsDisposed || !main.Visible;
            main = f.NewMain();
            bool ownerCloses = main.MinimizeBox;
            return noMinimize && stillOpen && closed && ownerCloses;
        });

        // ---------- Changes list (Phase 11): camera settings from EXIF ----------

        Check("Importing a camera JPEG fills its camera settings; Fill from photo restores cleared ones", () =>
        {
            street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);
            string jpeg = CameraJpeg(Path.Combine(f.Originals, "from-camera.jpg"));
            Expect("Add 1 photo", d => Click(d, "Add photos"));
            PhotoFlows.ImportPhotos(main, f.S, street, [jpeg]);
            Photo p = street.Photos[^1];
            using (var details = new PhotoDetailsForm(f.S, street, p))
            {
                Show(details);
                bool shown = Get<TextBox>(details, "_aperture").Text == "f/1.8" && Get<TextBox>(details, "_iso").Text == "800"
                    && Get<TextBox>(details, "_shutter").Text == "1/60s" && Get<TextBox>(details, "_focal").Text == "35mm";
                f.S.SetPhotoCamera(p, "f/2", "", "", "");
                SetText(details, "_aperture", "f/2");
                SetText(details, "_iso", "");
                SetText(details, "_shutter", "");
                SetText(details, "_focal", "");
                Click(details, "Fill from photo");
                bool filled = Get<TextBox>(details, "_aperture").Text == "f/2" && Get<TextBox>(details, "_iso").Text == "800"
                    && Get<TextBox>(details, "_focal").Text == "35mm" && Get<Label>(details, "_cameraNote").Text == "Filled 3 settings from the photo.";
                if (!shown || !filled) return false;
            }
            return f.Restart().Gallery.Exhibits.SelectMany(e => e.Photos).First(x => x.Id == street.Photos[^1].Id).Camera.Summary() == "f/2 | ISO 800 | 1/60s | 35mm";
        });
        main.Close();
        main = f.NewMain();
        street = f.S.Gallery.Exhibits.First(x => x.Id == street.Id);

        // ---------- Changes list (Phase 12): animations ----------

        Check("Animations: pages cross-fade and clean up after themselves; with Animations off, changes are instant", () =>
        {
            Motion.SystemOverride = true; // don't depend on this PC's Windows animation setting
            try
            {
                var content = Get<Panel>(main, "_content");
                bool Fading() => content.Controls.Cast<Control>().Any(c => c.GetType().Name == "FadeOverlay");

                f.S.SetAnimationsEnabled(true);
                Pump();
                main.Navigate(PageKind.Home);
                Pump(400);
                main.Navigate(PageKind.Profile);
                bool fadedIn = Fading();
                Pump(500);
                bool cleaned = !Fading() && main.CurrentPage == PageKind.Profile;

                main.Navigate(PageKind.Settings);
                Pump();
                Get<ToggleSwitch>(Page<SettingsPage>(main, PageKind.Settings), "_animations").Checked = false;
                Pump();
                bool off = !Motion.Enabled && !f.S.Gallery.Settings.AnimationsEnabled;
                main.Navigate(PageKind.Home);
                bool instant = !Fading();
                f.S.SetAnimationsEnabled(true);
                Pump();
                return fadedIn && cleaned && off && instant && Motion.Enabled;
            }
            finally
            {
                Motion.SystemOverride = null;
            }
        });

        main.Close();

        // ---------- Phase 14: speed with large exhibits ----------

        f.S.SwitchToOwnerMode("1234");
        Exhibit big = f.S.CreateExhibit("Big exhibit");
        var bigFiles = Enumerable.Range(0, 60).Select(i => LargeJpeg(Path.Combine(f.Originals, $"big-{i:00}.jpg"), i)).ToList();

        Check("Large exhibit (60 photos): every photo gets a saved preview at import; older ones are backfilled", () =>
        {
            f.S.ImportPhotos(big, bigFiles.Select(p => new PhotoImport(p, PhotoType.Landscape)).ToList());
            bool all = big.Photos.Count == 60 && big.Photos.All(p => f.S.Thumbnails.HasCurrent(p.FilePath));
            bool inOrder = big.Photos.Select(p => p.Title).SequenceEqual(bigFiles.Select(Path.GetFileNameWithoutExtension));
            foreach (Photo p in big.Photos.Take(10))
                File.Delete(f.S.Thumbnails.PathFor(p.FilePath)!);
            int made = f.S.Thumbnails.Backfill(f.S.PhotoCopyPaths());
            return all && inOrder && made == 10 && big.Photos.All(p => f.S.Thumbnails.HasCurrent(p.FilePath));
        });

        Check("Large exhibit: the editor opens quickly and fills in the photos in the background", () =>
        {
            foreach (Photo p in big.Photos)
                ImageCache.Forget(p.FilePath);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            using var editor = new ExhibitEditorForm(f.S, big);
            Show(editor);
            long openMs = timer.ElapsedMilliseconds;
            // Off-screen windows get no paint messages, so ask the grid to paint itself, as the screen would.
            var grid = Get<PhotoGrid>(editor, "_grid");
            using (var canvas = new Bitmap(grid.Width, Math.Min(grid.Height, 900)))
                grid.DrawToBitmap(canvas, new Rectangle(0, 0, canvas.Width, canvas.Height));
            var visible = big.Photos.Take(8).ToList();
            bool filled = WaitFor(() => visible.All(p => ImageCache.IsCached(p.FilePath, ImageCache.Thumbnail)), 4000);
            editor.Close();
            Console.WriteLine($"      editor opened in {openMs} ms");
            return openMs < 1500 && filled;
        });

        Check("Showcase loads the next and previous photos ahead of time", () =>
        {
            var player = f.S.StartShowcase(big);
            using var sc = new ShowcaseForm(f.S, big, player);
            Show(sc);
            var slides = Get<SlidesView>(sc, "_slides");
            Photo Neighbor(int step) => player.Items[(player.Index + step + player.Count) % player.Count];
            bool ahead = WaitFor(() => ImageCache.IsCached(Neighbor(1).FilePath, ImageCache.Display)
                && ImageCache.IsCached(Neighbor(-1).FilePath, ImageCache.Display), 4000);
            slides.Next();
            bool aheadAgain = WaitFor(() => ImageCache.IsCached(Neighbor(1).FilePath, ImageCache.Display), 4000);
            sc.Close();
            return ahead && aheadAgain;
        });

        // ---------- Phase 15: stricter link checks ----------

        main = f.NewMain();
        Check("Profile links: a made-up website or a non-profile social link says what to fix and isn't saved", () =>
        {
            main.Navigate(PageKind.Profile);
            Pump();
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            SetText(profile, "_website", "asdfgh.qwerty");
            Leave(Get<TextBox>(profile, "_website"));
            SetText(profile, "_social", "instagram.com");
            Leave(Get<TextBox>(profile, "_social"));
            bool notProfile = LabelText(profile, Fields.SocialLink) == RuleMessages.SocialLinkNotProfile("Instagram", "instagram.com/yourname");
            SetText(profile, "_social", "google.com/maya");
            Leave(Get<TextBox>(profile, "_social"));
            bool shown = notProfile && LabelText(profile, Fields.Website) == RuleMessages.WebsiteInvalid
                && LabelText(profile, Fields.SocialLink) == RuleMessages.SocialLinkUnknownSite;
            var p = f.Restart().Gallery.Profile;
            return shown && p.Website == "mayasantos.photo" && p.SocialLink == "instagram.com/mayasantos";
        });
        main.Close();

        Check("Profile: links saved under the old rules still load, are flagged, and fixing one clears its flag", () =>
        {
            // Put back links the old rules allowed, as an older save file would have them.
            Call(f.S.Gallery.Profile, "RestoreSavedLinks", "lol.x", "asdf.qwerty");
            string bio = f.S.Gallery.Profile.Bio;
            f.S.SetProfileBio(bio + "."); // any saved change writes the profile, links included
            f.S.SetProfileBio(bio);
            var s = f.Restart();
            bool loaded = s.Gallery.Profile.SocialLink == "lol.x" && s.Gallery.Profile.Website == "asdf.qwerty";
            main = f.NewMain();
            main.Navigate(PageKind.Profile);
            Pump();
            var profile = Page<ProfilePage>(main, PageKind.Profile);
            bool flagged = LabelText(profile, Fields.SocialLink) == RuleMessages.SocialLinkInvalid
                && LabelText(profile, Fields.Website) == RuleMessages.WebsiteInvalid;
            SetText(profile, "_website", "mayasantos.photo");
            Leave(Get<TextBox>(profile, "_website"));
            SetText(profile, "_social", "instagram.com/mayasantos");
            Leave(Get<TextBox>(profile, "_social"));
            bool cleared = LabelText(profile, Fields.Website) == "" && LabelText(profile, Fields.SocialLink) == "";
            main.Close();
            var p = f.Restart().Gallery.Profile;
            return loaded && flagged && cleared && p.Website == "mayasantos.photo" && p.SocialLink == "instagram.com/mayasantos";
        });

        // ---------- Phase 16: same type for all / choose for each ----------

        main = f.NewMain();
        Exhibit typed = f.S.CreateExhibit("Types");
        Check("Add photos: \"Same type for all\" is the default and gives every photo the chosen type", () =>
        {
            var files = new[] { f.Image("t1.jpg", 800, 600), f.Image("t2.jpg", 640, 480), f.Image("t3.jpg", 900, 600) };
            bool sameFirst = false;
            Expect("Add 3 photos", d =>
            {
                var t = (ImportTypeDialog)d;
                sameFirst = !t.ChoosingEach && Descendants(d).OfType<TypeChoiceList>().All(l => !l.Visible);
                t.SameType = PhotoType.Portrait;
                Click(d, "Add photos");
            });
            bool added = PhotoFlows.ImportPhotos(main, f.S, typed, files);
            return added && sameFirst && typed.Photos.Count == 3 && typed.Photos.All(p => p.Type == PhotoType.Portrait);
        });

        Check("Add photos: \"Choose for each\" starts from the shared type, keeps each choice, and switching back uses one type again", () =>
        {
            var files = new[] { f.Image("e1.jpg", 800, 600), f.Image("e2.jpg", 640, 480), f.Image("e3.jpg", 900, 600) };
            IReadOnlyList<PhotoType>? before = null, after = null, back = null;
            Expect("Add 3 photos", d =>
            {
                var t = (ImportTypeDialog)d;
                t.SameType = PhotoType.Street;
                t.ChooseEach(true);
                before = t.Imports.Select(i => i.Type).ToList();
                t.SetType(0, PhotoType.Landscape);
                t.SetType(2, PhotoType.Portrait);
                after = t.Imports.Select(i => i.Type).ToList();
                t.ChooseEach(false);
                back = t.Imports.Select(i => i.Type).ToList();
                t.ChooseEach(true); // choices made one by one are kept
                Click(d, "Add photos");
            });
            bool added = PhotoFlows.ImportPhotos(main, f.S, typed, files);
            var types = typed.Photos.Skip(3).Select(p => p.Type).ToList();
            return added
                && before!.SequenceEqual([PhotoType.Street, PhotoType.Street, PhotoType.Street])
                && after!.SequenceEqual([PhotoType.Landscape, PhotoType.Street, PhotoType.Portrait])
                && back!.All(x => x == PhotoType.Street)
                && types.SequenceEqual([PhotoType.Landscape, PhotoType.Street, PhotoType.Portrait]);
        });

        Check("Add photos: a single photo has no toggle, just its type", () =>
        {
            bool noToggle = false;
            Expect("Add 1 photo", d =>
            {
                noToggle = !Descendants(d).OfType<SegmentedControl>().Any();
                ((ImportTypeDialog)d).SameType = PhotoType.Street;
                Click(d, "Add photos");
            });
            bool added = PhotoFlows.ImportPhotos(main, f.S, typed, [f.Image("single.jpg", 700, 500)]);
            return added && noToggle && typed.Photos[^1].Type == PhotoType.Street;
        });
        main.Close();

        // ---------- Phase 17: select several photos to remove ----------

        Check("Select photos: Select, click, Shift+click and Ctrl+A check photos; Esc leaves select mode, not the editor", () =>
        {
            typed = f.S.Gallery.Exhibits.First(x => x.Id == typed.Id);
            using var editor = new ExhibitEditorForm(f.S, typed);
            Show(editor);
            var grid = Get<PhotoGrid>(editor, "_grid");
            Click(editor, "Select");
            bool on = grid.SelectMode && Get<Label>(editor, "_photosLabel").Text.StartsWith("Click photos");
            grid.SetChecked(typed.Photos[1], true);
            grid.CheckRangeTo(typed.Photos[3]);
            bool range = grid.CheckedPhotos.SequenceEqual(typed.Photos.Skip(1).Take(3));
            bool label = Get<Label>(editor, "_photosLabel").Text == "3 photos selected" && Get<PillButton>(editor, "_removeChecked").Text == "Remove 3";
            grid.SetChecked(typed.Photos[2], false);
            bool unchecked2 = grid.CheckedPhotos.Count == 2;
            Key(editor, Keys.Escape);
            bool off = !grid.SelectMode && grid.CheckedPhotos.Count == 0 && editor.Visible && Get<Label>(editor, "_photosLabel").Text.Contains("drag to reorder");
            grid.Focus();
            typeof(Control).GetMethod("OnKeyDown", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(grid, [new KeyEventArgs(Keys.Control | Keys.A)]);
            bool all = grid.SelectMode && grid.CheckedPhotos.Count == typed.Photos.Count && !Get<PillButton>(editor, "_selectAll").Enabled;
            Click(editor, "Cancel");
            bool cancelled = !grid.SelectMode && editor.Visible;
            editor.Close();
            return on && range && label && unchecked2 && off && all && cancelled;
        });

        Check("Remove several photos: one question, Cancel keeps them; confirming removes them all, then one copy question", () =>
        {
            typed = f.S.Gallery.Exhibits.First(x => x.Id == typed.Id);
            using var editor = new ExhibitEditorForm(f.S, typed);
            Show(editor);
            var grid = Get<PhotoGrid>(editor, "_grid");
            var pick = typed.Photos.Take(3).ToList();
            foreach (Photo p in pick)
                grid.SetChecked(p, true);
            int before = typed.Photos.Count;

            Expect("Remove 3 photos from 'Types'", d => Click(d, "Cancel"));
            Click(editor, "Remove 3");
            bool kept = typed.Photos.Count == before && grid.SelectMode && grid.CheckedPhotos.Count == 3;

            Expect("Remove 3 photos from 'Types'", d => Click(d, "Remove 3"));
            Expect("Also delete their copies", d => Click(d, "Keep them"));
            Click(editor, "Remove 3");
            bool removed = typed.Photos.Count == before - 3 && pick.All(p => !typed.Photos.Contains(p)) && pick.All(p => File.Exists(p.FilePath));
            bool done = !grid.SelectMode && Get<Label>(editor, "_photosLabel").Text.Contains("drag to reorder");
            editor.Close();
            return kept && removed && done && f.Restart().Gallery.Exhibits.First(x => x.Id == typed.Id).Photos.Count == before - 3;
        });

        // ---------- Phase 18: Showcase start screen ----------

        main = f.NewMain();
        typed = f.S.Gallery.Exhibits.First(x => x.Id == typed.Id);
        Check("Start showcase opens on the start screen; arrow keys and Enter start at the chosen photo", () =>
        {
            bool onStart = false, titled = false, startedThere = false, leftStart = false;
            Expect("Unarchived - Showcase", form =>
            {
                var sc = (ShowcaseForm)form;
                onStart = sc.OnStartScreen;
                titled = AllText(sc).Contains("Types") && AllText(sc).Contains("Play from the start");
                Key(sc, Keys.Right);
                Key(sc, Keys.Right);
                Key(sc, Keys.Enter);
                Pump(400);
                var slides = Get<SlidesView>(sc, "_slides");
                leftStart = !sc.OnStartScreen;
                startedThere = slides.Player.Index == 2;
                sc.Close();
            });
            main.StartShowcase(typed);
            return onStart && titled && leftStart && startedThere;
        });

        Check("Esc on the start screen leaves the Showcase without playing", () =>
        {
            bool onStart = false;
            ShowcaseOutcome? outcome = null;
            ShowcaseForm? sc = null;
            Expect("Unarchived - Showcase", form =>
            {
                sc = (ShowcaseForm)form;
                onStart = sc.OnStartScreen;
                Key(sc, Keys.Escape);
            });
            main.StartShowcase(typed);
            outcome = sc?.Outcome;
            return onStart && outcome == ShowcaseOutcome.Exited && sc!.IsDisposed;
        });

        Check("Sidebar Showcase: the start screen groups photos by exhibit; Play from the start begins at photo 1", () =>
        {
            List<string>? groups = null;
            bool playedFromStart = false;
            Expect("Unarchived - Showcase", form =>
            {
                var sc = (ShowcaseForm)form;
                Control grid = Descendants(sc).First(c => c.GetType().Name == "StartGrid");
                groups = Get<List<(string Name, Rectangle Bounds)>>(grid, "_headers").Select(h => h.Name).ToList();
                Click(sc, "▶  Play from the start");
                Pump(400);
                playedFromStart = !sc.OnStartScreen && Get<SlidesView>(sc, "_slides").Player.Index == 0;
                sc.Close();
            });
            Call(main, "StartShowcaseFromSidebar");
            // One heading per exhibit, in the order "Showcase everything" plays them.
            var expected = new List<string>();
            foreach (Photo p in f.S.StartShowcaseAll().Items)
            {
                string name = f.S.FindExhibitOf(p)!.Name;
                if (expected.Count == 0 || expected[^1] != name)
                    expected.Add(name);
            }
            return groups is not null && groups.SequenceEqual(expected) && playedFromStart;
        });
        main.Close();

        Check("No unexpected errors were logged during the run", () =>
            !Directory.Exists(Path.Combine(Root, "harness-errors")) || Directory.GetFiles(Path.Combine(Root, "harness-errors")).Length == 0);
    }

    // =====================================================================================
    // Fixture

    sealed class Fixture
    {
        public Fixture(string name)
        {
            Paths = new AppPaths(Path.Combine(Root, name));
            Originals = Path.Combine(Root, name + "-originals");
            Directory.CreateDirectory(Originals);
            Restart();
        }

        public AppPaths Paths { get; }
        public string Originals { get; }
        public FakeClock Clock { get; } = new();
        public GalleryService S { get; private set; } = null!;
        public GalleryLoadResult Load { get; private set; } = null!;

        public GalleryService Restart()
        {
            var startup = GalleryService.Open(Paths, DpapiProtector.Instance, Clock);
            S = startup.Service;
            Load = startup.Load;
            ThemeManager.SetDarkMode(S.Gallery.Settings.DarkMode);
            return S;
        }

        public MainForm NewMain()
        {
            Restart();
            var m = new MainForm(S, showWelcome: false);
            Show(m);
            return m;
        }

        public string Image(string name, int w, int h)
        {
            int seed = Interlocked.Increment(ref _seed);
            string path = Path.Combine(Originals, name);
            using var bmp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb((seed * 53) % 256, (seed * 97) % 256, (seed * 151) % 256));
                g.FillEllipse(Brushes.White, w / 3, h / 3, w / 4, h / 4);
            }
            bmp.Save(path, name.EndsWith(".png") ? ImageFormat.Png : ImageFormat.Jpeg);
            return path;
        }
    }

    // =====================================================================================
    // Helpers

    static void Check(string name, Func<bool> check)
    {
        DialogLog.Add($"--- {name}");
        Script.Clear();
        string line;
        try
        {
            bool ok = check();
            if (Script.Count > 0)
            {
                ok = false;
                line = $"FAIL  {name}  (expected dialog never appeared: {Script.Peek().Expect})";
            }
            else
            {
                line = (ok ? "PASS  " : "FAIL  ") + name;
            }
        }
        catch (Exception ex)
        {
            line = $"FAIL  {name}  ({ex.GetType().Name}: {ex.Message})";
        }
        Script.Clear();
        foreach (Form open in Application.OpenForms.Cast<Form>().Where(x => x is not MainForm).ToList())
            open.Close();
        Results.Add(line);
        Console.WriteLine(line);
        File.WriteAllLines(Path.Combine(Root, "results.txt"), Results);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    /// <summary>A JPEG with f/1.8, ISO 800, 1/60s and 35mm in its EXIF data, like a camera writes.</summary>
    static string CameraJpeg(string path)
    {
        static PropertyItem Item(int id, short type, byte[] value)
        {
            var item = (PropertyItem)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(PropertyItem));
            item.Id = id;
            item.Type = type;
            item.Len = value.Length;
            item.Value = value;
            return item;
        }
        static byte[] Rational(uint num, uint den) => [.. BitConverter.GetBytes(num), .. BitConverter.GetBytes(den)];

        using var bmp = new Bitmap(320, 240);
        using (var g = Graphics.FromImage(bmp))
            g.Clear(Color.FromArgb(Random.Shared.Next(256), Random.Shared.Next(256), Random.Shared.Next(256)));
        bmp.SetPropertyItem(Item(0x829D, 5, Rational(18, 10)));
        bmp.SetPropertyItem(Item(0x829A, 5, Rational(1, 60)));
        bmp.SetPropertyItem(Item(0x920A, 5, Rational(35, 1)));
        bmp.SetPropertyItem(Item(0x8827, 3, BitConverter.GetBytes((ushort)800)));
        bmp.Save(path, ImageFormat.Jpeg);
        return path;
    }

    static void Assert(bool condition)
    {
        if (!condition) throw new InvalidOperationException("setup step failed");
    }

    static void Expect(string textInDialog, Action<Form> act) => Script.Enqueue((textInDialog, act));

    static void Respond()
    {
        foreach (Form form in Application.OpenForms.Cast<Form>().ToList())
        {
            if (form is MainForm || form is ProgressDialog || !form.Visible || !form.Modal || Handled.Contains(form))
                continue;
            Handled.Add(form);
            string text = AllText(form);
            DialogLog.Add("    dialog: " + text.Replace(Environment.NewLine, " / "));
            if (Script.Count > 0 && text.Contains(Script.Peek().Expect))
            {
                Script.Dequeue().Act(form);
            }
            else
            {
                DialogLog.Add("    (unexpected dialog: closed)");
                form.DialogResult = DialogResult.Cancel;
            }
        }
    }

    static void Show(Form form)
    {
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-4000, 40); // off screen: nothing appears on the desktop
        form.ShowInTaskbar = false;
        if (form.FormBorderStyle == FormBorderStyle.None)
        {
            form.WindowState = FormWindowState.Normal;
            form.Bounds = new Rectangle(-4000, 0, 1440, 900);
        }
        form.Show();
        Pump();
    }

    /// <summary>Keeps the app responsive until the condition holds or the time runs out.</summary>
    static bool WaitFor(Func<bool> condition, int ms)
    {
        var until = DateTime.Now.AddMilliseconds(ms);
        while (DateTime.Now < until)
        {
            if (condition())
                return true;
            Application.DoEvents();
            Thread.Sleep(10);
        }
        return condition();
    }

    /// <summary>A 1600×1200 JPEG with its own colors and shapes, like a small camera photo.</summary>
    static string LargeJpeg(string path, int seed)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var rnd = new Random(seed);
        using var bmp = new Bitmap(1600, 1200);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(rnd.Next(30, 220), rnd.Next(30, 220), rnd.Next(30, 220)));
            for (int i = 0; i < 40; i++)
            {
                using var b = new SolidBrush(Color.FromArgb(rnd.Next(80, 220), rnd.Next(256), rnd.Next(256), rnd.Next(256)));
                g.FillEllipse(b, rnd.Next(1600), rnd.Next(1200), rnd.Next(40, 500), rnd.Next(40, 500));
            }
        }
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Jpeg);
        return path;
    }

    static void Pump(int ms = 150)
    {
        var until = DateTime.Now.AddMilliseconds(ms);
        while (DateTime.Now < until)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
    }

    static T Get<T>(object target, string field)
    {
        for (Type? t = target.GetType(); t is not null; t = t.BaseType)
        {
            var fi = t.GetField(field, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public);
            if (fi is not null) return (T)fi.GetValue(target)!;
        }
        throw new MissingFieldException(target.GetType().Name, field);
    }

    static object? Call(object target, string method, params object[] args)
    {
        for (Type? t = target.GetType(); t is not null; t = t.BaseType)
        {
            var mi = t.GetMethods(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public)
                .FirstOrDefault(m => m.Name == method && m.GetParameters().Length == args.Length);
            if (mi is not null) return mi.Invoke(target, args);
        }
        throw new MissingMethodException(target.GetType().Name, method);
    }

    static void SetText(object owner, string field, string text) => Get<TextBox>(owner, field).Text = text;

    static void Leave(Control c)
    {
        typeof(Control).GetMethod("OnLeave", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(c, [EventArgs.Empty]);
        Pump(50);
    }

    static Label ErrorLabelFor(object owner, string fieldOrKey)
    {
        try
        {
            return Get<Label>(owner, fieldOrKey);
        }
        catch (MissingFieldException)
        {
            return Get<Dictionary<string, Label>>(owner, "_errors")[fieldOrKey];
        }
    }

    static string LabelText(object owner, string fieldOrKey)
    {
        Label l = ErrorLabelFor(owner, fieldOrKey);
        return l.Visible ? l.Text : "";
    }

    static bool LabelVisible(object owner, string field) => ErrorLabelFor(owner, field).Visible;

    static bool ErrorVisible(object owner, string key) => ErrorLabelFor(owner, key).Visible;

    static void Click(Control root, string text)
    {
        Button? b = Descendants(root).OfType<Button>().FirstOrDefault(x => x.Text == text && x.Visible);
        if (b is null) throw new InvalidOperationException($"No button '{text}' in {root.Text}");
        if (!b.Enabled) throw new InvalidOperationException($"Button '{text}' is disabled");
        b.PerformClick();
        Pump(80);
    }

    static void Key(Form form, Keys key)
    {
        var msg = new Message { HWnd = form.Handle, Msg = 0x0100, WParam = (IntPtr)key };
        var process = typeof(Form).GetMethod("ProcessCmdKey", BindingFlags.NonPublic | BindingFlags.Instance)!;
        bool handled = (bool)process.Invoke(form, [msg, key])!;
        if (!handled)
        {
            var args = new KeyEventArgs(key);
            typeof(Control).GetMethod("OnKeyDown", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(form, [args]);
            if (!args.Handled && key == Keys.Enter && form.AcceptButton is IButtonControl accept) accept.PerformClick();
            if (!args.Handled && key == Keys.Escape && form.CancelButton is IButtonControl cancel) cancel.PerformClick();
        }
        Pump(60);
    }

    static void Drag(PhotoGrid grid, int from, int to)
    {
        Rectangle a = (Rectangle)Call(grid, "TileRect", from)!;
        Rectangle b = (Rectangle)Call(grid, "TileRect", to)!;
        Point pa = new(a.X + a.Width / 2, a.Y + a.Height / 2), pb = new(b.X + b.Width / 2, b.Y + b.Height / 2);
        void Raise(string method, MouseButtons button, Point p) =>
            typeof(Control).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(grid, [new MouseEventArgs(button, 1, p.X, p.Y, 0)]);
        Raise("OnMouseDown", MouseButtons.Left, pa);
        Raise("OnMouseMove", MouseButtons.Left, new Point(pa.X + 20, pa.Y + 5));
        Raise("OnMouseMove", MouseButtons.Left, pb);
        Raise("OnMouseUp", MouseButtons.Left, pb);
    }

    static T Page<T>(MainForm main, PageKind kind) where T : PageBase =>
        (T)Get<Dictionary<PageKind, PageBase>>(main, "_pages")[kind];

    static List<ExhibitCard> Cards(MainForm main)
    {
        var home = Page<HomePage>(main, PageKind.Home);
        return Get<Panel>(home, "_cards").Controls.OfType<ExhibitCard>().ToList();
    }

    static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control c in root.Controls)
        {
            yield return c;
            foreach (Control d in Descendants(c)) yield return d;
        }
    }

    static string AllText(Control root) =>
        string.Join(Environment.NewLine, Descendants(root).Where(c => c is Label or ButtonBase && c.Visible && c.Text.Length > 0).Select(c => c.Text))
        + Environment.NewLine + root.Text;
}
