using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions;

/// <summary>Reads Ark Nova sessions for navigation, play, scoring and history.</summary>
public sealed class ArkNovaSessionQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly ArkNovaContent _content;

    public ArkNovaSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, ArkNovaContent content) {
        _contextFactory = contextFactory;
        _content = content;
    }

    public async Task<GameSessionStatus?> GetStatusAsync(Guid gameSessionId, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(token);
        return await db.GameSessions.Where(gameSession => gameSession.Id == gameSessionId && gameSession.Game.Key == ArkNovaGame.Key)
            .Select(gameSession => (GameSessionStatus?)gameSession.Status).SingleOrDefaultAsync(token);
    }

    /// <summary>Includes the card catalog and assignments regardless of the current session status.</summary>
    public async Task<ArkNovaGameSessionResultData?> GetResultAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var result = await LoadAsync(dbContext, gameSessionId, null, trackChanges: false, cancellationToken);
        if (result == null)
            return null;

        ArkNovaGameSessionSpecialCardAssignment[] assignments = await dbContext.ArkNovaGameSessionSpecialCardAssignments
            .Where(card => card.GameSessionId == gameSessionId).ToArrayAsync(cancellationToken);
        IReadOnlyDictionary<int, string> zooPlanNamesByNumber = await _content.ReadZooPlanNamesAsync(dbContext, cancellationToken);
        IReadOnlyList<ArkNovaSpecialCardData> cardCatalog = await _content.ReadCardCatalogAsync(dbContext, true, cancellationToken);
        return new(result.Value.Session, result.Value.Players, assignments, zooPlanNamesByNumber, cardCatalog);
    }

    public async Task<ArkNovaRunningGameSessionData?> GetRunningAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var result = await LoadAsync(dbContext, gameSessionId, GameSessionStatus.Running, trackChanges: false, cancellationToken);
        if (result == null)
            return null;

        IReadOnlyDictionary<int, string> zooPlanNamesByNumber = await _content.ReadZooPlanNamesAsync(dbContext, cancellationToken);
        return new(result.Value.Session, result.Value.Players, zooPlanNamesByNumber);
    }

    /// <summary>Loads one roster through the zoo plan rows, ordered for display.</summary>
    /// <remarks>
    /// The module has no session entity. Project both sides in one query so identity resolution
    /// connects each SessionPlayer to Session.Players without loading the same roster twice.
    /// The independent count detects missing module rows that a foreign key cannot prevent.
    /// </remarks>
    internal static async Task<(GameSession Session, ArkNovaGameSessionPlayer[] Players)?> LoadAsync(
        BoardgameTrackerDbContext db, Guid id, GameSessionStatus? status, bool trackChanges, CancellationToken token) {
        IQueryable<GameSession> sessions = db.GameSessions.IgnoreAutoIncludes();
        if (trackChanges)
            sessions = sessions.AsTracking();
        if (status.HasValue)
            sessions = sessions.Where(session => session.Status == status.Value);
        var result = await sessions.Include(session => session.Group).Include(session => session.Game)
            .Where(session => session.Id == id && session.Game.Key == ArkNovaGame.Key)
            .Select(session => new {
                Session = session,
                Count = session.Players.Count,
                Players = db.ArkNovaGameSessionPlayers
                    .Include(player => player.SessionPlayer).ThenInclude(player => player.Player)
                    .Where(player => player.GameSessionId == session.Id)
                    .OrderBy(player => player.SessionPlayer.Order).ThenBy(player => player.SessionPlayer.Player.Name)
                    .ToArray()
            }).SingleOrDefaultAsync(token);
        if (result == null)
            return null;
        if (result.Count == 0 || result.Players.Length != result.Count)
            throw new InvalidOperationException("Incomplete Ark Nova participants.");
        return (result.Session, result.Players);
    }
}

public sealed record ArkNovaRunningGameSessionData(GameSession Session, IReadOnlyList<ArkNovaGameSessionPlayer> Players, IReadOnlyDictionary<int, string> ZooPlanNamesByNumber);
