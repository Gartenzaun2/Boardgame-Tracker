using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Groups;

/// <summary>Removes a current assignment only when no open game still needs it. Completed results keep their own snapshots.</summary>
public sealed class RemoveGroupGameUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public RemoveGroupGameUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task RemoveGroupGameAsync(Guid groupId, Guid gameId, CancellationToken cancellationToken = default) {
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(gameId, Guid.Empty);
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        // Check current sessions inside the transaction that removes the assignment.
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        if (await dbContext.GameSessions.AnyAsync(gameSession => gameSession.GroupId == groupId && gameSession.GameId == gameId
            && GameSessionStatusSets.Open.Contains(gameSession.Status), cancellationToken))
            throw new InvalidOperationException("A group game assignment with an open game session cannot be removed.");

        await dbContext.GroupGames.Where(assignment => assignment.GroupId == groupId && assignment.GameId == gameId)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
