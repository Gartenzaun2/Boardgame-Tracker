using BoardgameTracker.Core.Players;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Players;

/// <summary>Loads player profiles, active group candidates and the latest game session for each listed player.</summary>
public sealed class PlayersQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public PlayersQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task<bool> HasPlayersAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Players.AnyAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlayerGameSessionOverview>> ListWithLatestGameSessionAsync(bool includeGuests = false, bool includeArchived = false, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        List<Player> players = await db.Players
            .Where(player => (includeGuests || !player.IsGuest) && (includeArchived || !player.IsArchived))
            .ToListAsync(cancellationToken);
        if (players.Count == 0)
            return [];

        Guid[] playerIds = [.. players.Select(player => player.Id)];
        var gameSessions = await (from gameSession in db.GameSessions
                              from gameSessionPlayer in gameSession.Players
                              let game = gameSession.Game
                              where playerIds.Contains(gameSessionPlayer.PlayerId)
                              select new { gameSessionPlayer.PlayerId, gameSession.Id, gameSession.StartedAt, gameSession.Status, game.Key }).ToListAsync(cancellationToken);
        // SQLite cannot order DateTimeOffset directly. Use the same date semantics as the group overview.
        var latestGameSessionByPlayerId = gameSessions.GroupBy(gameSession => gameSession.PlayerId)
            .ToDictionary(group => group.Key, group => group
                .OrderByDescending(gameSession => gameSession.StartedAt)
                .ThenBy(gameSession => gameSession.Id).First());

        return players.OrderBy(player => player.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(player => player.Id)
            .Select(player => {
                var gameSession = latestGameSessionByPlayerId.GetValueOrDefault(player.Id);
                return new PlayerGameSessionOverview(player, gameSession?.StartedAt, gameSession?.Id, gameSession?.Key, gameSession?.Status);
            }).ToArray();
    }

    public async Task<Player?> GetAsync(Guid playerId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Players.SingleOrDefaultAsync(player => player.Id == playerId, cancellationToken);
    }

    /// <summary>Includes guests in the group editor, but excludes archived players.</summary>
    public async Task<IReadOnlyList<Player>> ListSelectableForGroupAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Players.Where(player => !player.IsArchived).OrderBy(player => player.Name)
            .ToArrayAsync(cancellationToken);
    }
}

public sealed record PlayerGameSessionOverview(Player Player, DateTimeOffset? LastStartedAt, Guid? LastGameSessionId,
    string? LastGameKey, GameSessionStatus? LastGameSessionStatus = null);
