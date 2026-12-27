using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.GameSessions;

/// <summary>
/// Resolves a remembered game for navigation. Missing or completed games have no resume target.
/// </summary>
public sealed class OpenGameSessionQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public OpenGameSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<OpenGameSession?> GetAsync(
        Guid gameSessionId,
        CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext =
            await _contextFactory.CreateDbContextAsync(cancellationToken);

        return await GetAsync(dbContext, gameSessionId, cancellationToken);
    }

    internal static Task<OpenGameSession?> GetAsync(BoardgameTrackerDbContext dbContext, Guid gameSessionId, CancellationToken cancellationToken)
        => (
            from gameSession in dbContext.GameSessions
            let game = gameSession.Game
            where gameSession.Id == gameSessionId
                  && GameSessionStatusSets.Open.Contains(gameSession.Status)
            select new OpenGameSession(
                gameSession.Id,
                game.Key,
                gameSession.Status,
                gameSession.ModifiedAt))
            .SingleOrDefaultAsync(cancellationToken);
}

/// <summary>
/// Minimal read model for an unfinished game session. It intentionally contains
/// only the data needed to route the user back into that game session.
/// </summary>
public sealed record OpenGameSession(
    Guid GameSessionId,
    string GameKey,
    GameSessionStatus Status,
    DateTimeOffset ModifiedAt);
