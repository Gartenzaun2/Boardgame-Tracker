using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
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

        Dictionary<Guid, PlayerColor> colorsByPlayerId = await db.GroupGamePlayerColors
            .Where(color => color.GroupId == groupId && color.GameId == configuration.GameId)
            .ToDictionaryAsync(color => color.PlayerId, color => color.DefaultColor, cancellationToken);

        // SQLite cannot order DateTimeOffset values by instant. Compare the projected starts in memory.
        var completed = await db.GameSessions
            .Where(gameSession => gameSession.GameId == configuration.GameId && gameSession.GroupId == groupId && gameSession.Status == GameSessionStatus.Completed)
            .Select(gameSession => new { gameSession.Id, gameSession.StartedAt }).ToArrayAsync(cancellationToken);
        var last = completed.OrderByDescending(gameSession => gameSession.StartedAt).ThenBy(gameSession => gameSession.Id).FirstOrDefault();

        ManualGameSession? lastGameSession = null;
        if (last != null)
            lastGameSession = await db.ManualGameSessions.IgnoreAutoIncludes()
                .Include(detail => detail.Session).ThenInclude(gameSession => gameSession.Players).ThenInclude(player => player.Player)
                .Include(detail => detail.Session).ThenInclude(gameSession => gameSession.Players).ThenInclude(player => player.Manual)
                .SingleAsync(detail => detail.GameSessionId == last.Id, cancellationToken);

        return new(configuration, group, colorsByPlayerId, lastGameSession);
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
public sealed record ManualPreparationData(ManualGame Configuration, Group Group,
    IReadOnlyDictionary<Guid, PlayerColor> DefaultColorsByPlayerId, ManualGameSession? LastGameSession);
