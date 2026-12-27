using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Finds a resumable game or loads the recorded rules and optional player points for a specific game.</summary>
public sealed class ManualSessionQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ManualSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task<Guid?> FindOpenAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.ManualGameSessions
            .Where(row => row.Session.Game.Key == gameKey && row.Session.GroupId == groupId
                && GameSessionStatusSets.Open.Contains(row.Session.Status))
            .Select(row => (Guid?)row.GameSessionId).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ManualGameSession?> GetAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.ManualGameSessions
            .Include(row => row.Session).ThenInclude(session => session.Players).ThenInclude(player => player.Manual)
            .SingleOrDefaultAsync(row => row.GameSessionId == gameSessionId, cancellationToken);
    }
}
