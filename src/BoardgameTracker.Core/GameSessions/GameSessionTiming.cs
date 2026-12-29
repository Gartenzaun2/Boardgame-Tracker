namespace BoardgameTracker.Core.GameSessions;

/// <summary>Timing snapshot used by running and completed session displays.</summary>
public readonly record struct GameSessionTiming(
    DateTimeOffset StartedAt, DateTimeOffset? EndedAt, DateTimeOffset? PausedAt, TimeSpan PausedDuration,
    TimeSpan? AdministrationDuration = null) {
    public bool IsPaused => PausedAt.HasValue;

    /// <summary>Returns play time excluding completed pauses. An ongoing pause freezes the clock at its start, so its duration is never subtracted twice.</summary>
    public TimeSpan GetNetDuration(DateTimeOffset now) {
        DateTimeOffset playingUntil = EndedAt ?? PausedAt ?? now;
        TimeSpan duration = playingUntil - StartedAt - PausedDuration;
        return duration > TimeSpan.Zero ? duration : TimeSpan.Zero;
    }
}
