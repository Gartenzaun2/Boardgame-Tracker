using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.GameSessions;

/// <summary>Loads the roster, historical references and closed segments for a single session.</summary>
public sealed class TerraformingMarsSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
    public async Task<GameSessionStatus?> GetStatusAsync(Guid id, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(token);
        return await db.Set<TerraformingMarsGameSession>().Where(detail => detail.GameSessionId == id)
            .Select(detail => (GameSessionStatus?)detail.Session.Status).SingleOrDefaultAsync(token);
    }

    public async Task<TerraformingMarsGameSession?> GetAsync(Guid id, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(token);
        return await db.Set<TerraformingMarsGameSession>()
            .Include(detail => detail.Plan).Include(detail => detail.Generations)
            .Include(detail => detail.Session).ThenInclude(session => session.Players)
                .ThenInclude(player => player.TerraformingMars).ThenInclude(player => player!.Corporation)
            .SingleOrDefaultAsync(detail => detail.GameSessionId == id, token);
    }
}
