namespace BoardgameTracker.Core.GameSessions;

/// <summary>Immutable so a failed start leaves the preparation clock untouched.</summary>
public sealed record PreparationTiming
{
    public PreparationTiming(DateTimeOffset startedAt)
    {
        Timing = new(startedAt, null, null, TimeSpan.Zero);
        ModifiedAt = startedAt;
    }

    public GameSessionTiming Timing { get; private init; }
    public DateTimeOffset ModifiedAt { get; private init; }

    public PreparationTiming TogglePause(DateTimeOffset now)
    {
        if (now < ModifiedAt)
            throw new ArgumentOutOfRangeException(nameof(now));

        return this with
        {
            ModifiedAt = now,
            Timing = Timing.PausedAt is DateTimeOffset paused
                ? Timing with { PausedAt = null, PausedDuration = Timing.PausedDuration + (now - paused) }
                : Timing with { PausedAt = now }
        };
    }
}
