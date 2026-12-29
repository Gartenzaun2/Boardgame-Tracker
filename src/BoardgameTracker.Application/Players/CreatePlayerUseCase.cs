using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Players;

/// <summary>Records whether this was the first player in the same transaction as creation so startup can choose the next screen.</summary>
public sealed class CreatePlayerUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public CreatePlayerUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task<CreatePlayerResult> CreatePlayerAsync(string name, bool isGuest, CancellationToken cancellationToken = default) {
        Player player = new(name, isGuest);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        bool isFirst = !await db.Players.AnyAsync(cancellationToken);
        db.Players.Add(player);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(player.Id, isFirst);
    }
}

public sealed record CreatePlayerResult(Guid Id, bool IsFirstPlayer);
