using BoardgameTracker.Application.Groups;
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

    public async Task<ArkNovaPreparationData?> GetAsync(Guid groupId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        Game? game = await db.Games.SingleOrDefaultAsync(game => game.Key == ArkNovaGame.Key, cancellationToken);
        if (game == null)
            return null;

        Group? group = await GroupsQuery.FindEligibleForGameSessionStartAsync(db, game, groupId, trackChanges: false, cancellationToken);
        if (group == null)
            return null;

        ArkNovaLastGameSession? lastGameSessionData = null;
        var (orderedPlayers, colorsByPlayerId) = await GroupGameDefaults.LoadAsync(db, group, game.Id, cancellationToken);

        // SQLite cannot sort DateTimeOffset by instant. Compare only the projected starts in memory.
        var groupGameSessions = await db.GameSessions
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

        if (lastGameSession != null) {
            ArkNovaPreviousPlacement[] placements = await (
                from result in db.ArkNovaGameSessionPlayers
                let gameSessionPlayer = result.SessionPlayer
                let player = gameSessionPlayer.Player
                where gameSessionPlayer.GameSessionId == lastGameSession.Id
                      && gameSessionPlayer.Placement != null
                orderby gameSessionPlayer.Placement, player.Name
                select new ArkNovaPreviousPlacement(
                    player.Id,
                    player.Name,
                    gameSessionPlayer.Placement!.Value, result.Attractiveness, result!.Conservation))
                .ToArrayAsync(cancellationToken);

            lastGameSessionData = new(lastGameSession.Id, lastGameSession.StartedAt, placements);
        }

        IReadOnlyDictionary<int, string> zooPlanNames = await _content.ReadZooPlanNamesAsync(db, cancellationToken);
        return new(group, orderedPlayers, colorsByPlayerId, lastGameSessionData, zooPlanNames);
    }
}

public sealed record ArkNovaPreparationData(Group Group, IReadOnlyList<GroupPlayer> OrderedPlayers, IReadOnlyDictionary<Guid, PlayerColor> DefaultColorsByPlayerId,
    ArkNovaLastGameSession? LastGameSession, IReadOnlyDictionary<int, string> ZooPlanNamesByNumber);

// Only the values required by the preparation rules are read for the previous gameSession.
public sealed record ArkNovaLastGameSession(Guid Id, DateTimeOffset StartedAt, IReadOnlyList<ArkNovaPreviousPlacement> Placements);
