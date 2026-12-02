using Unarchived.App.Forms;
using Unarchived.App.Pages;
using Unarchived.App.Theming;
using Unarchived.Core.Services;
using Unarchived.Core.Storage;

namespace Unarchived.App;

internal static class Program
{
    /// <summary>Set this to use a different data folder (handy for testing without touching your real gallery).</summary>
    private const string DataFolderVariable = "UNARCHIVED_DATA_DIR";

    [STAThread]
    private static void Main()
    {
        // Single instance: a second launch shows a message and exits.
        using var instance = new Mutex(initiallyOwned: true, @"Local\Unarchived.SingleInstance", out bool isFirstInstance);

        ApplicationConfiguration.Initialize();

        if (!isFirstInstance)
        {
            MessageDialog.Show(null, "Unarchived is already open.");
            return;
        }

        AppPaths paths = ResolvePaths();
        AppInfo.DataRoot = paths.Root;
        UiErrors.Log = new ErrorLog(paths.ErrorLogsFolder);

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => UiErrors.Report(Form.ActiveForm, e.Exception, "Unhandled UI error");
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                UiErrors.Log?.Write(ex, "Unhandled error");
        };

        GalleryStartup startup;
        try
        {
            startup = GalleryService.Open(paths);
        }
        catch (Exception ex)
        {
            UiErrors.Log.Write(ex, "Opening the gallery");
            MessageDialog.Show(null, $"Unarchived couldn't open its data folder:\n{paths.Root}\n\nCheck that you can write to it, then try again.");
            return;
        }

        GalleryService service = startup.Service;
        ThemeManager.SetDarkMode(service.Gallery.Settings.DarkMode);
        UiScale.Set(service.Gallery.Settings.UiScalePercent);
        Motion.SetEnabled(service.Gallery.Settings.AnimationsEnabled);

        if (startup.Load.BackupPath is string backup)
        {
            MessageDialog.Show(null,
                $"Your save file could not be read. A backup was saved to: {backup}. You are starting with an empty gallery.");
        }

        // First launch (or pin.dat was lost): set a PIN before anything else.
        if (!service.IsPinSetUp)
        {
            using var setup = new PinSetupForm(service, firstLaunch: startup.Load.IsFirstLaunch)
            {
                StartPosition = FormStartPosition.CenterScreen,
                ShowInTaskbar = true,
            };
            if (setup.ShowDialog() != DialogResult.OK)
                return;
        }

        // Changing the UI scale closes the main window so it can be rebuilt at the new size;
        // reopen it on the Settings page.
        PageKind? startPage = null;
        while (true)
        {
            var main = new MainForm(service, showWelcome: startPage is null, startPage);
            Application.Run(main);
            if (!main.RestartRequested)
                break;
            startPage = PageKind.Settings;
        }
    }

    private static AppPaths ResolvePaths()
    {
        string? custom = Environment.GetEnvironmentVariable(DataFolderVariable);
        return string.IsNullOrWhiteSpace(custom) ? AppPaths.Default : new AppPaths(custom);
    }
}
