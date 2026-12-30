using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.GameSessions;

/// <summary>Reads navigation and live game data without loading players or module details.</summary>
public sealed class GameSessionsQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public GameSessionsQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<OpenGameSession?> GetOpenAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);

        return await GetOpenAsync(dbContext, gameSessionId, cancellationToken);
    }

    internal static Task<OpenGameSession?> GetOpenAsync(BoardgameTrackerDbContext dbContext, Guid gameSessionId, CancellationToken cancellationToken)
        => ProjectOpen(dbContext.GameSessions.Where(gameSession => gameSession.Id == gameSessionId)).SingleOrDefaultAsync(cancellationToken);

    internal static IQueryable<OpenGameSession> ProjectOpen(IQueryable<GameSession> gameSessions)
        => gameSessions.Where(gameSession => GameSessionStatusSets.Open.Contains(gameSession.Status))
            .Select(gameSession => new OpenGameSession(gameSession.Id, gameSession.Game.Key, gameSession.Status, gameSession.ModifiedAt));

    public async Task<RunningGameSession?> GetRunningAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await (from gameSession in db.GameSessions
                      let game = gameSession.Game
                      let selectedGroup = gameSession.Group
                      where gameSession.Id == gameSessionId && gameSession.Status == GameSessionStatus.Running
                      select new RunningGameSession(gameSession.Id, game.Key, game.Name, game.BadgeText, selectedGroup.Name,
                          new GameSessionTiming(gameSession.StartedAt, gameSession.EndedAt, gameSession.PausedAt, gameSession.PausedDuration, gameSession.AdministrationDuration),
                          gameSession.ModifiedAt)).SingleOrDefaultAsync(cancellationToken);
    }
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

public sealed record RunningGameSession(Guid Id, string GameKey, string GameName, string BadgeText,
    string GroupName, GameSessionTiming Timing, DateTimeOffset ModifiedAt);
