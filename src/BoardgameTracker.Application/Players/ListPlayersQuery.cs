using BoardgameTracker.Core.Players;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Players;

public sealed class ListPlayersQuery(IDbContextFactory<BoardgameTrackerDbContext> factory)
{
    public async Task<bool> HasPlayersAsync(CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.Players.AnyAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlayerListItem>> ListPlayersAsync(bool includeGuests = false, bool includeArchived = false, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        List<Player> players = await db.Players
            .Where(player => (includeGuests || !player.IsGuest) && (includeArchived || !player.IsArchived))
            .ToListAsync(cancellationToken);
        if (players.Count == 0)
            return [];

        Guid[] ids = players.Select(player => player.Id).ToArray();
        var sessions = await (from session in db.GameSessions
                              from participant in session.Players
                              let game = session.Game
                              where ids.Contains(participant.PlayerId)
                              select new { participant.PlayerId, session.Id, session.StartedAt, session.Status, game.Key }).ToListAsync(cancellationToken);
        // SQLite cannot order DateTimeOffset directly. Use the same date semantics as the group overview.
        var latest = sessions.GroupBy(session => session.PlayerId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(session => session.StartedAt).ThenBy(session => session.Id).First());
        return players.OrderBy(player => player.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(player => player.Id)
            .Select(player => {
                var session = latest.GetValueOrDefault(player.Id);
                return new PlayerListItem(player, session?.StartedAt, session?.Id, session?.Key, session?.Status);
            }).ToArray();
    }
}

public sealed record PlayerListItem(Player Player,
    DateTimeOffset? LastPlayedAt, Guid? LastGameSessionId, string? LastGameKey,
    GameSessionStatus? LastGameSessionStatus = null);
