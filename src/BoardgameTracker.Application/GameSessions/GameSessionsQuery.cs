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
        => ProjectOpen(dbContext.GameSessions.Where(session => session.Id == gameSessionId)).SingleOrDefaultAsync(cancellationToken);

    internal static IQueryable<OpenGameSession> ProjectOpen(IQueryable<GameSession> sessions)
        => sessions.Where(session => GameSessionStatusSets.Open.Contains(session.Status))
            .Select(session => new OpenGameSession(session.Id, session.Game.Key, session.Status, session.ModifiedAt));

    public async Task<RunningSession?> GetRunningAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await (from session in db.GameSessions
                      let game = session.Game
                      let selectedGroup = session.Group
                      where session.Id == gameSessionId && session.Status == GameSessionStatus.Running
                      select new RunningSession(session.Id, game.Key, game.Name, game.BadgeText, selectedGroup.Name,
                          new GameSessionTiming(session.StartedAt, session.EndedAt, session.PausedAt, session.PausedDuration, session.AdministrationDuration),
                          session.ModifiedAt)).SingleOrDefaultAsync(cancellationToken);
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

public sealed record RunningSession(Guid Id, string GameKey, string GameName, string BadgeText,
    string GroupName, GameSessionTiming Timing, DateTimeOffset ModifiedAt);
