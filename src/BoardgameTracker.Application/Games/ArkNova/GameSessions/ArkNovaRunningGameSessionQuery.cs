using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.Games.ArkNova;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions;

/// <summary>
/// Loads the running session and localized zoo plan names.
/// </summary>
public sealed class ArkNovaRunningGameSessionQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly ArkNovaContent _content;

    public ArkNovaRunningGameSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, ArkNovaContent content) {
        _contextFactory = contextFactory;
        _content = content;
    }

    public async Task<ArkNovaRunningGameSessionData?> GetAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);

        GameSession? session = await dbContext.GameSessions
            .Include(gameSession => gameSession.Players
                .OrderBy(player => player.Order)
                .ThenBy(player => player.Player.Name))
            .ThenInclude(player => player.ArkNova)
            .SingleOrDefaultAsync(gameSession => gameSession.Id == gameSessionId && gameSession.Status == GameSessionStatus.Running
                && gameSession.Game.Key == ArkNovaGame.Key, cancellationToken);
        if (session == null)
            return null;

        IReadOnlyDictionary<int, string> zooPlanNamesByNumber = await _content.ReadZooPlanNamesAsync(dbContext, cancellationToken);
        return new(session, zooPlanNamesByNumber);
    }
}

public sealed record ArkNovaRunningGameSessionData(GameSession Session, IReadOnlyDictionary<int, string> ZooPlanNamesByNumber);
