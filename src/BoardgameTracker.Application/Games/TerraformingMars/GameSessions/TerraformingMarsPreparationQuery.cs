using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.GameSessions;

/// <summary>Combines the current roster and color defaults with the most recently started completed result for this game and group.</summary>
public sealed class TerraformingMarsPreparationQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public TerraformingMarsPreparationQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<TerraformingMarsPreparationData> GetAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        (Game configuration, Group group) = await LoadEligibleGameAndGroupAsync(db, gameKey, groupId, trackChanges: false, cancellationToken);

        Dictionary<Guid, PlayerColor> colorsByPlayerId = await db.GroupGamePlayerColors
            .Where(color => color.GroupId == groupId && color.GameId == configuration.Id)
            .ToDictionaryAsync(color => color.PlayerId, color => color.DefaultColor, cancellationToken);

        // SQLite cannot order DateTimeOffset values by instant. Compare the projected starts in memory.
        (Guid GameSessionId, DateTimeOffset StartedAt)[] completedSessions = await db.GameSessions
            .Where(gameSession => gameSession.GameId == configuration.Id && gameSession.GroupId == groupId && gameSession.Status == GameSessionStatus.Completed)
            .Select(gameSession => ValueTuple.Create(gameSession.Id, gameSession.StartedAt))
            .ToArrayAsync(cancellationToken);
        Guid? lastGameSessionId = completedSessions
            .OrderByDescending(gameSession => gameSession.StartedAt)
            .ThenBy(gameSession => gameSession.GameSessionId)
            .Select(gameSession => (Guid?)gameSession.GameSessionId)
            .FirstOrDefault();

        TerraformingMarsGameSession? lastGameSession = null;
        if (lastGameSessionId.HasValue)
            lastGameSession = await db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes()
                .Include(detail => detail.Session).ThenInclude(gameSession => gameSession.Players).ThenInclude(player => player.Player)
                .Include(detail => detail.Session).ThenInclude(gameSession => gameSession.Players).ThenInclude(player => player.TerraformingMars)
                .SingleAsync(detail => detail.GameSessionId == lastGameSessionId.Value, cancellationToken);

        return new(configuration, group, colorsByPlayerId, lastGameSession);
    }

    /// <summary>Loads the current game metadata and eligible roster together. Throws if either is unavailable.</summary>
    internal static async Task<(Game Configuration, Group Group)> LoadEligibleGameAndGroupAsync(BoardgameTrackerDbContext db, string gameKey, Guid groupId, bool trackChanges, CancellationToken cancellationToken) {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameKey);
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        if (gameKey != TerraformingMarsGame.Key)
            throw new InvalidOperationException("Unexpected game.");

        IQueryable<Game> games = trackChanges ? db.Games.AsTracking() : db.Games;
        Game configuration = await games.SingleAsync(game => game.Key == gameKey, cancellationToken);
        Group group = await GroupsQuery.FindEligibleForGameSessionStartAsync(db, configuration, groupId, trackChanges, cancellationToken)
            ?? throw new InvalidOperationException("The selected group is unavailable for a new game session.");
        return (configuration, group);
    }
}

/// <summary>LastGameSession is the most recently started completed game session for this game and group.</summary>
public sealed record TerraformingMarsPreparationData(Game Configuration, Group Group, IReadOnlyDictionary<Guid, PlayerColor> DefaultColorsByPlayerId, TerraformingMarsGameSession? LastGameSession);
