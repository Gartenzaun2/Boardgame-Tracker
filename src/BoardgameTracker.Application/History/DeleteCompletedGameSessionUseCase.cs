using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.History;

/// <summary>Deletes one completed session and its dependent rows through database cascades.</summary>
public sealed class DeleteCompletedGameSessionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public DeleteCompletedGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task DeleteAsync(Guid gameSessionId, string gameKey, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        int deleted = await db.GameSessions
            .Where(gameSession => gameSession.Id == gameSessionId && gameSession.Game.Key == gameKey && gameSession.Status == GameSessionStatus.Completed)
            .ExecuteDeleteAsync(cancellationToken);
        if (deleted != 1)
            throw new InvalidOperationException("The completed session is no longer available.");
    }
}
