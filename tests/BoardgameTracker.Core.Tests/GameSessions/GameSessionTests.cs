using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Tests.GameSessions;

public sealed class GameSessionTests {
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 21, 14, 0, 0, TimeSpan.Zero);

    private static GameSession CreateRunningSession()
        => new(Guid.NewGuid(), Guid.NewGuid(), StartedAt, [Guid.NewGuid()]);

    [Fact(DisplayName = "Complete requires scoring state")]
    public void CompleteRequiresScoringState() {
        GameSession gameSession = CreateRunningSession();

        Assert.Throws<InvalidOperationException>(() => gameSession.Complete(StartedAt.AddMinutes(1)));

        Assert.Equal(GameSessionStatus.Running, gameSession.Status);
        Assert.Null(gameSession.EndedAt);
        Assert.Equal(StartedAt, gameSession.ModifiedAt);
    }

    [Fact(DisplayName = "Completion cannot precede the start of scoring")]
    public void CompletionCannotPrecedeScoring() {
        GameSession gameSession = CreateRunningSession();
        gameSession.BeginScoring(StartedAt.AddMinutes(30));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            gameSession.Complete(StartedAt.AddMinutes(29)));

        Assert.Equal(GameSessionStatus.Scoring, gameSession.Status);
        Assert.Equal(StartedAt.AddMinutes(30), gameSession.EndedAt);
        Assert.Equal(StartedAt.AddMinutes(30), gameSession.ModifiedAt);
    }

    [Fact(DisplayName = "Scoring can transition to completion")]
    public void ScoringCanTransitionCompletion() {
        GameSession gameSession = CreateRunningSession();

        gameSession.BeginScoring(StartedAt.AddMinutes(30));
        gameSession.Complete(StartedAt.AddMinutes(35));

        Assert.Equal(GameSessionStatus.Completed, gameSession.Status);
        Assert.Equal(StartedAt.AddMinutes(35), gameSession.ModifiedAt);
        Assert.Equal(StartedAt.AddMinutes(30), gameSession.EndedAt);
    }
}
