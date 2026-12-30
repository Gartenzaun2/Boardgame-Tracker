using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Tests.Persistence;

using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Application.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Games.ArkNova.GameSessions.StartGameSession;

public sealed class StartArkNovaOpenSessionTests {
    [Theory(DisplayName = "Only an open game for the same group and game blocks preparation")]
    [InlineData(true, true, GameSessionStatus.Running, true)]
    [InlineData(true, true, GameSessionStatus.Scoring, true)]
    [InlineData(true, true, GameSessionStatus.Completed, false)]
    [InlineData(false, true, GameSessionStatus.Running, false)]
    [InlineData(true, false, GameSessionStatus.Scoring, false)]
    [InlineData(false, false, GameSessionStatus.Running, false)]
    public async Task OnlyOpenGameSameGroupGameBlocksPreparationAsync(bool sameGame, bool sameGroup, GameSessionStatus status, bool expected) {
        await using SqliteConnection connection = new("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        var options = new DbContextOptionsBuilder<BoardgameTrackerDbContext>()
            .UseTestSqlite(connection).Options;
        await using var context = new BoardgameTrackerDbContext(options);
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        Player player = new("Anna");
        Group group = new("Target", [player.Id]);
        Group otherGroup = new("Other", [player.Id]);
        Game game = new(ArkNovaGame.Key, ArkNovaGame.Name, ArkNovaGame.BadgeText, ArkNovaGame.MinPlayers, ArkNovaGame.MaxPlayers);
        Game otherGame = new("other-game", "other-game", "other-game", 1, 8);
        context.AddRange(player, group, otherGroup, game, otherGame, GroupGame.Create(group, game));
        var startedAt = DateTimeOffset.UtcNow;
        GameSession gameSession = new(sameGame ? game.Id : otherGame.Id,
            sameGroup ? group.Id : otherGroup.Id, startedAt, [player.Id]);
        if (status != GameSessionStatus.Running)
            gameSession.BeginScoring(startedAt.AddMinutes(1));
        if (status == GameSessionStatus.Completed)
            gameSession.Complete(startedAt.AddMinutes(2));
        context.GameSessions.Add(gameSession);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);

        context.ArkNovaZooPlans.AddRange(new ArkNovaZooPlan(1), new ArkNovaZooPlan(2));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        StartArkNovaGameSessionUseCase useCase = new(new ContextFactory(options));
        StartArkNovaGameSessionCommand command = new(group.Id, DateTimeOffset.UtcNow,
            [new(player.Id, PlayerColor.Blue, 1)]);
        if (expected)
            await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.StartAsync(command, TestContext.Current.CancellationToken));
        else
            Assert.NotEqual(Guid.Empty, await useCase.StartAsync(command, TestContext.Current.CancellationToken));
    }

    private sealed class ContextFactory(DbContextOptions<BoardgameTrackerDbContext> options)
        : IDbContextFactory<BoardgameTrackerDbContext> {
        public BoardgameTrackerDbContext CreateDbContext()
            => new(options);
    }
}
