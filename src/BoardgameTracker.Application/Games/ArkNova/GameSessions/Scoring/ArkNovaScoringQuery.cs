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
            .Where(s => s.Id == gameSessionId && s.Game.Key == ArkNovaGame.Key)
            .SelectMany(s => s.Players).Include(p => p.Player).Include(p => p.ArkNova)
            .SingleOrDefaultAsync(p => p.PlayerId == playerId && p.ArkNova != null, token);
    }

    public async Task<ArkNovaGameSessionCompletionPlan> PrepareCompletionAsync(
        Guid gameSessionId,
        CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        GameSession session = await db.GameSessions.IgnoreAutoIncludes()
            .Include(s => s.Players).ThenInclude(p => p.ArkNova)
            .SingleAsync(s => s.Id == gameSessionId && s.Game.Key == ArkNovaGame.Key, cancellationToken);
        return ArkNovaGameSessionCompletionPlan.CreateForScoring(session);
    }
}
