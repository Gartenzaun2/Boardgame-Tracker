using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Groups;

/// <summary>Reads group assignments, ordered players and edit restrictions. Each overview covers only the requested game.</summary>
public sealed class GroupsQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public GroupsQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<IReadOnlyList<GroupGameSessionOverview>> ListAssignedByGameAsync(Guid gameId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameId, Guid.Empty);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);

        List<Group> groups = await ActiveAssignedGroupsWithOrderedPlayers(db, gameId).ToListAsync(cancellationToken);
        if (groups.Count == 0)
            return [];

        Guid[] groupIds = [.. groups.Select(group => group.Id)];
        IQueryable<GameSession> gameSessions = db.GameSessions
            .Where(gameSession => gameSession.GameId == gameId && groupIds.Contains(gameSession.GroupId));

        // Include starts of unfinished game sessions. SQLite cannot compare DateTimeOffset values by instant.
        var gameSessionStarts = await gameSessions
            .Select(gameSession => new { gameSession.GroupId, gameSession.StartedAt })
            .ToListAsync(cancellationToken);
        Dictionary<Guid, DateTimeOffset?> lastStartedAtByGroupId = gameSessionStarts
            .GroupBy(start => start.GroupId)
            .ToDictionary(group => group.Key, group => group.Max(start => (DateTimeOffset?)start.StartedAt));

        var openGameSessions = await gameSessions
            .Where(gameSession => GameSessionStatusSets.Open.Contains(gameSession.Status))
            .Select(gameSession => new {
                gameSession.GroupId, gameSession.Id, gameSession.Status, gameSession.ModifiedAt,
                IsPaused = gameSession.PausedAt != null
            }).ToListAsync(cancellationToken);
        var openGameSessionByGroupId = openGameSessions
            .GroupBy(gameSession => gameSession.GroupId)
            .ToDictionary(group => group.Key, group => group.MaxBy(gameSession => gameSession.ModifiedAt));

        List<GroupGameSessionOverview> overviews = [];
        foreach (Group group in groups) {
            var openGameSession = openGameSessionByGroupId.GetValueOrDefault(group.Id);
            DateTimeOffset? lastStartedAt = lastStartedAtByGroupId.GetValueOrDefault(group.Id);
            overviews.Add(new(group, lastStartedAt, openGameSession?.Id, openGameSession?.Status, openGameSession?.IsPaused == true));
        }

        return overviews.OrderByDescending(overview => overview.OpenGameSessionId.HasValue)
            .ThenByDescending(overview => overview.LastStartedAt)
            .ThenBy(overview => overview.Group.Name)
            .ToArray();
    }

    /// <summary>
    /// Returns the active, assigned group in default player order only if the player count is valid
    /// and this game has no open game session for the group. Start requests track the roster in
    /// the caller's transaction. Historical game sessions are independent of current assignments.
    /// </summary>
    /// <remarks>
    /// Membership is fixed, but while preparation is open the group may be archived, the
    /// assignment removed, player limits changed or another game session started. Repeat the
    /// query inside the start transaction so validation and creation use the same current
    /// state. Tracking also keeps existing players out of the inserts for the new graph.
    /// </remarks>
    internal static async Task<Group?> FindEligibleForGameSessionStartAsync(BoardgameTrackerDbContext db, Game game, Guid groupId, bool trackChanges, CancellationToken cancellationToken) {
        IQueryable<Group> groups = ActiveAssignedGroupsWithOrderedPlayers(db, game.Id);
        if (trackChanges)
            groups = groups.AsTracking();

        Group? group = await groups
            .Where(group => group.Id == groupId && !db.GameSessions.Any(gameSession => gameSession.GroupId == group.Id
                && gameSession.GameId == game.Id && GameSessionStatusSets.Open.Contains(gameSession.Status)))
            .SingleOrDefaultAsync(cancellationToken);
        return group != null && game.SupportsPlayerCount(group.Players.Count) ? group : null;
    }

    /// <summary>
    /// Returns the most recently modified open game session, or null if none exists.
    /// Throws if the group is archived, missing or no longer assigned to the game.
    /// </summary>
    public async Task<OpenGameSession?> FindLatestOpenGameSessionForAssignedGroupAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        bool isAssigned = await db.Groups.AnyAsync(group => group.Id == groupId && !group.IsArchived
            && db.GroupGames.Any(groupGame => groupGame.GroupId == group.Id
                && db.Games.Any(game => game.Id == groupGame.GameId && game.Key == gameKey)), cancellationToken);
        if (!isAssigned)
            throw new InvalidOperationException("The selected group is unavailable for this game.");

        OpenGameSession[] openGameSessions = await GameSessionsQuery.ProjectOpen(
            db.GameSessions.Where(gameSession => gameSession.GroupId == groupId && gameSession.Game.Key == gameKey))
            .ToArrayAsync(cancellationToken);
        return openGameSessions.MaxBy(gameSession => gameSession.ModifiedAt);
    }

    public async Task<IReadOnlyList<Group>> ListAvailableForGameAsync(Game game, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<Group> availableGroups = db.Groups.Where(group => !group.IsArchived
            && group.Players.Count >= game.MinPlayers && group.Players.Count <= game.MaxPlayers
            && !db.GroupGames.Any(groupGame => groupGame.GameId == game.Id && groupGame.GroupId == group.Id));

        return await OrderedGroups(availableGroups).ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Group>> ListAsync(bool includeArchived = false, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await OrderedGroups(db.Groups.Where(group => includeArchived || !group.IsArchived)).ToArrayAsync(cancellationToken);
    }

    public async Task<PlayerAndGroupAvailability> GetPlayerAndGroupAvailabilityAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        bool hasPlayers = await db.Players.AnyAsync(cancellationToken);
        bool hasGroups = await db.Groups.AnyAsync(cancellationToken);

        return new(hasPlayers, hasGroups);
    }

    /// <summary>
    /// Loads the group with players in default order, including archived groups, and returns null if the group is missing.
    /// Includes assigned games and unassigned games that support the current player count.
    /// Open game sessions prevent archival and removal of the corresponding assignments.
    /// </summary>
    public async Task<EditGroupDetails?> GetEditDetailsAsync(Guid groupId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        Group? group = await WithOrderedPlayers(db.Groups)
            .SingleOrDefaultAsync(group => group.Id == groupId, cancellationToken);
        if (group == null)
            return null;

        EditGroupGame[] games = await db.Games.OrderBy(game => game.Key)
            .Select(game => new EditGroupGame(game,
                db.GroupGames.Any(assignment => assignment.GroupId == groupId && assignment.GameId == game.Id),
                !db.GameSessions.Any(gameSession => gameSession.GroupId == groupId && gameSession.GameId == game.Id
                    && GameSessionStatusSets.Open.Contains(gameSession.Status))))
            .ToArrayAsync(cancellationToken);

        EditGroupGame[] choices = [.. games.Where(game => game.IsAssigned || game.Game.SupportsPlayerCount(group.Players.Count))];
        return new(group, choices, games.All(game => game.CanRemove));
    }

    /// <summary>Matches exact membership, including archived groups, regardless of player order.</summary>
    public async Task<IReadOnlyList<Group>> FindByExactMembershipAsync(IReadOnlyList<CreateGroupPlayerInput> players, CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(players);
        if (players.Count == 0)
            throw new ArgumentException("A group must contain at least one player.", nameof(players));

        Guid[] playerIds = [.. players.Select(player => player.ExistingPlayerId).OfType<Guid>()];
        if (playerIds.Contains(Guid.Empty) || playerIds.Distinct().Count() != playerIds.Length)
            throw new ArgumentException("Existing players must have distinct nonempty IDs.", nameof(players));

        // Unsaved players are new identities, even if their draft names match local names.
        if (playerIds.Length != players.Count)
            return [];

        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<Group> matches = db.Groups.Where(group => group.Players.Count == playerIds.Length
            && group.Players.All(groupPlayer => playerIds.Contains(groupPlayer.PlayerId)));

        return await OrderedGroups(matches).ToArrayAsync(cancellationToken);
    }

    internal static async Task<Game[]> LoadSelectedGamesAsync(BoardgameTrackerDbContext db, Guid[] gameIds, CancellationToken cancellationToken) {
        if (gameIds.Length == 0)
            return [];

        Game[] games = await db.Games.Where(game => gameIds.Contains(game.Id)).ToArrayAsync(cancellationToken);
        if (games.Length != gameIds.Length)
            throw new InvalidOperationException("At least one selected game does not exist.");
        return games;
    }

    internal static Task<Guid[]> ListAssignedGameIdsAsync(BoardgameTrackerDbContext db, Guid groupId, CancellationToken cancellationToken)
        => db.GroupGames.Where(assignment => assignment.GroupId == groupId)
            .Select(assignment => assignment.GameId).ToArrayAsync(cancellationToken);

    private static IQueryable<Group> ActiveAssignedGroupsWithOrderedPlayers(BoardgameTrackerDbContext db, Guid gameId)
        => WithOrderedPlayers(db.Groups.Where(group => !group.IsArchived && db.GroupGames.Any(groupGame =>
            groupGame.GroupId == group.Id && groupGame.GameId == gameId)));

    private static IQueryable<Group> OrderedGroups(IQueryable<Group> groups)
        => WithOrderedPlayers(groups.OrderBy(group => group.Name).ThenBy(group => group.Id));

    private static IQueryable<Group> WithOrderedPlayers(IQueryable<Group> groups)
        => groups.Include(group => group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder));
}

/// <summary>Distinguishes an empty database from a game with no assigned groups.</summary>
public sealed record PlayerAndGroupAvailability(bool HasPlayers, bool HasGroups);

public sealed record GroupGameSessionOverview(Group Group, DateTimeOffset? LastStartedAt, Guid? OpenGameSessionId, GameSessionStatus? OpenGameSessionStatus, bool IsOpenGameSessionPaused);

public sealed record EditGroupDetails(Group Group, IReadOnlyList<EditGroupGame> Games, bool CanArchive);
public sealed record EditGroupGame(Game Game, bool IsAssigned, bool CanRemove);
