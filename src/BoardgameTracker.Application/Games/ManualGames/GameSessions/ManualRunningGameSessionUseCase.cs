using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Ends play or discards an open manual game after checking the stored state.</summary>
public sealed class ManualRunningGameSessionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ManualRunningGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task<GameSessionTiming> BeginScoringAsync(Guid gameSessionId, DateTimeOffset endedAt, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        GameSession session = await GetOpenAsync(db, gameSessionId, cancellationToken);
        if (session.Status == GameSessionStatus.Running) {
            session.BeginScoring(endedAt);
            await db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return session.GetTiming();
    }

    public async Task DiscardAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        GameSession session = await GetOpenAsync(db, gameSessionId, cancellationToken);
        db.GameSessions.Remove(session);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<GameSession> GetOpenAsync(BoardgameTrackerDbContext db, Guid gameSessionId, CancellationToken token) {
        GameSession session = await db.ManualGameSessions.AsTracking().IgnoreAutoIncludes()
            .Where(detail => detail.GameSessionId == gameSessionId).Select(detail => detail.Session).SingleOrDefaultAsync(token)
            ?? throw new InvalidOperationException("The manual session does not exist.");
        if (session.Status is not (GameSessionStatus.Running or GameSessionStatus.Scoring))
            throw new InvalidOperationException("Only an open manual session can be changed here.");
        return session;
    }
}
