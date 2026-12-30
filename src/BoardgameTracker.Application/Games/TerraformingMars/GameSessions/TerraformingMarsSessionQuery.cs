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
        return await db.Set<TerraformingMarsGameSession>().Where(tfmSession => tfmSession.GameSessionId == gameSessionId)
            .Select(tfmSession => (GameSessionStatus?)tfmSession.GameSession.Status).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<TerraformingMarsGameSession?> GetAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<TerraformingMarsGameSession> tfmSessions = db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes()
            .Include(tfmSession => tfmSession.Plan)
            .Include(tfmSession => tfmSession.GameSession).ThenInclude(gameSession => gameSession.Group)
            .Include(tfmSession => tfmSession.GameSession).ThenInclude(gameSession => gameSession.Game)
            .Include(tfmSession => tfmSession.Players).ThenInclude(tfmSessionPlayer => tfmSessionPlayer.Corporation);
        return await LoadWithRosterAsync(tfmSessions, gameSessionId, cancellationToken);
    }

    /// <summary>Reads generation progress and seating without the plan, corporations or navigation metadata.</summary>
    public async Task<TerraformingMarsGameSession?> GetRunningAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        IQueryable<TerraformingMarsGameSession> tfmSessions = db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes()
            .Where(tfmSession => tfmSession.GameSession.Status == GameSessionStatus.Running);
        return await LoadWithRosterAsync(tfmSessions, gameSessionId, cancellationToken);
    }

    private static async Task<TerraformingMarsGameSession?> LoadWithRosterAsync(
        IQueryable<TerraformingMarsGameSession> tfmSessions, Guid gameSessionId, CancellationToken cancellationToken) {
        // Load participants through the module only. Identity resolution fixes up GameSession.Players
        // from the shared FK. Count the authoritative roster separately in the projection so
        // a missing corporation row cannot silently shorten both collections.
        var result = await tfmSessions.AsSplitQuery()
            .Include(tfmSession => tfmSession.GameSession)
            .Include(tfmSession => tfmSession.Generations)
            .Include(tfmSession => tfmSession.Players).ThenInclude(tfmSessionPlayer => tfmSessionPlayer.SessionPlayer).ThenInclude(sessionPlayer => sessionPlayer.Player)
            .Where(tfmSession => tfmSession.GameSessionId == gameSessionId)
            .Select(tfmSession => new { TerraformingMarsGameSession = tfmSession, SessionPlayerCount = tfmSession.GameSession.Players.Count })
            .SingleOrDefaultAsync(cancellationToken);
        if (result != null && (result.SessionPlayerCount == 0 || result.TerraformingMarsGameSession.Players.Count != result.SessionPlayerCount))
            throw new InvalidOperationException("Incomplete Terraforming Mars participants.");
        return result?.TerraformingMarsGameSession;
    }
}
