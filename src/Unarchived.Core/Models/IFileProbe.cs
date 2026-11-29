namespace Unarchived.Core.Models;

/// <summary>
/// Answers "is this photo's file still there?". Lets tests decide which photos are missing
/// without touching the disk.
/// </summary>
public interface IFileProbe
{
    bool Exists(string path);
}

/// <summary>Checks the real file system.</summary>
public sealed class DiskFileProbe : IFileProbe
{
    public static DiskFileProbe Instance { get; } = new();

    public bool Exists(string path) => File.Exists(path);
}
