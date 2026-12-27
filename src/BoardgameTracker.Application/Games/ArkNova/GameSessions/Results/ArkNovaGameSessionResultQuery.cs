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

public sealed class ArkNovaGameSessionResultQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, ArkNovaContent content)
{
    public async Task<GameSessionStatus?> GetStatusAsync(Guid id, CancellationToken token = default)
    {
        await using BoardgameTrackerDbContext db = await contextFactory.CreateDbContextAsync(token);
        return await db.GameSessions.Where(s => s.Id == id && s.Game.Key == ArkNovaGame.Key)
            .Select(s => (GameSessionStatus?)s.Status).SingleOrDefaultAsync(token);
    }

    public async Task<ArkNovaGameSessionResultData?> LoadGameSessionResultAsync(
        Guid gameSessionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        await using BoardgameTrackerDbContext dbContext =
            await contextFactory.CreateDbContextAsync(cancellationToken);

        GameSession? session = await dbContext.GameSessions
            .Include(s => s.Players.OrderBy(p => p.Order).ThenBy(p => p.Player.Name)).ThenInclude(p => p.ArkNova)
            .SingleOrDefaultAsync(s => s.Id == gameSessionId && s.Game.Key == ArkNovaGame.Key, cancellationToken);
        if (session is null)
            return null;

        var assignments = await dbContext.ArkNovaGameSessionSpecialCardAssignments
            .Where(card => card.GameSessionId == gameSessionId).ToArrayAsync(cancellationToken);
        return new(session, assignments, await content.ReadZooPlanNamesAsync(dbContext, cancellationToken),
            await content.ReadCardCatalogAsync(dbContext, true, cancellationToken));
    }
}
