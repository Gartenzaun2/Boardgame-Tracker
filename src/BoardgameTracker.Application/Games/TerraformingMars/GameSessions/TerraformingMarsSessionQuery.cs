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
        // Load participants through the module only. Identity resolution fixes up Session.Players
        // from the shared FK. Count the authoritative roster separately in the projection so
        // a missing corporation row cannot silently shorten both collections.
        var result = await db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes().AsSplitQuery()
            .Include(detail => detail.Plan).Include(detail => detail.Generations)
            .Include(detail => detail.Session).ThenInclude(session => session.Group)
            .Include(detail => detail.Session).ThenInclude(session => session.Game)
            .Include(detail => detail.Players).ThenInclude(player => player.SessionPlayer).ThenInclude(player => player.Player)
            .Include(detail => detail.Players).ThenInclude(player => player.Corporation)
            .Where(detail => detail.GameSessionId == gameSessionId)
            .Select(detail => new { Detail = detail, Count = detail.Session.Players.Count })
            .SingleOrDefaultAsync(cancellationToken);
        if (result != null && (result.Count == 0 || result.Detail.Players.Count != result.Count))
            throw new InvalidOperationException("Incomplete Terraforming Mars participants.");
        return result?.Detail;
    }
}
