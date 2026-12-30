using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Games.ArkNova.GameSessions.StartGameSession;

public sealed class StartArkNovaGameSessionUseCaseTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static StartArkNovaGameSessionCommand Command(SliceDatabase database)
        => new(database.Group.Id, DateTimeOffset.UtcNow,
        [new(database.First.Id, PlayerColor.Blue, 1), new(database.Second.Id, PlayerColor.Red, 4)]);

    [Fact(DisplayName = "Starting persists the game and Ark Nova snapshots")]
    public async Task StartingPersistsGameArkNovaSnapshotsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        Guid id = await new StartArkNovaGameSessionUseCase(database).StartAsync(Command(database), Token);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        GameSession saved = await db.GameSessions.Include(gameSession => gameSession.Players).SingleAsync(Token);
        Assert.Equal(id, saved.Id);
        Assert.Equal(database.Group.Id, saved.GroupId);
        Assert.Equal(database.GameId, saved.GameId);
        Assert.Equal(GameSessionStatus.Running, saved.Status);
        Assert.Equal(new[] { database.First.Id, database.Second.Id }, saved.Players.OrderBy(sessionPlayer => sessionPlayer.Order).Select(sessionPlayer => sessionPlayer.PlayerId));
        Assert.Equal(2, await db.ArkNovaGameSessionPlayers.CountAsync(anSessionPlayer => anSessionPlayer.GameSessionId == id, Token));
        Assert.Equal(4, (await db.ArkNovaGameSessionPlayers.SingleAsync(anSessionPlayer => anSessionPlayer.PlayerId == database.Second.Id, Token)).SelectedZooPlanNumber);
    }

    public enum StartFailure {
        DifferentPlayers,
        ArchivedGroup,
        UnassignedGroup,
        MissingZooPlan,
        OpenGameSession
    }

    [Theory(DisplayName = "Invalid stored setup prevents all start writes")]
    [InlineData(StartFailure.DifferentPlayers)]
    [InlineData(StartFailure.ArchivedGroup)]
    [InlineData(StartFailure.UnassignedGroup)]
    [InlineData(StartFailure.MissingZooPlan)]
    [InlineData(StartFailure.OpenGameSession)]
    public async Task InvalidStoredSetupPreventsAllStartWritesAsync(StartFailure reason) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync(archived: reason == StartFailure.ArchivedGroup, assignGame: reason != StartFailure.UnassignedGroup);
        StartArkNovaGameSessionCommand command = Command(database);
        if (reason == StartFailure.DifferentPlayers)
            command = command with { Players = [new(Guid.NewGuid(), PlayerColor.Blue, 1), command.Players[1]] };
        if (reason == StartFailure.MissingZooPlan) {
            await using BoardgameTrackerDbContext missingPlan = database.CreateDbContext();
            await missingPlan.ArkNovaZooPlans.Where(plan => plan.Number == 2).ExecuteDeleteAsync(Token);
            command = command with { Players = [new(database.First.Id, PlayerColor.Blue, 2), command.Players[1]] };
        }
        if (reason == StartFailure.OpenGameSession)
            await database.AddSessionAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new StartArkNovaGameSessionUseCase(database).StartAsync(command, Token));
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.Equal(reason == StartFailure.OpenGameSession ? 1 : 0, await db.GameSessions.CountAsync(Token));
        Assert.Empty(await db.ArkNovaGameSessionPlayers.ToArrayAsync(Token));
    }
}
