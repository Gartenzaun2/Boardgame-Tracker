using BoardgameTracker.Core.Players;
using BoardgameTracker.Application.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Players;

/// <summary>Loads player profiles and active group candidates.</summary>
public sealed class PlayersQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public PlayersQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task<bool> HasPlayersAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.Players.AnyAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Player>> ListAsync(bool includeGuests = false, bool includeArchived = false, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        List<Player> players = await db.Players
            .Where(player => (includeGuests || !player.IsGuest) && (includeArchived || !player.IsArchived))
            .ToListAsync(cancellationToken);
        return players.OrderBy(player => player.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(player => player.Id).ToArray();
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
