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
        GameSession gameSession = new(Guid.NewGuid(), Guid.NewGuid(), now, [Guid.NewGuid()], preparation: draft);
        Assert.True(draft.Timing.IsPaused);
        Assert.Null(gameSession.PausedAt);
        Assert.Equal(start, gameSession.StartedAt);
        Assert.Equal(now, gameSession.ModifiedAt);
        Assert.Equal(TimeSpan.FromMinutes(8), gameSession.PausedDuration);
        Assert.Equal(TimeSpan.FromMinutes(4), gameSession.AdministrationDuration);
        gameSession.SetPaused(true, now.AddMinutes(3));
        gameSession.BeginScoring(now.AddMinutes(8));
        gameSession.Complete(now.AddMinutes(10));
        gameSession.RecordHistoricalCorrection(now.AddDays(1));
        Assert.Equal(TimeSpan.FromMinutes(7), gameSession.GetTiming().GetNetDuration(now.AddDays(2)));
        Assert.Equal(TimeSpan.FromMinutes(4), gameSession.AdministrationDuration);
        Assert.Equal(TimeSpan.Zero, new GameSession(Guid.NewGuid(), Guid.NewGuid(), now, [Guid.NewGuid()]).AdministrationDuration);
    }
}
