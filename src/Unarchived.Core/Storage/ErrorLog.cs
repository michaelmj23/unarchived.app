using System.Globalization;
using Unarchived.Core.Abstractions;

namespace Unarchived.Core.Storage;

/// <summary>
/// Writes unexpected errors to <c>AppData\Local\Unarchived\ErrorLogs</c>, one file per day.
/// Logging never throws: a failure to log must not crash the app.
/// </summary>
public sealed class ErrorLog
{
    /// <summary>What the user sees for any error that isn't a broken rule.</summary>
    public const string UserMessage = "Something went wrong. Your last change was not saved.";

    private readonly string _folder;
    private readonly IClock _clock;
    private readonly object _gate = new();

    public ErrorLog(string folder, IClock? clock = null)
    {
        _folder = Path.GetFullPath(folder);
        _clock = clock ?? SystemClock.Instance;
    }

    /// <summary>Appends the error with a timestamp and context. Returns the log file path, or null if logging failed.</summary>
    public string? Write(Exception error, string? context = null)
    {
        try
        {
            DateTimeOffset now = _clock.UtcNow.ToLocalTime();
            string file = Path.Combine(_folder, $"errors-{now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");
            string entry =
                $"[{now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture)}]"
                + (context is null ? "" : $" {context}") + Environment.NewLine
                + error + Environment.NewLine + Environment.NewLine;

            lock (_gate)
            {
                Directory.CreateDirectory(_folder);
                File.AppendAllText(file, entry);
            }
            return file;
        }
        catch
        {
            return null;
        }
    }
}
