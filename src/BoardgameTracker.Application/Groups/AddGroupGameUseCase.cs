using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Groups;

/// <summary>Assigns a game to an eligible group. Repeating an existing assignment leaves its defaults intact.</summary>
public sealed class AddGroupGameUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public AddGroupGameUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task AddGroupGameAsync(Guid groupId, Guid gameId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(gameId, Guid.Empty);
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        // Existence checks and idempotent insertion share the write transaction.
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        Group group = await dbContext.Groups.Include(group => group.Players)
            .SingleOrDefaultAsync(group => group.Id == groupId, cancellationToken)
            ?? throw new InvalidOperationException("The group does not exist.");
        Game game = await dbContext.Games.SingleOrDefaultAsync(game => game.Id == gameId, cancellationToken)
            ?? throw new InvalidOperationException("The game does not exist.");
        if (!await dbContext.GroupGames.AnyAsync(assignment => assignment.GroupId == groupId && assignment.GameId == gameId, cancellationToken)) {
            dbContext.GroupGames.Add(GroupGame.Create(group, game));
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }
}
