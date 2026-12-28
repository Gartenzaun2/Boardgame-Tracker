using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.GameSessions;

/// <summary>Loads the roster, historical references and closed segments for a single session.</summary>
public sealed class TerraformingMarsSessionQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public TerraformingMarsSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<GameSessionStatus?> GetStatusAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<TerraformingMarsGameSession>().Where(detail => detail.GameSessionId == gameSessionId)
            .Select(detail => (GameSessionStatus?)detail.Session.Status).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<TerraformingMarsGameSession?> GetAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<TerraformingMarsGameSession>()
            .Include(detail => detail.Plan).Include(detail => detail.Generations)
            .Include(detail => detail.Session).ThenInclude(session => session.Players)
                .ThenInclude(player => player.TerraformingMars).ThenInclude(player => player!.Corporation)
            .SingleOrDefaultAsync(detail => detail.GameSessionId == gameSessionId, cancellationToken);
    }
}
