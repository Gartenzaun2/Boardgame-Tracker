using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Groups;

public sealed class GroupsQueryTests {
    [Fact(DisplayName = "Open game sessions for other games or groups do not redirect selection")]
    public async Task IgnoreUnrelatedGameSessionsAsync() {
        CancellationToken token = TestContext.Current.CancellationToken;
        await using SliceDatabase database = await SliceDatabase.CreateAsync(assignGame: true);
        Game otherGame = new("other", "Other", "O", 1, 4);
        Group otherGroup = new("Other group", [database.First.Id]);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        db.AddRange(otherGame, otherGroup);
        db.GameSessions.Add(new(otherGame.Id, database.Group.Id, DateTimeOffset.UtcNow, [database.First.Id, database.Second.Id]));
        db.GameSessions.Add(new(database.GameId, otherGroup.Id, DateTimeOffset.UtcNow, [database.First.Id]));
        await db.SaveChangesAsync(token);

        GroupsQuery query = new(database);
        Assert.Null(await query.FindLatestOpenGameSessionForAssignedGroupAsync("ark-nova", database.Group.Id, token));
        await db.GroupGames.ExecuteDeleteAsync(token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => query.FindLatestOpenGameSessionForAssignedGroupAsync("ark-nova", database.Group.Id, token));
    }

    [Fact(DisplayName = "Group reload refreshes the pause indicator")]
    public async Task GroupReloadRefreshesPauseIndicatorAsync() {
        CancellationToken token = TestContext.Current.CancellationToken;
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await new AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, database.GameId, token);
        GameSession gameSession = await database.AddSessionAsync();
        GroupsQuery query = new(database);
        RunningGameSessionUseCase lifecycle = new(database);

        GroupGameSessionOverview running = Assert.Single(await query.ListAssignedByGameAsync(database.GameId, token));
        Assert.Equal(gameSession.Id, running.OpenGameSessionId);
        Assert.Equal(gameSession.StartedAt, running.LastStartedAt);
        Assert.False(running.IsOpenGameSessionPaused);
        await lifecycle.SetPausedAsync(gameSession.Id, true, gameSession.StartedAt.AddMinutes(10), token);
        GroupGameSessionOverview paused = Assert.Single(await query.ListAssignedByGameAsync(database.GameId, token));
        Assert.Equal(gameSession.Id, paused.OpenGameSessionId);
        Assert.Equal(GameSessionStatus.Running, paused.OpenGameSessionStatus);
        Assert.True(paused.IsOpenGameSessionPaused);
        Assert.Equal(gameSession.StartedAt, paused.LastStartedAt);

        await lifecycle.SetPausedAsync(gameSession.Id, false, gameSession.StartedAt.AddMinutes(20), token);
        GroupGameSessionOverview resumed = Assert.Single(await query.ListAssignedByGameAsync(database.GameId, token));
        Assert.Equal(gameSession.Id, resumed.OpenGameSessionId);
        Assert.Equal(GameSessionStatus.Running, resumed.OpenGameSessionStatus);
        Assert.False(resumed.IsOpenGameSessionPaused);
    }

    [Fact(DisplayName = "Assigned groups exclude archived groups even when management includes them")]
    public async Task ExcludeArchivedGroupsFromGameSelectionAsync() {
        CancellationToken token = TestContext.Current.CancellationToken;
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Group archived = new("Archived", [database.First.Id]);
        archived.IsArchived = true;
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext()) {
            seed.Groups.Add(archived);
            var game = await seed.Games.SingleAsync(game => game.Id == database.GameId, token);
            seed.GroupGames.AddRange(GroupGame.Create(archived, game), GroupGame.Create(database.Group, game));
            await seed.SaveChangesAsync(token);
        }
        GroupsQuery query = new(database);
        GroupGameSessionOverview active = Assert.Single(await query.ListAssignedByGameAsync(database.GameId, cancellationToken: token));
        Assert.Equal(database.Group.Id, active.Group.Id);
        Assert.False(active.Group.IsArchived);
        Assert.Null(active.LastStartedAt);
        Assert.Equal(new[] { database.First.Name, database.Second.Name }, active.Group.Players.Select(groupPlayer => groupPlayer.Player.Name));
        IReadOnlyList<Group> all = await new GroupsQuery(database).ListAsync(includeArchived: true, cancellationToken: token);
        Assert.Equal(2, all.Count);
        Assert.Contains(all, group => group.Id == archived.Id && group.IsArchived);
    }
}
