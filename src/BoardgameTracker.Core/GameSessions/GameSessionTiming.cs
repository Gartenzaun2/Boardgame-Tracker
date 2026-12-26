namespace BoardgameTracker.Core.GameSessions;

/// <summary>Timing snapshot used by running and completed session displays.</summary>
public readonly record struct GameSessionTiming(
    DateTimeOffset StartedAt, DateTimeOffset? EndedAt, DateTimeOffset? PausedAt, TimeSpan PausedDuration,
    TimeSpan? AdministrationDuration = null)
{
    public bool IsPaused => PausedAt.HasValue;

    public TimeSpan GetNetDuration(DateTimeOffset now)
    {
        DateTimeOffset playingUntil = EndedAt ?? PausedAt ?? now;
        TimeSpan duration = playingUntil - StartedAt - PausedDuration;
        return duration > TimeSpan.Zero ? duration : TimeSpan.Zero;
    }
}
