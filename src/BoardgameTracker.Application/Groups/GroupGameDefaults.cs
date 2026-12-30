using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Groups;

/// <summary>Resolves the roster for preparation without changing the editable group order.</summary>
internal static class GroupGameDefaults {
    public static async Task<(GroupPlayer[] Players, Dictionary<Guid, PlayerColor> ColorsByPlayerId)> LoadAsync(
        BoardgameTrackerDbContext db, Group group, Guid gameId, CancellationToken cancellationToken) {
        GroupGamePlayerDefaults[] rows = await db.GroupGamePlayerDefaults
            .Where(row => row.GroupId == group.Id && row.GameId == gameId).ToArrayAsync(cancellationToken);
        Dictionary<Guid, int> orderByPlayerId = rows.Where(row => row.Order.HasValue)
            .ToDictionary(row => row.PlayerId, row => row.Order!.Value);
        bool complete = group.Players.All(groupPlayer => orderByPlayerId.ContainsKey(groupPlayer.PlayerId))
            && orderByPlayerId.Values.Order().SequenceEqual(Enumerable.Range(1, group.Players.Count));
        GroupPlayer[] groupPlayers = [.. group.Players.OrderBy(groupPlayer => complete ? orderByPlayerId[groupPlayer.PlayerId] : groupPlayer.DefaultOrder)];
        return (groupPlayers, rows.Where(row => row.Color.HasValue).ToDictionary(row => row.PlayerId, row => row.Color!.Value));
    }

    /// <summary>Called inside the start transaction after validating the roster and game palette.</summary>
    public static async Task SaveAsync(BoardgameTrackerDbContext db, GameSession gameSession, CancellationToken cancellationToken) {
        bool captureColors = gameSession.Players.Any(sessionPlayer => sessionPlayer.Color.HasValue);
        if (!captureColors && !gameSession.HasStartingOrder)
            return;

        IQueryable<GroupGamePlayerDefaults> rows = db.GroupGamePlayerDefaults
            .Where(row => row.GroupId == gameSession.GroupId && row.GameId == gameSession.GameId);
        // Only a disabled field needs its previous values. Historical snapshots never inherit
        // those values, even when both fields share a single defaults row.
        GroupGamePlayerDefaults[] previous = captureColors && gameSession.HasStartingOrder
            ? [] : await rows.ToArrayAsync(cancellationToken);
        Dictionary<Guid, PlayerColor> colorsByPlayerId = captureColors
            ? gameSession.Players.ToDictionary(sessionPlayer => sessionPlayer.PlayerId, sessionPlayer => sessionPlayer.Color!.Value)
            : previous.Where(row => row.Color.HasValue).ToDictionary(row => row.PlayerId, row => row.Color!.Value);
        Dictionary<Guid, int> orderByPlayerId = gameSession.HasStartingOrder
            ? gameSession.Players.ToDictionary(sessionPlayer => sessionPlayer.PlayerId, sessionPlayer => sessionPlayer.Order!.Value)
            : previous.Where(row => row.Order.HasValue).ToDictionary(row => row.PlayerId, row => row.Order!.Value);
        var replacements = GroupGamePlayerDefaults.Create(gameSession.Group, gameSession.GameId, colorsByPlayerId,
            orderByPlayerId.Count == 0 ? null : orderByPlayerId);

        // SQLite checks uniqueness after each row. Clear this assignment before inserting
        // the permutation, so both seat and color swaps work without temporary values.
        await rows.ExecuteDeleteAsync(cancellationToken);
        db.GroupGamePlayerDefaults.AddRange(replacements);
    }
}
