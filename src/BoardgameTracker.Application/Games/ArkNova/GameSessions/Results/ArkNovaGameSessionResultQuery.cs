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
    public async Task<ArkNovaGameSessionResultData?> LoadGameSessionResultAsync(
        Guid gameSessionId,
        CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext dbContext =
            await contextFactory.CreateDbContextAsync(cancellationToken);

        var gameSession = await dbContext.GameSessions
            .Where(x => x.Id == gameSessionId && x.Game.Key == ArkNovaGame.Key)
            .Select(x => new
            {
                x.Id,
                x.Status,
                Timing = new GameSessionTiming(x.StartedAt, x.EndedAt, x.PausedAt, x.PausedDuration, x.AdministrationDuration),
                GroupName = x.Group.Name
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (gameSession is null)
        {
            return null;
        }

        var players = await (
            from gamePlayer in dbContext.GameSessionPlayers
            let arkPlayer = gamePlayer.ArkNova
            let color = gamePlayer.ColorSnapshot
            let player = gamePlayer.Player
            where gamePlayer.GameSessionId == gameSessionId && arkPlayer != null && color != null
            orderby gamePlayer.Order, player.Name
            select new ArkNovaGameSessionResultPlayerData(
                gamePlayer.PlayerId,
                player.Name,
                gamePlayer.Order,
                color!.Color,
                arkPlayer!.SelectedZooPlanNumber,
                arkPlayer!.Attractiveness,
                arkPlayer!.Conservation,
                arkPlayer!.Reputation,
                gamePlayer.Placement))
            .ToListAsync(cancellationToken);

        List<ArkNovaSpecialCardAssignmentData> specialCards = await dbContext.ArkNovaGameSessionSpecialCardAssignments
            .Where(x => x.GameSessionId == gameSessionId)
            .Select(x => new ArkNovaSpecialCardAssignmentData(x.PlayerId, x.SpecialCardId))
            .ToListAsync(cancellationToken);

        return new ArkNovaGameSessionResultData(
            gameSession.Id,
            gameSession.GroupName,
            gameSession.Status,
            gameSession.Timing,
            players,
            specialCards)
        {
            CardCatalog = await content.ReadCardCatalogAsync(dbContext, true, cancellationToken),
            ZooPlanNames = await content.ReadZooPlanNamesAsync(dbContext, cancellationToken)
        };
    }
}
