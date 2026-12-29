using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Application.Persistence;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;

/// <summary>Loads the recorded result and current card and zoo names for live scoring, history and corrections.</summary>
public sealed class ArkNovaGameSessionResultQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly ArkNovaContent _content;

    public ArkNovaGameSessionResultQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, ArkNovaContent content) {
        _contextFactory = contextFactory;
        _content = content;
    }

    public async Task<GameSessionStatus?> GetStatusAsync(Guid gameSessionId, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(token);
        return await db.GameSessions.Where(gameSession => gameSession.Id == gameSessionId && gameSession.Game.Key == ArkNovaGame.Key)
            .Select(gameSession => (GameSessionStatus?)gameSession.Status).SingleOrDefaultAsync(token);
    }

    public async Task<ArkNovaGameSessionResultData?> GetAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);

        GameSession? session = await dbContext.GameSessions
            .Include(gameSession => gameSession.Players
                .OrderBy(player => player.Order)
                .ThenBy(player => player.Player.Name))
            .ThenInclude(player => player.ArkNova)
            .SingleOrDefaultAsync(gameSession => gameSession.Id == gameSessionId && gameSession.Game.Key == ArkNovaGame.Key, cancellationToken);
        if (session == null)
            return null;

        ArkNovaGameSessionSpecialCardAssignment[] assignments = await dbContext.ArkNovaGameSessionSpecialCardAssignments
            .Where(card => card.GameSessionId == gameSessionId).ToArrayAsync(cancellationToken);
        IReadOnlyDictionary<int, string> zooPlanNamesByNumber = await _content.ReadZooPlanNamesAsync(dbContext, cancellationToken);
        IReadOnlyList<ArkNovaSpecialCardData> cardCatalog = await _content.ReadCardCatalogAsync(dbContext, true, cancellationToken);
        return new(session, assignments, zooPlanNamesByNumber, cardCatalog);
    }
}
