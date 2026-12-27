using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.GameSessions;

public sealed record RunningSession(Guid Id, string GameKey, string GameName, string BadgeText,
    string GroupName, GameSessionTiming Timing, DateTimeOffset ModifiedAt);

/// <summary>Reads the shared portion of a session without loading players or private module data.</summary>
public sealed class RunningSessionQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public RunningSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task<RunningSession?> GetAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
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
