using BoardgameTracker.Core.Players;
using BoardgameTracker.Application.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Players;

/// <summary>Updates the current name and archive flag while keeping guest status and historical references intact.</summary>
public sealed class EditPlayerUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public EditPlayerUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task UpdatePlayerAsync(Guid playerId, string name, bool isArchived, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        Player player = await db.Players.AsTracking().SingleOrDefaultAsync(player => player.Id == playerId, cancellationToken)
            ?? throw new InvalidOperationException("The player does not exist.");
        player.Name = name;
        player.IsArchived = isArchived;
        await db.SaveChangesAsync(cancellationToken);
    }
}
