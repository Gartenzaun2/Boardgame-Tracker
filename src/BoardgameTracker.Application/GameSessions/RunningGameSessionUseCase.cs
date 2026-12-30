using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.GameSessions;

public readonly record struct PauseResult(bool Changed, GameSessionTiming Timing);

/// <summary>Changes a running session through domain methods within one short-lived context.</summary>
public sealed class RunningGameSessionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public RunningGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public async Task<GameSessionTiming> SetPausedAsync(Guid gameSessionId, bool paused, DateTimeOffset modifiedAt,
        CancellationToken cancellationToken = default)
        => (await ChangePauseAsync(gameSessionId, paused, modifiedAt, null, null, cancellationToken)).Timing;

    /// <summary>Applies a pause or resume requested from a previously displayed snapshot of a running session.</summary>
    /// <returns>The latest timing with <c>Changed</c> set to false if the snapshot or supplied modification
    /// time is stale, the desired state already holds or the clock has not advanced.</returns>
    /// <exception cref="InvalidOperationException">The session is missing or no longer running.</exception>
    public Task<PauseResult> TrySetPausedAsync(Guid gameSessionId, bool paused, GameSessionTiming expectedTiming,
        DateTimeOffset? expectedModifiedAt = null, CancellationToken cancellationToken = default)
        => ChangePauseAsync(gameSessionId, paused, DateTimeOffset.UtcNow, expectedTiming, expectedModifiedAt, cancellationToken);

    private async Task<PauseResult> ChangePauseAsync(Guid gameSessionId, bool paused, DateTimeOffset modifiedAt,
        GameSessionTiming? expectedTiming, DateTimeOffset? expectedModifiedAt, CancellationToken cancellationToken) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await GetRunningGameSessionAsync(db, gameSessionId, cancellationToken);
        // SQLite takes the write lock before reading. Recheck the rendered state here so
        // another writer cannot slip between comparison and commit. Require progress even
        // on coarse clocks: a zero-length pause could otherwise restore the same snapshot.
        if (expectedTiming is { } expected && (expected != gameSession.GetTiming()
            || expected.IsPaused == paused || modifiedAt <= gameSession.ModifiedAt
            || expectedModifiedAt.HasValue && expectedModifiedAt != gameSession.ModifiedAt))
            return new(false, gameSession.GetTiming());

        gameSession.SetPaused(paused, modifiedAt);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(true, gameSession.GetTiming());
    }

    public async Task<GameSessionTiming> BeginScoringAsync(Guid gameSessionId, DateTimeOffset endedAt, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await GetRunningGameSessionAsync(db, gameSessionId, cancellationToken);
        gameSession.BeginScoring(endedAt);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return gameSession.GetTiming();
    }

    public async Task DiscardAsync(Guid gameSessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await GetRunningGameSessionAsync(db, gameSessionId, cancellationToken);
        db.GameSessions.Remove(gameSession);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<GameSession> GetRunningGameSessionAsync(BoardgameTrackerDbContext db,
        Guid gameSessionId, CancellationToken cancellationToken) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        GameSession gameSession = await db.GameSessions.AsTracking().IgnoreAutoIncludes().SingleOrDefaultAsync(gameSession => gameSession.Id == gameSessionId, cancellationToken)
            ?? throw new InvalidOperationException("The game session does not exist.");
        if (gameSession.Status != GameSessionStatus.Running)
            throw new InvalidOperationException("Only a running game session can be changed here.");
        return gameSession;
    }
}
