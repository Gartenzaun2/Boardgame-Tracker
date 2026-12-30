using BoardgameTracker.Application.History;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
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

        var (orderedGroupPlayers, colorsByPlayerId) = await GroupGameDefaults.LoadAsync(db, group, configuration.Id, cancellationToken);

        CompletedSessionStart? last = await CompletedGameSessionsQuery.FindLatestStartAsync(db, configuration.Id, groupId, cancellationToken);
        TerraformingMarsGameSession? lastGameSession = null;
        if (last != null)
            lastGameSession = await db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes()
                .Include(tfmSession => tfmSession.GameSession).ThenInclude(gameSession => gameSession.Players).ThenInclude(sessionPlayer => sessionPlayer.Player)
                .SingleAsync(tfmSession => tfmSession.GameSessionId == last.Id, cancellationToken);

        return new(configuration, group, orderedGroupPlayers, colorsByPlayerId, lastGameSession);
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
public sealed record TerraformingMarsPreparationData(Game Configuration, Group Group, IReadOnlyList<GroupPlayer> OrderedPlayers, IReadOnlyDictionary<Guid, PlayerColor> DefaultColorsByPlayerId, TerraformingMarsGameSession? LastGameSession);
