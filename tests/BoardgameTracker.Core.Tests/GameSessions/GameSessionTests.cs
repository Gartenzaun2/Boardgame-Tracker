using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Tests.GameSessions;

public sealed class GameSessionTests {
    [Fact(DisplayName = "Complete requires scoring state")]
    public void CompleteRequiresScoringState() {
        DateTimeOffset startedAt = DateTimeOffset.UtcNow;
        GameSession gameSession = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            startedAt,
            [Guid.NewGuid()]);

        Assert.Throws<InvalidOperationException>(() => gameSession.Complete(startedAt.AddMinutes(1)));
    }

    [Fact(DisplayName = "Completion cannot precede the end of scoring")]
    public void CompletionCannotPrecedeEndScoring() {
        DateTimeOffset startedAt = DateTimeOffset.UtcNow;
        GameSession gameSession = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            startedAt,
            [Guid.NewGuid()]);
        gameSession.BeginScoring(startedAt.AddMinutes(30));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            gameSession.Complete(startedAt.AddMinutes(29)));
    }

    [Fact(DisplayName = "Scoring can transition to completion")]
    public void ScoringCanTransitionCompletion() {
        DateTimeOffset startedAt = DateTimeOffset.UtcNow;
        GameSession gameSession = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            startedAt,
            [Guid.NewGuid()]);

        gameSession.BeginScoring(startedAt.AddMinutes(30));
        gameSession.Complete(startedAt.AddMinutes(35));

        Assert.Equal(GameSessionStatus.Completed, gameSession.Status);
        Assert.Equal(startedAt.AddMinutes(30), gameSession.EndedAt);
    }
}
