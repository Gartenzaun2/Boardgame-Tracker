using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Groups;

public sealed class ListGroupsQueryTests
{
    [Fact]
    public async Task ListGroupsAsync_RefreshesPausedIndicatorForTheSameOpenSession()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await new AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, database.GameId, token);
        GameSession session = await database.AddSessionAsync();
        ListGroupsQuery query = new(database);
        RunningGameSessionUseCase lifecycle = new(database);

        GroupListItem running = Assert.Single(await query.ListGroupsAsync(ArkNovaGame.Key, token));
        Assert.Equal(session.Id, running.OpenGameSessionId);
        Assert.False(running.IsOpenGameSessionPaused);
        await lifecycle.SetPausedAsync(session.Id, true, session.StartedAt.AddMinutes(10), token);
        GroupListItem paused = Assert.Single(await query.ListGroupsAsync(ArkNovaGame.Key, token));
        Assert.Equal(session.Id, paused.OpenGameSessionId);
        Assert.Equal(GameSessionStatus.Running, paused.OpenGameSessionStatus);
        Assert.True(paused.IsOpenGameSessionPaused);

        await lifecycle.SetPausedAsync(session.Id, false, session.StartedAt.AddMinutes(20), token);
        GroupListItem resumed = Assert.Single(await query.ListGroupsAsync(ArkNovaGame.Key, token));
        Assert.Equal(session.Id, resumed.OpenGameSessionId);
        Assert.Equal(GameSessionStatus.Running, resumed.OpenGameSessionStatus);
        Assert.False(resumed.IsOpenGameSessionPaused);
    }

    [Fact]
    public async Task ListGroupsAsync_ShowsRegularGroupsAndOnlyFiltersArchiveState()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Group archived = new("Archived", [database.First.Id]);
        archived.SetArchived(true);
        await using (BoardgameTrackerDbContext seed = database.CreateDbContext())
        {
            seed.Groups.Add(archived);
            var game = await seed.Games.SingleAsync(game => game.Id == database.GameId, token);
            seed.GroupGames.AddRange(GroupGame.Create(archived, game), GroupGame.Create(database.Group, game));
            await seed.SaveChangesAsync(token);
        }
        string gameKey;
        await using (BoardgameTrackerDbContext read = database.CreateDbContext())
            gameKey = await read.Games.Where(game => game.Id == database.GameId).Select(game => game.Key).SingleAsync(token);
        ListGroupsQuery query = new(database);
        GroupListItem active = Assert.Single(await query.ListGroupsAsync(gameKey, cancellationToken: token));
        Assert.Equal(database.Group.Id, active.Id);
        Assert.False(active.IsArchived);
        Assert.Equal(new[] { database.First.Name, database.Second.Name }, active.PlayerNames);
        IReadOnlyList<ManagedGroup> all = await new ListGroupsQuery(database).ListManagedGroupsAsync(includeArchived: true, cancellationToken: token);
        Assert.Equal(2, all.Count);
        Assert.Contains(all, group => group.Id == archived.Id && group.IsArchived);
    }
}
