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
        string gameKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameKey);

        await using BoardgameTrackerDbContext dbContext =
            await contextFactory.CreateDbContextAsync(cancellationToken);

        Guid? gameId = await dbContext.Games.Where(game => game.Key == gameKey)
            .Select(game => (Guid?)game.Id).SingleOrDefaultAsync(cancellationToken);
        if (gameId is null)
            return [];

        var groups = await dbContext.Groups
            .Where(group => !group.IsArchived && dbContext.GroupGames.Any(assignment =>
                assignment.GroupId == group.Id && assignment.GameId == gameId.Value))
            .Select(group => new {
                group.Id, group.Name, group.IsArchived,
                PlayerNames = group.Players.OrderBy(member => member.DefaultOrder).Select(member => member.Player.Name).ToArray()
            }).ToListAsync(cancellationToken);
        Guid[] groupIds = [.. groups.Select(group => group.Id)];
        if (groupIds.Length == 0)
            return [];

        List<GroupGameSessionDateProjection> gameSessionDates = await dbContext.GameSessions
                .Where(gameSession => groupIds.Contains(gameSession.GroupId)
                                  && gameSession.GameId == gameId.Value)
                .Select(gameSession => new GroupGameSessionDateProjection(gameSession.GroupId, gameSession.StartedAt))
                .ToListAsync(cancellationToken);

        Dictionary<Guid, DateTimeOffset?> lastPlayedByGroup = gameSessionDates
            .GroupBy(gameSession => gameSession.GroupId)
            .ToDictionary(
                group => group.Key,
                group => (DateTimeOffset?)group.Max(gameSession => gameSession.StartedAt));

        List<GroupOpenGameSessionProjection> openGameSessions = await dbContext.GameSessions
                .Where(gameSession => groupIds.Contains(gameSession.GroupId)
                                  && gameSession.GameId == gameId.Value)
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
                    string[] playerNames = group.PlayerNames;
                    GroupOpenGameSessionProjection? openGameSession = openGameSessionByGroup.GetValueOrDefault(group.Id);

                    return new GroupListItem(
                        group.Id,
                        group.Name,
                        group.IsArchived,
                        playerNames.Length,
                        playerNames,
                        lastPlayedByGroup.GetValueOrDefault(group.Id),
                        openGameSession?.Id,
                        openGameSession?.Status,
                        openGameSession?.IsPaused == true);
                })
                .OrderByDescending(group => group.OpenGameSessionId.HasValue)
                .ThenByDescending(group => group.LastPlayedAt)
                .ThenBy(group => group.Name)
        ];
    }

    public async Task<IReadOnlyList<ManagedGroup>> GetAvailableGroupsAsync(string gameKey, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var game = await db.Games.Where(game => game.Key == gameKey)
            .Select(game => new { game.Id, game.MinPlayers, game.MaxPlayers }).SingleAsync(cancellationToken);
        return await ProjectManagedGroups(db.Groups.Where(group => !group.IsArchived
            && group.Players.Count >= game.MinPlayers && group.Players.Count <= game.MaxPlayers
            && !db.GroupGames.Any(assignment => assignment.GameId == game.Id && assignment.GroupId == group.Id)))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ManagedGroup>> ListManagedGroupsAsync(bool includeArchived = false, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await ProjectManagedGroups(db.Groups.Where(group => includeArchived || !group.IsArchived))
            .ToArrayAsync(cancellationToken);
    }

    private static IQueryable<ManagedGroup> ProjectManagedGroups(IQueryable<Group> groups)
        => groups.OrderBy(group => group.Name).ThenBy(group => group.Id)
            .Select(group => new ManagedGroup(group.Id, group.Name, group.IsArchived,
                group.Players.OrderBy(member => member.DefaultOrder).Select(member => member.Player.Name).ToArray()));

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
    Guid Id,
    string Name,
    bool IsArchived,
    int PlayerCount,
    IReadOnlyList<string> PlayerNames,
    DateTimeOffset? LastPlayedAt,
    Guid? OpenGameSessionId,
    GameSessionStatus? OpenGameSessionStatus,
    bool IsOpenGameSessionPaused);

public sealed record ManagedGroup(Guid Id, string Name, bool IsArchived, IReadOnlyList<string> PlayerNames);
