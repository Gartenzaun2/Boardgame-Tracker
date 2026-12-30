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
        return new(result.Value.GameSession, result.Value.Players, assignments, zooPlanNamesByNumber, cardCatalog);
    }

    public async Task<ArkNovaRunningGameSessionData?> GetRunningAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);

        var result = await LoadAsync(dbContext, gameSessionId, GameSessionStatus.Running, trackChanges: false, cancellationToken);
        if (result == null)
            return null;

        IReadOnlyDictionary<int, string> zooPlanNamesByNumber = await _content.ReadZooPlanNamesAsync(dbContext, cancellationToken);
        return new(result.Value.GameSession, result.Value.Players, zooPlanNamesByNumber);
    }

    /// <summary>Loads one roster through the zoo plan rows, ordered for display.</summary>
    /// <remarks>
    /// The module has no session entity. Project both sides in one query so identity resolution
    /// connects each SessionPlayer to GameSession.Players without loading the same roster twice.
    /// The independent count detects missing module rows that a foreign key cannot prevent.
    /// </remarks>
    internal static async Task<(GameSession GameSession, ArkNovaGameSessionPlayer[] Players)?> LoadAsync(
        BoardgameTrackerDbContext db, Guid id, GameSessionStatus? status, bool trackChanges, CancellationToken token) {
        IQueryable<GameSession> gameSessions = db.GameSessions.IgnoreAutoIncludes();
        if (trackChanges)
            gameSessions = gameSessions.AsTracking();
        if (status.HasValue)
            gameSessions = gameSessions.Where(gameSession => gameSession.Status == status.Value);
        var result = await gameSessions.Include(gameSession => gameSession.Group).Include(gameSession => gameSession.Game)
            .Where(gameSession => gameSession.Id == id && gameSession.Game.Key == ArkNovaGame.Key)
            .Select(gameSession => new {
                GameSession = gameSession,
                Count = gameSession.Players.Count,
                Players = db.ArkNovaGameSessionPlayers
                    .Include(anSessionPlayer => anSessionPlayer.SessionPlayer).ThenInclude(sessionPlayer => sessionPlayer.Player)
                    .Where(anSessionPlayer => anSessionPlayer.GameSessionId == gameSession.Id)
                    .OrderBy(anSessionPlayer => anSessionPlayer.SessionPlayer.Order).ThenBy(anSessionPlayer => anSessionPlayer.SessionPlayer.Player.Name)
                    .ToArray()
            }).SingleOrDefaultAsync(token);
        if (result == null)
            return null;
        if (result.Count == 0 || result.Players.Length != result.Count)
            throw new InvalidOperationException("Incomplete Ark Nova participants.");
        return (result.GameSession, result.Players);
    }
}

public sealed record ArkNovaRunningGameSessionData(GameSession GameSession, IReadOnlyList<ArkNovaGameSessionPlayer> Players, IReadOnlyDictionary<int, string> ZooPlanNamesByNumber);
