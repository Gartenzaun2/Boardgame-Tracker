using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Core.Groups;

namespace BoardgameTracker.Application.Groups;

/// <summary>
/// EF Core implementation of the game-context group-overview read projection.
/// Groups remain game-independent; gameSession metadata is filtered to the selected game.
/// </summary>
public sealed class ListGroupsQuery(
    IDbContextFactory<BoardgameTrackerDbContext> contextFactory)
{
    public async Task<IReadOnlyList<GroupListItem>> ListGroupsAsync(
        Guid gameId,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(gameId, Guid.Empty);

        await using BoardgameTrackerDbContext dbContext =
            await contextFactory.CreateDbContextAsync(cancellationToken);

        var groups = await dbContext.Groups
            .Where(group => !group.IsArchived && dbContext.GroupGames.Any(assignment =>
                assignment.GroupId == group.Id && assignment.GameId == gameId))
            .Include(group => group.Players.OrderBy(member => member.DefaultOrder)).ToListAsync(cancellationToken);
        Guid[] groupIds = [.. groups.Select(group => group.Id)];
        if (groupIds.Length == 0)
            return [];

        List<GroupGameSessionDateProjection> gameSessionDates = await dbContext.GameSessions
                .Where(gameSession => groupIds.Contains(gameSession.GroupId)
                                  && gameSession.GameId == gameId)
                .Select(gameSession => new GroupGameSessionDateProjection(gameSession.GroupId, gameSession.StartedAt))
                .ToListAsync(cancellationToken);

        Dictionary<Guid, DateTimeOffset?> lastPlayedByGroup = gameSessionDates
            .GroupBy(gameSession => gameSession.GroupId)
            .ToDictionary(
                group => group.Key,
                group => (DateTimeOffset?)group.Max(gameSession => gameSession.StartedAt));

        List<GroupOpenGameSessionProjection> openGameSessions = await dbContext.GameSessions
                .Where(gameSession => groupIds.Contains(gameSession.GroupId)
                                  && gameSession.GameId == gameId)
                .Where(gameSession => gameSession.Status == GameSessionStatus.Running
                               || gameSession.Status == GameSessionStatus.Scoring)
                .Select(gameSession => new GroupOpenGameSessionProjection(
                    gameSession.GroupId,
                    gameSession.Id,
                    gameSession.Status,
                    gameSession.ModifiedAt,
                    gameSession.PausedAt != null))
                .ToListAsync(cancellationToken);

        var openGameSessionByGroup = openGameSessions
            .GroupBy(gameSession => gameSession.GroupId)
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(gameSession => gameSession.ModifiedAt).First());

        return
        [
            .. groups
                .Select(group =>
                {
                    GroupOpenGameSessionProjection? openGameSession = openGameSessionByGroup.GetValueOrDefault(group.Id);

                    return new GroupListItem(
                        group,
                        lastPlayedByGroup.GetValueOrDefault(group.Id),
                        openGameSession?.Id,
                        openGameSession?.Status,
                        openGameSession?.IsPaused == true);
                })
                .OrderByDescending(group => group.OpenGameSessionId.HasValue)
                .ThenByDescending(group => group.LastPlayedAt)
                .ThenBy(group => group.Group.Name)
        ];
    }

    // Recheck the assignment and open session at navigation time without loading the complete list.
    public async Task<(Guid? Id, GameSessionStatus? Status)> GetOpenSessionAsync(string gameKey, Guid groupId, CancellationToken token = default)
    {
        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(token);
        if (!await db.Groups.AnyAsync(g => g.Id == groupId && !g.IsArchived && db.GroupGames.Any(a => a.GroupId == g.Id
            && db.Games.Any(game => game.Id == a.GameId && game.Key == gameKey)), token))
            throw new InvalidOperationException("The selected group is unavailable for this game.");
        var sessions = await db.GameSessions
            .Where(s => s.GroupId == groupId && s.Game.Key == gameKey &&
                (s.Status == GameSessionStatus.Running || s.Status == GameSessionStatus.Scoring))
            .Select(s => new { s.Id, s.Status, s.ModifiedAt }).ToArrayAsync(token);
        var current = sessions.MaxBy(s => s.ModifiedAt);
        return (current?.Id, current?.Status);
    }

    public async Task<IReadOnlyList<Group>> GetAvailableGroupsAsync(Game game, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await OrderedGroups(db.Groups.Where(group => !group.IsArchived
            && group.Players.Count >= game.MinPlayers && group.Players.Count <= game.MaxPlayers
            && !db.GroupGames.Any(assignment => assignment.GameId == game.Id && assignment.GroupId == group.Id)))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Group>> ListManagedGroupsAsync(bool includeArchived = false, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await OrderedGroups(db.Groups.Where(group => includeArchived || !group.IsArchived))
            .ToArrayAsync(cancellationToken);
    }

    private static IQueryable<Group> OrderedGroups(IQueryable<Group> groups)
        => groups.OrderBy(group => group.Name).ThenBy(group => group.Id)
            .Include(group => group.Players.OrderBy(member => member.DefaultOrder));

    public async Task<GroupPresence> GetPresenceAsync(CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return new(await db.Players.AnyAsync(cancellationToken), await db.Groups.AnyAsync(cancellationToken));
    }

    private sealed record GroupGameSessionDateProjection(Guid GroupId, DateTimeOffset StartedAt);

    private sealed record GroupOpenGameSessionProjection(
        Guid GroupId,
        Guid Id,
        GameSessionStatus Status,
        DateTimeOffset ModifiedAt,
        bool IsPaused);
}

/// <summary>
/// Screen-oriented Application read model for one group in the group overview.
/// </summary>
public sealed record GroupPresence(bool HasPlayers, bool HasGroups);

public sealed record GroupListItem(
    Group Group,
    DateTimeOffset? LastPlayedAt,
    Guid? OpenGameSessionId,
    GameSessionStatus? OpenGameSessionStatus,
    bool IsOpenGameSessionPaused);
