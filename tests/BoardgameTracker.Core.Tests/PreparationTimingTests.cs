using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Tests;

public sealed class PreparationTimingTests {
    [Fact(DisplayName = "Start closes only outstanding pause and preserves snapshot")]
    public void StartClosesOnlyOutstandingPauseAndPreservesSnapshot() {
        DateTimeOffset start = DateTimeOffset.UnixEpoch;
        PreparationTiming draft = new PreparationTiming(start)
            .TogglePause(start.AddMinutes(2))
            .TogglePause(start.AddMinutes(5))
            .TogglePause(start.AddMinutes(7));
        DateTimeOffset now = start.AddMinutes(12);
        GameSession session = new(Guid.NewGuid(), Guid.NewGuid(), now, [Guid.NewGuid()], preparation: draft);
        Assert.True(draft.Timing.IsPaused);
        Assert.Null(session.PausedAt);
        Assert.Equal(start, session.StartedAt);
        Assert.Equal(now, session.ModifiedAt);
        Assert.Equal(TimeSpan.FromMinutes(8), session.PausedDuration);
        Assert.Equal(TimeSpan.FromMinutes(4), session.AdministrationDuration);
        session.SetPaused(true, now.AddMinutes(3));
        session.BeginScoring(now.AddMinutes(8));
        session.Complete(now.AddMinutes(10));
        session.RecordHistoricalCorrection(now.AddDays(1));
        Assert.Equal(TimeSpan.FromMinutes(7), session.GetTiming().GetNetDuration(now.AddDays(2)));
        Assert.Equal(TimeSpan.FromMinutes(4), session.AdministrationDuration);
        Assert.Equal(TimeSpan.Zero, new GameSession(Guid.NewGuid(), Guid.NewGuid(), now, [Guid.NewGuid()]).AdministrationDuration);
    }
}
