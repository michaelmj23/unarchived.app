namespace Unarchived.Core.Abstractions;

/// <summary>
/// The current time. The PIN lockouts, heart cooldown and Showcase idle timer all read it,
/// so tests can move time forward instead of waiting.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

/// <summary>The real system clock.</summary>
public sealed class SystemClock : IClock
{
    public static SystemClock Instance { get; } = new();

    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
