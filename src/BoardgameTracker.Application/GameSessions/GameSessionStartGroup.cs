using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.GameSessions;

/// <summary>
/// Loads the current roster only for a valid new game session. Start callers supply their
/// transaction's tracking query so validation and writes use the same group instance.
/// Historical game sessions do not depend on these current assignments.
/// </summary>
internal static class GameSessionStartGroup {
    internal static async Task<Group?> FindAsync(BoardgameTrackerDbContext db, IQueryable<Group> groups,
        Game game, Guid groupId, CancellationToken cancellationToken) {
        Group? group = await groups
            .Where(group => group.Id == groupId && !group.IsArchived)
            .Where(group => db.GroupGames.Any(groupGame => groupGame.GroupId == group.Id && groupGame.GameId == game.Id))
            .Where(group => !db.GameSessions.Any(gameSession => gameSession.GroupId == group.Id
                && gameSession.GameId == game.Id && GameSessionStatusSets.Open.Contains(gameSession.Status)))
            .Include(group => group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder))
            .SingleOrDefaultAsync(cancellationToken);

        if (group == null || !game.SupportsPlayerCount(group.Players.Count))
            return null;

        return group;
    }
}
