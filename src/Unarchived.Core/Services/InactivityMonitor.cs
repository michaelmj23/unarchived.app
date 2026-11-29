using Unarchived.Core.Abstractions;

namespace Unarchived.Core.Services;

/// <summary>
/// Tracks inactivity. The Showcase returns to Home after 2 minutes without activity:
/// call <see cref="Touch"/> on every key press, click or mouse move, and check <see cref="IsExpired"/>
/// from a timer.
/// </summary>
public sealed class InactivityMonitor
{
    public static readonly TimeSpan ShowcaseTimeout = TimeSpan.FromMinutes(2);

    private readonly IClock _clock;
    private DateTimeOffset _lastActivity;

    public InactivityMonitor(TimeSpan timeout, IClock? clock = null)
    {
        Timeout = timeout;
        _clock = clock ?? SystemClock.Instance;
        _lastActivity = _clock.UtcNow;
    }

    public TimeSpan Timeout { get; }

    public void Touch() => _lastActivity = _clock.UtcNow;

    public bool IsExpired => _clock.UtcNow - _lastActivity >= Timeout;
}
