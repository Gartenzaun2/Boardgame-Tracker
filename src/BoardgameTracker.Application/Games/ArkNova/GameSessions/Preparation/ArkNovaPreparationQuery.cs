using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Setup;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.Preparation;

/// <summary>
/// EF Core projection for Ark Nova preparation data, including group defaults and the last completed game session.
/// </summary>
public sealed class ArkNovaPreparationQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly ArkNovaContent _content;

    public ArkNovaPreparationQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, ArkNovaContent content) {
        _contextFactory = contextFactory;
        _content = content;
    }

    public async Task<ArkNovaPreparationData?> GetPreparationAsync(Guid groupId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        Game? game = await dbContext.Games.SingleOrDefaultAsync(game => game.Key == ArkNovaGame.Key, cancellationToken);
        if (game == null)
            return null;

        Group? group = await GameSessionStartGroup.FindAsync(dbContext, dbContext.Groups, game, groupId, cancellationToken);
        if (group == null)
            return null;

        ArkNovaLastGameSession? lastGameSessionData = null;
        Dictionary<Guid, PlayerColor> colors = await dbContext.GroupGamePlayerColors
            .Where(color => color.GroupId == groupId && color.GameId == game.Id)
            .ToDictionaryAsync(color => color.PlayerId, color => color.DefaultColor, cancellationToken);

        // SQLite cannot sort DateTimeOffset by instant. Compare only the projected starts in memory.
        var groupGameSessions = await dbContext.GameSessions
            .Where(gameSession => gameSession.GroupId == groupId
                              && gameSession.GameId == game.Id
                              && gameSession.Status == GameSessionStatus.Completed)
            .Select(gameSession => new {
                gameSession.Id,
                gameSession.StartedAt
            })
            .ToArrayAsync(cancellationToken);

        var lastGameSession = groupGameSessions
            .OrderByDescending(gameSession => gameSession.StartedAt)
            .FirstOrDefault();

        if (lastGameSession is not null) {
            ArkNovaPreviousPlacement[] placements = await (
                from gameSessionPlayer in dbContext.GameSessionPlayers
                let player = gameSessionPlayer.Player
                let result = gameSessionPlayer.ArkNova
                where result != null && gameSessionPlayer.GameSessionId == lastGameSession.Id
                      && gameSessionPlayer.Placement != null
                orderby gameSessionPlayer.Placement, player.Name
                select new ArkNovaPreviousPlacement(
                    player.Id,
                    player.Name,
                    gameSessionPlayer.Placement!.Value, result!.Attractiveness, result!.Conservation))
                .ToArrayAsync(cancellationToken);

            lastGameSessionData = new(lastGameSession.StartedAt, placements);
        }

        IReadOnlyDictionary<int, string> zooPlanNames = await _content.ReadZooPlanNamesAsync(dbContext, cancellationToken);
        return new(group, colors, lastGameSessionData, zooPlanNames);
    }
}

public sealed record ArkNovaPreparationData(Group Group, IReadOnlyDictionary<Guid, PlayerColor> DefaultColors,
    ArkNovaLastGameSession? LastGameSession, IReadOnlyDictionary<int, string> ZooPlanNames);

// Only the values required by the preparation rules are read for the previous session.
public sealed record ArkNovaLastGameSession(DateTimeOffset StartedAt, IReadOnlyList<ArkNovaPreviousPlacement> Placements);
