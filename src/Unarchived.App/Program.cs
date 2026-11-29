namespace Unarchived.App;

internal static class Program
{
    /// <summary>Entry point. The real shell (single instance, startup flow, main window) arrives in Phase 4.</summary>
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var form = new Form { Text = "Unarchived", Width = 1200, Height = 800 };
        Application.Run(form);
    }
}
