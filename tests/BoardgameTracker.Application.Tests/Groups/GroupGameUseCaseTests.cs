using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Groups;

public sealed class GroupGameUseCaseTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Add is idempotent and supports multiple games")]
    public async Task AddIsIdempotentAndSupportsMultipleGamesAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Game other = new("other", "other", "other", 1, 8);
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            seed.Games.Add(other);
            await seed.SaveChangesAsync(Token);
        }
        AddGroupGameUseCase useCase = new(database);
        await useCase.AddGroupGameAsync(database.Group.Id, database.GameId, Token);
        await useCase.AddGroupGameAsync(database.Group.Id, database.GameId, Token);
        await useCase.AddGroupGameAsync(database.Group.Id, other.Id, Token);
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(2, await verify.GroupGames.CountAsync(Token));
    }

    [Theory(DisplayName = "Add rejects missing references without changes")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddRejectsMissingReferencesWithoutChangesAsync(bool missingGroup) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        AddGroupGameUseCase useCase = new(database);
        await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.AddGroupGameAsync(
            missingGroup ? Guid.NewGuid() : database.Group.Id,
            missingGroup ? database.GameId : Guid.NewGuid(), Token));
        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Empty(await verify.GroupGames.ToArrayAsync(Token));
    }

    [Theory(DisplayName = "Remove protects open sessions and preserves history")]
    [InlineData(GameSessionStatus.Running)]
    [InlineData(GameSessionStatus.Scoring)]
    [InlineData(GameSessionStatus.Completed)]
    public async Task RemoveProtectsOpenSessionsAndPreservesHistoryAsync(GameSessionStatus status) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await new AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, database.GameId, Token);
        GameSession gameSession = await AddSessionAsync(database, database.GameId, status);
        RemoveGroupGameUseCase useCase = new(database);
        if (status == GameSessionStatus.Completed)
            await useCase.RemoveGroupGameAsync(database.Group.Id, database.GameId, Token);
        else
            await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.RemoveGroupGameAsync(database.Group.Id, database.GameId, Token));

        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(status != GameSessionStatus.Completed, await verify.GroupGames.AnyAsync(Token));
        GameSession persisted = await verify.GameSessions.Include(candidate => candidate.Players).SingleAsync(Token);
        Assert.Equal(gameSession.Id, persisted.Id);
        Assert.Equal(gameSession.GameId, persisted.GameId);
        Assert.Equal(gameSession.GroupId, persisted.GroupId);
        Assert.Equal(gameSession.Status, persisted.Status);
        Assert.Equal(gameSession.StartedAt, persisted.StartedAt);
        Assert.Equal(gameSession.EndedAt, persisted.EndedAt);
        Assert.Equal(gameSession.ModifiedAt, persisted.ModifiedAt);
        Assert.Equal(gameSession.Players.OrderBy(sessionPlayer => sessionPlayer.Order).Select(sessionPlayer => (sessionPlayer.PlayerId, sessionPlayer.Order, sessionPlayer.Placement)),
            persisted.Players.OrderBy(sessionPlayer => sessionPlayer.Order).Select(sessionPlayer => (sessionPlayer.PlayerId, sessionPlayer.Order, sessionPlayer.Placement)));
    }

    [Fact(DisplayName = "Removal affects only the specified game and group")]
    public async Task RemovalAffectsOnlySpecifiedGameGroupAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Game other = new("other", "other", "other", 1, 8);
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            seed.Games.Add(other);
            seed.GroupGames.Add(GroupGame.Create(database.Group, other));
            await seed.SaveChangesAsync(Token);
        }
        await database.AddSessionAsync();
        RemoveGroupGameUseCase useCase = new(database);
        await useCase.RemoveGroupGameAsync(database.Group.Id, Guid.NewGuid(), Token);
        await using (BoardgameTrackerDbContext verify = database.CreateDbContext())
            Assert.Single(await verify.GroupGames.ToArrayAsync(Token));
        await useCase.RemoveGroupGameAsync(database.Group.Id, other.Id, Token);
        await using BoardgameTrackerDbContext final = database.CreateDbContext();
        Assert.Empty(await final.GroupGames.ToArrayAsync(Token));
        Assert.Single(await final.GameSessions.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Persistence rejects duplicate composite key")]
    public async Task PersistenceRejectsDuplicateCompositeKeyAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await new AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, database.GameId, Token);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        var game = await db.Games.SingleAsync(game => game.Id == database.GameId, Token);
        db.GroupGames.Add(GroupGame.Create(database.Group, game));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
    }

    [Theory(DisplayName = "Persistence enforces foreign keys")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PersistenceEnforcesForeignKeysAsync(bool missingGroup) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Group group = missingGroup ? new("Missing", [database.First.Id]) : database.Group;
        Game game;
        if (missingGroup)
            game = await db.Games.SingleAsync(game => game.Id == database.GameId, Token);
        else
            game = new("other", "Other", "Other", 1, 8);

        db.GroupGames.Add(GroupGame.Create(group, game));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));
    }

    [Theory(DisplayName = "Archiving rechecks other games before saving")]
    [InlineData(GameSessionStatus.Running)]
    [InlineData(GameSessionStatus.Scoring)]
    [InlineData(GameSessionStatus.Completed)]
    public async Task ArchivingRechecksOtherGamesBeforeSavingAsync(GameSessionStatus status) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        EditGroupUseCase useCase = new(database);
        // Simulate an editor loaded before a session was started in another game.
        EditGroupDetails details = (await new GroupsQuery(database).GetEditDetailsAsync(database.Group.Id, cancellationToken: Token))!;
        Game other = new("other", "other", "other", 1, 8);
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            seed.Games.Add(other);
            seed.GroupGames.Add(GroupGame.Create(database.Group, other));
            await seed.SaveChangesAsync(Token);
        }
        await AddSessionAsync(database, other.Id, status);
        EditGroupCommand command = new(details.Group.Id, "Changed", true, [database.Second.Id, database.First.Id], [other.Id]);
        if (status == GameSessionStatus.Completed)
            await useCase.UpdateGroupAsync(command, Token);
        else
            await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.UpdateGroupAsync(command, Token));

        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Group group = await verify.Groups.Include(candidate => candidate.Players).SingleAsync(Token);
        bool allowed = status == GameSessionStatus.Completed;
        Assert.Equal(allowed ? "Changed" : details.Group.Name, group.Name);
        Assert.Equal(allowed, group.IsArchived);
        Assert.Equal(allowed ? 2 : 1, group.Players.Single(groupPlayer => groupPlayer.PlayerId == database.First.Id).DefaultOrder);
        Assert.Equal(allowed ? 1 : 2, group.Players.Single(groupPlayer => groupPlayer.PlayerId == database.Second.Id).DefaultOrder);
    }

    private static async Task<GameSession> AddSessionAsync(SliceDatabase database, Guid gameId, GameSessionStatus status) {
        GameSession gameSession = new(gameId, database.Group.Id, DateTimeOffset.UtcNow.AddHours(-2), [database.First.Id, database.Second.Id]);
        if (status != GameSessionStatus.Running)
            gameSession.BeginScoring(gameSession.StartedAt.AddHours(1));
        if (status == GameSessionStatus.Completed)
            gameSession.Complete(gameSession.StartedAt.AddHours(1));
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        db.GameSessions.Add(gameSession);
        await db.SaveChangesAsync(Token);
        return gameSession;
    }
}
