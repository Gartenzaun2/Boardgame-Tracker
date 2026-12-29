using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Persistence;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;

/// <summary>Reads live score inputs and previews the ranking without committing a result.</summary>
public sealed class ArkNovaScoringQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ArkNovaScoringQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<GameSessionPlayer?> GetScoringPlayerAsync(Guid gameSessionId, Guid playerId, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(token);
        return await db.GameSessions.IgnoreAutoIncludes()
            .Where(gameSession => gameSession.Id == gameSessionId && gameSession.Game.Key == ArkNovaGame.Key)
            .SelectMany(gameSession => gameSession.Players).Include(gameSessionPlayer => gameSessionPlayer.Player).Include(gameSessionPlayer => gameSessionPlayer.ArkNova)
            .SingleOrDefaultAsync(gameSessionPlayer => gameSessionPlayer.PlayerId == playerId && gameSessionPlayer.ArkNova != null, token);
    }

    public async Task<ArkNovaGameSessionCompletionPlan> PrepareCompletionAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        GameSession session = await db.GameSessions.IgnoreAutoIncludes()
            .Include(gameSession => gameSession.Players).ThenInclude(gameSessionPlayer => gameSessionPlayer.ArkNova)
            .SingleAsync(gameSession => gameSession.Id == gameSessionId && gameSession.Game.Key == ArkNovaGame.Key, cancellationToken);
        return ArkNovaGameSessionCompletionPlan.CreateForScoring(session);
    }
}
