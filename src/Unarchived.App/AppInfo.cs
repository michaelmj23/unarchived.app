using System.Globalization;
using System.Reflection;

namespace Unarchived.App;

/// <summary>
/// Which build this is: the version, the commit it was built from, and when. Shown in Settings so
/// testers can say exactly which copy they're running.
/// </summary>
public static class AppInfo
{
    /// <summary>Like "1.1.0".</summary>
    public static string Version { get; } = ReadVersion().Version;

    /// <summary>The short git commit the build came from, or null when it wasn't built from a git checkout.</summary>
    public static string? Commit { get; } = ReadVersion().Commit;

    /// <summary>When the running program file was built (its last write time).</summary>
    public static DateTime BuiltOn { get; } = ReadBuildTime();

    /// <summary>Where the gallery is saved (set at startup; <c>%LOCALAPPDATA%\Unarchived</c> by default).</summary>
    public static string DataRoot { get; set; } = Core.Storage.AppPaths.Default.Root;

    /// <summary>"Version 1.1.0 (1f990e0), built Dec 2, 2026".</summary>
    public static string Summary =>
        $"Version {Version}{(Commit is null ? "" : $" ({Commit})")}, built {BuiltOn.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}";

    private static (string Version, string? Commit) ReadVersion()
    {
        string info = typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(AppInfo).Assembly.GetName().Version?.ToString(3)
            ?? "1.0.0";
        int plus = info.IndexOf('+');
        if (plus < 0)
            return (info, null);
        string commit = info[(plus + 1)..];
        return (info[..plus], commit.Length > 7 ? commit[..7] : commit);
    }

    private static DateTime ReadBuildTime()
    {
        string? path = Environment.ProcessPath;
        return path is not null && File.Exists(path) ? File.GetLastWriteTime(path) : DateTime.Now;
    }
}
