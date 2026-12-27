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

    public async Task<ArkNovaPreparationData?> GetPreparationAsync(
        Guid groupId,
        CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        Group? group = await dbContext.Groups.Include(candidate => candidate.Players.OrderBy(member => member.DefaultOrder))
            .SingleOrDefaultAsync(candidate => candidate.Id == groupId, cancellationToken);
        if (group is null)
            return null;

        Guid? arkNovaGameId = await dbContext.Games
            .Where(game => game.Key == ArkNovaGame.Key)
            .Select(game => (Guid?)game.Id)
            .SingleOrDefaultAsync(cancellationToken);

        Dictionary<Guid, PlayerColor> colors = [];
        ArkNovaLastGameSession? lastGameSessionData = null;

        if (arkNovaGameId is Guid gameId) {
            colors = await dbContext.GroupGamePlayerColors
                .Where(color => color.GroupId == groupId && color.GameId == gameId)
                .ToDictionaryAsync(color => color.PlayerId, color => color.DefaultColor, cancellationToken);
            // SQLite cannot translate ORDER BY for DateTimeOffset. The number of
            // completed gameSessions for one group is small, so load the minimal
            // projection and choose the latest gameSession on the client.
            var groupGameSessions = await dbContext.GameSessions
                .Where(gameSession => gameSession.GroupId == groupId
                                  && gameSession.GameId == gameId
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

                lastGameSessionData = new ArkNovaLastGameSession(
                    lastGameSession.StartedAt,
                    placements);
            }
        }

        return new(group, colors, lastGameSessionData, await _content.ReadZooPlanNamesAsync(dbContext, cancellationToken));
    }
}

public sealed record ArkNovaPreparationData(Group Group, IReadOnlyDictionary<Guid, PlayerColor> DefaultColors,
    ArkNovaLastGameSession? LastGameSession, IReadOnlyDictionary<int, string> ZooPlanNames);

// Only the values required by the preparation rules are read for the previous session.
public sealed record ArkNovaLastGameSession(DateTimeOffset StartedAt, IReadOnlyList<ArkNovaPreviousPlacement> Placements);
