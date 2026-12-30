using BoardgameTracker.Application.History;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Combines the current roster and color defaults with the last completed result for this game and group.</summary>
public sealed class ManualPreparationQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ManualPreparationQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<ManualPreparationData> GetAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        (ManualGame configuration, Group group) = await LoadEligibleGameAndGroupAsync(db, gameKey, groupId, trackChanges: false, cancellationToken);

        var (orderedGroupPlayers, colorsByPlayerId) = await GroupGameDefaults.LoadAsync(db, group, configuration.GameId, cancellationToken);

        CompletedSessionStart? last = await CompletedGameSessionsQuery.FindLatestStartAsync(db, configuration.GameId, groupId, cancellationToken);
        ManualGameSession? lastGameSession = null;
        if (last != null)
            lastGameSession = await db.ManualGameSessions.IgnoreAutoIncludes()
                .Include(manualSession => manualSession.GameSession).ThenInclude(gameSession => gameSession.Players).ThenInclude(sessionPlayer => sessionPlayer.Player)
                .SingleAsync(manualSession => manualSession.GameSessionId == last.Id, cancellationToken);

        return new(configuration, group, orderedGroupPlayers, colorsByPlayerId, lastGameSession);
    }

    /// <summary>Loads the current manual rules and eligible roster together. Throws if either is unavailable.</summary>
    internal static async Task<(ManualGame Configuration, Group Group)> LoadEligibleGameAndGroupAsync(BoardgameTrackerDbContext db, string gameKey, Guid groupId, bool trackChanges, CancellationToken cancellationToken) {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameKey);
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        if (!ManualGame.MatchesKey(gameKey))
            throw new InvalidOperationException("The selected game does not belong to ManualGames.");

        IQueryable<ManualGame> games = trackChanges ? db.ManualGames.AsTracking() : db.ManualGames;
        ManualGame configuration = await games.SingleOrDefaultAsync(manual => manual.Game.Key == gameKey, cancellationToken)
            ?? throw new InvalidOperationException("Manual game configuration is missing.");
        Group group = await GroupsQuery.FindEligibleForGameSessionStartAsync(db, configuration.Game, groupId, trackChanges, cancellationToken)
            ?? throw new InvalidOperationException("The selected group is unavailable for a new game session.");
        return (configuration, group);
    }
}

/// <summary>LastGameSession is the most recently started completed game session for this game and group.</summary>
public sealed record ManualPreparationData(ManualGame Configuration, Group Group, IReadOnlyList<GroupPlayer> OrderedPlayers,
    IReadOnlyDictionary<Guid, PlayerColor> DefaultColorsByPlayerId, ManualGameSession? LastGameSession);
