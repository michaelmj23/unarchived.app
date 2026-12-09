using System.Diagnostics;
using Unarchived.App.Forms;
using Unarchived.App.Imaging;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.App;

/// <summary>
/// The multi-step flows several screens share: pick and import photos, remove with the copy
/// question, relink or replace, delete an exhibit. All changes go through the gallery service.
/// </summary>
public static class PhotoFlows
{
    public const string ImageFilter = "Photos (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png";
    public const string RemoveCopyQuestion = "Also delete the copied photo from this computer?";

    /// <summary>Opens a file picker for JPG and PNG files. Returns the chosen paths (empty when cancelled).</summary>
    public static IReadOnlyList<string> PickPhotos(IWin32Window owner, bool multiple, string title = "Add photos")
    {
        using var dialog = new OpenFileDialog
        {
            Title = title,
            Filter = ImageFilter,
            Multiselect = multiple,
            CheckFileExists = true,
        };
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileNames : [];
    }

    /// <summary>
    /// Asks for each photo's type, then imports with a progress bar. Unsupported files are rejected
    /// up front with the JPG/PNG message. Returns true when photos were added.
    /// </summary>
    public static bool ImportPhotos(IWin32Window owner, GalleryService service, Exhibit exhibit, IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
            return false;
        if (paths.Any(p => !PhotoRules.IsSupportedImage(p)))
        {
            MessageDialog.Show(owner, RuleMessages.UnsupportedImage);
            return false;
        }

        using var types = new ImportTypeDialog(paths);
        if (types.ShowDialog(owner) != DialogResult.OK)
            return false;
        IReadOnlyList<PhotoImport> imports = types.Imports;

        using var progress = new ProgressDialog("Adding photos", imports.Count,
            p => Task.Run(() => service.ImportPhotos(exhibit, imports, p)));
        progress.ShowDialog(owner);
        if (progress.Error is not null)
        {
            UiErrors.Report(owner, progress.Error, "Importing photos");
            return false;
        }
        return true;
    }

    /// <summary>Removes photos from the exhibit, then asks once whether to delete unused copies (default No).</summary>
    public static void RemovePhotos(IWin32Window owner, GalleryService service, Exhibit exhibit, IReadOnlyCollection<Photo> photos)
    {
        CopyCleanup? cleanup = null;
        if (!UiErrors.Run(owner, () => cleanup = service.RemovePhotos(exhibit, photos), "Removing photos"))
            return;
        AskToDeleteCopies(owner, service, cleanup!, RemoveCopyQuestion + " Your original file is not affected.", "Remove photo");
    }

    /// <summary>
    /// Removes several selected photos: confirms once ("Remove 3 photos from this exhibit?"), removes
    /// them in one step, then asks once about their copies (default No). Returns true when removed.
    /// </summary>
    public static bool RemoveSelectedPhotos(IWin32Window owner, GalleryService service, Exhibit exhibit, IReadOnlyCollection<Photo> photos)
    {
        if (photos.Count == 0)
            return false;
        if (photos.Count > 1 && !MessageDialog.Confirm(owner,
                $"Remove {photos.Count} photos from '{exhibit.Name}'? Their titles, stories and hearts are removed with them.",
                "Remove photos", yesText: $"Remove {photos.Count}", noText: "Cancel"))
        {
            return false;
        }

        CopyCleanup? cleanup = null;
        if (!UiErrors.Run(owner, () => cleanup = service.RemovePhotos(exhibit, photos), "Removing photos"))
            return false;
        AskToDeleteCopies(owner, service, cleanup!,
            (photos.Count > 1 ? "Also delete their copies from this computer?" : RemoveCopyQuestion) + " Your original files are not affected.",
            photos.Count > 1 ? "Remove photos" : "Remove photo");
        return true;
    }

    /// <summary>Right-click → Delete exhibit: confirm, delete, then ask about its copies (default No).</summary>
    public static bool DeleteExhibit(IWin32Window owner, GalleryService service, Exhibit exhibit)
    {
        if (!MessageDialog.Confirm(owner, $"Delete '{exhibit.Name}'? The exhibit and its hearts will be removed.",
                "Delete exhibit", yesText: "Delete", noText: "Cancel"))
        {
            return false;
        }

        CopyCleanup? cleanup = null;
        if (!UiErrors.Run(owner, () => cleanup = service.DeleteExhibit(exhibit), "Deleting an exhibit"))
            return false;
        AskToDeleteCopies(owner, service, cleanup!,
            "Also delete its photo copies from this computer? Your original files are not affected.", "Delete exhibit");
        return true;
    }

    /// <summary>
    /// Relink (file not found) or Replace photo: pick a file, confirm if its content differs, copy it
    /// in, and ask about the old copy. Returns true when the photo now points at the new file.
    /// </summary>
    public static bool ReplacePhoto(IWin32Window owner, GalleryService service, Photo photo, bool relink)
    {
        string? path = PickPhotos(owner, multiple: false, relink ? "Find the missing photo" : "Replace photo").FirstOrDefault();
        if (path is null)
            return false;

        bool matches = false;
        if (!UiErrors.Run(owner, () => matches = service.CheckReplacementMatches(photo, path), "Checking a replacement photo"))
            return false;

        if (!matches && relink && !MessageDialog.Confirm(owner,
                "This file isn't the same photo that went missing. Use it anyway? The title, details and hearts are kept.",
                "Relink photo", yesText: "Use this file", noText: "Cancel"))
        {
            return false;
        }

        string oldPath = photo.FilePath;
        CopyCleanup? cleanup = null;
        if (!UiErrors.Run(owner, () => cleanup = service.ReplacePhotoFile(photo, path), "Replacing a photo"))
            return false;

        ImageCache.Forget(oldPath);
        AskToDeleteCopies(owner, service, cleanup!, "Also delete the old copied photo from this computer? Your original file is not affected.", "Replace photo");
        return true;
    }

    private static void AskToDeleteCopies(IWin32Window owner, GalleryService service, CopyCleanup cleanup, string question, string title)
    {
        if (!cleanup.ShouldAsk)
            return;
        bool several = cleanup.CopiesToAskAbout.Count > 1;
        if (!MessageDialog.Confirm(owner, question, title,
                yesText: several ? "Delete copies" : "Delete copy", noText: several ? "Keep them" : "Keep it", defaultYes: false))
            return;

        UiErrors.Run(owner, () =>
        {
            service.DeleteCopies(cleanup.CopiesToAskAbout);
            foreach (string path in cleanup.CopiesToAskAbout)
                ImageCache.Forget(path);
        }, "Deleting photo copies");
    }

    /// <summary>Opens a web address in the default browser (adding https:// when missing).</summary>
    public static void OpenLink(IWin32Window owner, string? address)
    {
        string? url = ProfileRules.ToAbsoluteUrl(address);
        if (url is null)
            return;
        UiErrors.Run(owner, () => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }), "Opening a link");
    }
}

/// <summary>Runs code on the UI thread when an event arrives from a background thread (imports).</summary>
public static class UiThread
{
    public static void Post(Control control, Action action)
    {
        if (control.IsDisposed)
            return;
        if (control.InvokeRequired)
            control.BeginInvoke(action);
        else
            action();
    }
}
