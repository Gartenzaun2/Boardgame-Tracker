using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Core.Groups;

namespace BoardgameTracker.Application.Groups;

/// <summary>
/// Loads group membership, assignment choices and duplicate matches for management and play.
/// Only the play overview limits the last played date to the selected game.
/// </summary>
public sealed class GroupsQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public GroupsQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<IReadOnlyList<GroupListItem>> ListGroupsAsync(
        Guid gameId,
        CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameId, Guid.Empty);

        await using BoardgameTrackerDbContext dbContext =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        List<Group> groups = await dbContext.Groups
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
                .Where(gameSession => GameSessionStatusSets.Open.Contains(gameSession.Status))
                .Select(gameSession => new GroupOpenGameSessionProjection(
                    gameSession.GroupId,
                    gameSession.Id,
                    gameSession.Status,
                    gameSession.ModifiedAt,
                    gameSession.PausedAt != null))
                .ToListAsync(cancellationToken);

        Dictionary<Guid, GroupOpenGameSessionProjection> openGameSessionByGroup = openGameSessions
            .GroupBy(gameSession => gameSession.GroupId)
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(gameSession => gameSession.ModifiedAt).First());

        return
        [
            .. groups
                .Select(group => {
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
    public async Task<(Guid? Id, GameSessionStatus? Status)> GetOpenSessionAsync(string gameKey, Guid groupId, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(token);
        if (!await db.Groups.AnyAsync(g => g.Id == groupId && !g.IsArchived && db.GroupGames.Any(a => a.GroupId == g.Id
            && db.Games.Any(game => game.Id == a.GameId && game.Key == gameKey)), token))
            throw new InvalidOperationException("The selected group is unavailable for this game.");
        var sessions = await db.GameSessions
            .Where(s => s.GroupId == groupId && s.Game.Key == gameKey &&
                (GameSessionStatusSets.Open.Contains(s.Status)))
            .Select(s => new { s.Id, s.Status, s.ModifiedAt }).ToArrayAsync(token);
        var current = sessions.MaxBy(s => s.ModifiedAt);
        return (current?.Id, current?.Status);
    }

    public async Task<IReadOnlyList<Group>> GetAvailableGroupsAsync(Game game, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await OrderedGroups(db.Groups.Where(group => !group.IsArchived
            && group.Players.Count >= game.MinPlayers && group.Players.Count <= game.MaxPlayers
            && !db.GroupGames.Any(assignment => assignment.GameId == game.Id && assignment.GroupId == group.Id)))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Group>> ListManagedGroupsAsync(bool includeArchived = false, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await OrderedGroups(db.Groups.Where(group => includeArchived || !group.IsArchived))
            .ToArrayAsync(cancellationToken);
    }

    private static IQueryable<Group> OrderedGroups(IQueryable<Group> groups)
        => groups.OrderBy(group => group.Name).ThenBy(group => group.Id)
            .Include(group => group.Players.OrderBy(member => member.DefaultOrder));

    public async Task<GroupPresence> GetPresenceAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return new(await db.Players.AnyAsync(cancellationToken), await db.Groups.AnyAsync(cancellationToken));
    }

    /// <summary>Loads the ordered roster and game choices together. Open games lock removal and prevent archival.</summary>
    public async Task<EditGroupDetails?> GetAsync(Guid groupId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        Group? group = await db.Groups.Include(group => group.Players.OrderBy(member => member.DefaultOrder))
            .SingleOrDefaultAsync(group => group.Id == groupId, cancellationToken);
        if (group is null)
            return null;
        Guid[] assignedIds = await db.GroupGames.Where(assignment => assignment.GroupId == groupId)
            .Select(assignment => assignment.GameId).ToArrayAsync(cancellationToken);
        Guid[] openGameIds = await db.GameSessions.Where(session => session.GroupId == groupId
            && GameSessionStatusSets.Open.Contains(session.Status))
            .Select(session => session.GameId).Distinct().ToArrayAsync(cancellationToken);
        EditGroupGame[] games = await db.Games.OrderBy(game => game.Key)
            .Select(game => new EditGroupGame(game, assignedIds.Contains(game.Id), !openGameIds.Contains(game.Id)))
            .ToArrayAsync(cancellationToken);
        return new(group,
            games.Where(game => game.IsAssigned || game.Game.SupportsPlayerCount(group.Players.Count)).ToArray(), openGameIds.Length == 0);
    }

    /// <summary>Matches exact membership, including archived groups, regardless of player order.</summary>
    public async Task<IReadOnlyList<Group>> FindDuplicatesAsync(
        IReadOnlyList<CreateGroupPlayerInput> players, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(players);
        if (players.Count == 0)
            throw new ArgumentException("A group must contain at least one player.", nameof(players));
        Guid[] ids = players.Where(player => player.ExistingPlayerId.HasValue).Select(player => player.ExistingPlayerId!.Value).ToArray();
        if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new ArgumentException("Existing players must have distinct nonempty IDs.", nameof(players));
        // Unsaved players are new identities, even if their draft names match local names.
        if (ids.Length != players.Count)
            return [];

        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Groups.Include(group => group.Players.OrderBy(member => member.DefaultOrder))
            .Where(group => group.Players.Count == ids.Length && group.Players.All(player => ids.Contains(player.PlayerId)))
            .OrderBy(group => group.Name).ThenBy(group => group.Id)
            .ToArrayAsync(cancellationToken);
    }

    private sealed record GroupGameSessionDateProjection(Guid GroupId, DateTimeOffset StartedAt);
    private sealed record GroupOpenGameSessionProjection(Guid GroupId, Guid Id, GameSessionStatus Status, DateTimeOffset ModifiedAt, bool IsPaused);
}

/// <summary>Distinguishes an empty database from a game with no assigned groups.</summary>
public sealed record GroupPresence(bool HasPlayers, bool HasGroups);

public sealed record GroupListItem(
    Group Group,
    DateTimeOffset? LastPlayedAt,
    Guid? OpenGameSessionId,
    GameSessionStatus? OpenGameSessionStatus,
    bool IsOpenGameSessionPaused);

public sealed record EditGroupDetails(Group Group, IReadOnlyList<EditGroupGame> Games, bool CanArchive);
public sealed record EditGroupGame(Game Game, bool IsAssigned, bool CanRemove);
