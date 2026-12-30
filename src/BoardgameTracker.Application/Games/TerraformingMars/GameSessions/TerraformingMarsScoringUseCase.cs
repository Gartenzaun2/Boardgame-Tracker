using Microsoft.EntityFrameworkCore.Storage;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.GameSessions;

/// <summary>Persists scoring drafts, completion and points-only history edits against the loaded version.</summary>
public sealed class TerraformingMarsScoringUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly TimeProvider _timeProvider;

    public TerraformingMarsScoringUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, TimeProvider timeProvider) {
        _contextFactory = contextFactory;
        _timeProvider = timeProvider;
    }

    public Task<TerraformingMarsScoringSnapshot> SaveDraftAsync(TerraformingMarsScoringSnapshot expected, IReadOnlyDictionary<Guid, int?> pointsByPlayerId, CancellationToken cancellationToken = default)
        => WriteAsync(expected, (tfmSession, now) => tfmSession.ApplyScoringDraft(pointsByPlayerId, now), cancellationToken);

    public Task<TerraformingMarsScoringSnapshot> CompleteAsync(TerraformingMarsScoringSnapshot expected, IReadOnlyDictionary<Guid, int> pointsByPlayerId, IReadOnlyDictionary<Guid, int> placementsByPlayerId, CancellationToken cancellationToken = default)
        => WriteAsync(expected, (tfmSession, now) => tfmSession.CompleteScoring(
            pointsByPlayerId, placementsByPlayerId, now), cancellationToken);

    public Task<TerraformingMarsScoringSnapshot> CorrectAsync(TerraformingMarsScoringSnapshot expected, IReadOnlyDictionary<Guid, int> pointsByPlayerId, IReadOnlyDictionary<Guid, int> placementsByPlayerId, CancellationToken cancellationToken = default)
        => WriteAsync(expected, (tfmSession, now) => tfmSession.CorrectResult(
            pointsByPlayerId, placementsByPlayerId, now), cancellationToken);

    /// <summary>Checks the loaded session and roster inside the transaction and returns the committed scoring state.</summary>
    /// <remarks>
    /// The caller supplies the draft, completion or correction as a lambda. Invoke this Action
    /// only after reloading and matching the snapshot under the writer lock so another writer
    /// cannot intervene. It mutates the tracked session without returning a value. An exception
    /// stops the write. Otherwise we save, commit and return the snapshot for the next edit.
    /// </remarks>
    private async Task<TerraformingMarsScoringSnapshot> WriteAsync(TerraformingMarsScoringSnapshot expected,
        Action<TerraformingMarsGameSession, DateTimeOffset> apply, CancellationToken cancellationToken) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        TerraformingMarsGameSession tfmSession = await db.Set<TerraformingMarsGameSession>().AsTracking().IgnoreAutoIncludes()
            .Include(tfmSession => tfmSession.GameSession).ThenInclude(gameSession => gameSession.Players)
            .SingleAsync(tfmSession => tfmSession.GameSessionId == expected.GameSessionId
                && tfmSession.Players.Count == tfmSession.GameSession.Players.Count, cancellationToken);
        if (!expected.Matches(tfmSession.GameSession))
            throw new InvalidOperationException("Stale scoring draft.");

        apply(tfmSession, _timeProvider.GetUtcNow());

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(tfmSession.GameSession);
    }
}

/// <summary>Two commits may share a clock tick. Compare the original scores and ranks as well
/// as the timestamp so a second editor cannot silently overwrite the first one's tie decision.</summary>
public sealed class TerraformingMarsScoringSnapshot {
    private readonly Dictionary<Guid, (int? Points, int? Placement)> _resultsByPlayerId;

    public TerraformingMarsScoringSnapshot(GameSession gameSession) {
        GameSessionId = gameSession.Id;
        ModifiedAt = gameSession.ModifiedAt;
        _resultsByPlayerId = gameSession.Players.ToDictionary(sessionPlayer => sessionPlayer.PlayerId,
            sessionPlayer => (sessionPlayer.Points, sessionPlayer.Placement));
    }

    public Guid GameSessionId { get; }
    public DateTimeOffset ModifiedAt { get; }

    internal bool Matches(GameSession gameSession)
        => gameSession.Id == GameSessionId && gameSession.ModifiedAt == ModifiedAt
            && gameSession.Players.Count == _resultsByPlayerId.Count
            && gameSession.Players.All(sessionPlayer => _resultsByPlayerId.TryGetValue(sessionPlayer.PlayerId, out var result)
                && result == (sessionPlayer.Points, sessionPlayer.Placement));
}
