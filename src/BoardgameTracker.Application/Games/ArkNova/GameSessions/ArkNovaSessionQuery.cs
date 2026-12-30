using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions;

internal static class ArkNovaSessionQuery {
    /// <summary>Loads one roster through the zoo plan rows, ordered for display.</summary>
    /// <remarks>
    /// The module has no session entity. Project both sides in one query so identity resolution
    /// connects each SessionPlayer to Session.Players without loading the same roster twice.
    /// The independent count detects missing module rows that a foreign key cannot prevent.
    /// </remarks>
    public static async Task<(GameSession Session, ArkNovaGameSessionPlayer[] Players)?> LoadAsync(
        BoardgameTrackerDbContext db, Guid id, GameSessionStatus? status, bool trackChanges, CancellationToken token) {
        IQueryable<GameSession> sessions = db.GameSessions.IgnoreAutoIncludes();
        if (trackChanges)
            sessions = sessions.AsTracking();
        if (status.HasValue)
            sessions = sessions.Where(session => session.Status == status.Value);
        var result = await sessions.Include(session => session.Group).Include(session => session.Game)
            .Where(session => session.Id == id && session.Game.Key == ArkNovaGame.Key)
            .Select(session => new {
                Session = session,
                Count = session.Players.Count,
                Players = db.ArkNovaGameSessionPlayers
                    .Include(player => player.SessionPlayer).ThenInclude(player => player.Player)
                    .Where(player => player.GameSessionId == session.Id)
                    .OrderBy(player => player.SessionPlayer.Order).ThenBy(player => player.SessionPlayer.Player.Name)
                    .ToArray()
            }).SingleOrDefaultAsync(token);
        if (result == null)
            return null;
        if (result.Count == 0 || result.Players.Length != result.Count)
            throw new InvalidOperationException("Incomplete Ark Nova participants.");
        return (result.Session, result.Players);
    }
}
