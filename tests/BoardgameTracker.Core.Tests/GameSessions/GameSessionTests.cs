using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Tests.GameSessions;

public sealed class GameSessionTests {
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 21, 14, 0, 0, TimeSpan.Zero);

    [Theory(DisplayName = "Live starts require the entire group and retain the selected sequence")]
    [InlineData(true)]
    [InlineData(false)]
    public void StartWithFixedGroup(bool recordOrder) {
        Player first = new("One");
        Player second = new("Two");
        Group group = new("Group", [first, second]);
        Game game = new("test", "Game", "G", 1, 4);

        Assert.Throws<InvalidOperationException>(() => new GameSession(game, group, StartedAt, [first.Id], recordOrder));
        Assert.Throws<InvalidOperationException>(() => new GameSession(game, group, StartedAt, [first.Id, first.Id], recordOrder));
        Assert.Throws<InvalidOperationException>(() => new GameSession(game, group, StartedAt, [first.Id, Guid.Empty], recordOrder));
        Assert.Throws<InvalidOperationException>(() => new GameSession(game, group, StartedAt, [first.Id, Guid.NewGuid()], recordOrder));
        Assert.Throws<InvalidOperationException>(() => new GameSession(game, group, StartedAt, [first.Id, second.Id, Guid.NewGuid()], recordOrder));

        GameSession gameSession = new(game, group, StartedAt, [second.Id, first.Id], recordOrder);

        Assert.Same(second, gameSession.Players.First().Player);
        Assert.Same(first, gameSession.Players.Last().Player);
        Assert.Equal(recordOrder ? new int?[] { 1, 2 } : [null, null], gameSession.Players.Select(sessionPlayer => sessionPlayer.Order));
    }

    [Fact(DisplayName = "A backwards clock cannot replace a saved draft, completion or correction")]
    public void ResultTimestampsNeverRegress() {
        GameSession gameSession = CreateRunningSession();
        DateTimeOffset end = StartedAt.AddMinutes(10);
        DateTimeOffset draft = end.AddMinutes(2);
        gameSession.BeginScoring(end);
        gameSession.RecordScoringUpdate(draft);

        Assert.Throws<ArgumentOutOfRangeException>(() => gameSession.RecordScoringUpdate(end));
        Assert.Throws<ArgumentOutOfRangeException>(() => gameSession.Complete(end));
        Assert.Equal(GameSessionStatus.Scoring, gameSession.Status);
        Assert.Equal(draft, gameSession.ModifiedAt);

        gameSession.Complete(draft);
        gameSession.RecordHistoricalCorrection(draft.AddMinutes(1));

        Assert.Throws<ArgumentOutOfRangeException>(() => gameSession.RecordHistoricalCorrection(draft));
        Assert.Equal(draft.AddMinutes(1), gameSession.ModifiedAt);
        Assert.Equal(end, gameSession.EndedAt);
    }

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
