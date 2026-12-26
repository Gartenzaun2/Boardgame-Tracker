using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.GameSessions;

public sealed record RunningSession(Guid Id, string GameKey, string GameName, string BadgeText,
    string GroupName, GameSessionTiming Timing, DateTimeOffset ModifiedAt);

/// <summary>Reads the shared portion of a session without loading players or private module data.</summary>
public sealed class RunningSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
    public async Task<RunningSession?> GetAsync(Guid id, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        return await (from session in db.GameSessions
                      let game = session.Game
                      let team = session.Group
                      where session.Id == id && session.Status == GameSessionStatus.Running
                      select new RunningSession(session.Id, game.Key, game.Name, game.BadgeText, team.Name,
                          new GameSessionTiming(session.StartedAt, session.EndedAt, session.PausedAt, session.PausedDuration, session.AdministrationDuration),
                          session.ModifiedAt)).SingleOrDefaultAsync(cancellationToken);
    }
}
