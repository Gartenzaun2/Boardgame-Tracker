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

    public async Task<ArkNovaRunningGameSessionData?> GetRunningGameSessionAsync(
        Guid gameSessionId,
        CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        GameSession? session = await dbContext.GameSessions
            .Include(s => s.Players.OrderBy(p => p.Order).ThenBy(p => p.Player.Name)).ThenInclude(p => p.ArkNova)
            .SingleOrDefaultAsync(s => s.Id == gameSessionId && s.Status == GameSessionStatus.Running
                && s.Game.Key == ArkNovaGame.Key, cancellationToken);
        return session is null ? null : new(session, await _content.ReadZooPlanNamesAsync(dbContext, cancellationToken));
    }
}

public sealed record ArkNovaRunningGameSessionData(GameSession Session, IReadOnlyDictionary<int, string> ZooPlanNames);
