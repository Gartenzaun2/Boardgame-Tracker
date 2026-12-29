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

    public Task<DateTimeOffset> SaveDraftAsync(Guid gameSessionId, DateTimeOffset expectedModifiedAt, IReadOnlyDictionary<Guid, int?> pointsByPlayerId, CancellationToken cancellationToken = default)
        => WriteAsync(gameSessionId, expectedModifiedAt, GameSessionStatus.Scoring, pointsByPlayerId, null, cancellationToken);

    public Task<DateTimeOffset> CompleteAsync(Guid gameSessionId, DateTimeOffset expectedModifiedAt, IReadOnlyDictionary<Guid, int?> pointsByPlayerId, IReadOnlyDictionary<Guid, int> placementsByPlayerId, CancellationToken cancellationToken = default)
        => WriteAsync(gameSessionId, expectedModifiedAt, GameSessionStatus.Scoring, pointsByPlayerId, placementsByPlayerId, cancellationToken);

    public Task<DateTimeOffset> CorrectAsync(Guid gameSessionId, DateTimeOffset expectedModifiedAt, IReadOnlyDictionary<Guid, int?> pointsByPlayerId, IReadOnlyDictionary<Guid, int> placementsByPlayerId, CancellationToken cancellationToken = default)
        => WriteAsync(gameSessionId, expectedModifiedAt, GameSessionStatus.Completed, pointsByPlayerId, placementsByPlayerId, cancellationToken);

    /// <summary>Checks the loaded session and roster inside the transaction and returns the timestamp stored with the scores.</summary>
    /// <remarks>
    /// Missing placements identify a live draft. Final submissions require a complete ranking.
    /// For historical edits, rebuild the tie plan from the stored result before replacing any points
    /// so choices carried over from unchanged groups can be checked against the submitted ranks.
    /// </remarks>
    private async Task<DateTimeOffset> WriteAsync(Guid gameSessionId, DateTimeOffset expectedModifiedAt, GameSessionStatus status, IReadOnlyDictionary<Guid, int?> pointsByPlayerId, IReadOnlyDictionary<Guid, int>? placementsByPlayerId, CancellationToken cancellationToken) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        TerraformingMarsGameSession detail = await db.Set<TerraformingMarsGameSession>().AsTracking().IgnoreAutoIncludes()
            .Include(item => item.Session).ThenInclude(session => session.Players).ThenInclude(player => player.TerraformingMars)
            .SingleAsync(item => item.GameSessionId == gameSessionId, cancellationToken);
        GameSession session = detail.Session;
        if (session.Status != status || session.ModifiedAt != expectedModifiedAt || !pointsByPlayerId.Keys.ToHashSet().SetEquals(session.Players.Select(player => player.PlayerId)))
            throw new InvalidOperationException("Stale scoring draft.");

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (now < expectedModifiedAt)
            throw new InvalidOperationException("Scoring timestamp precedes the loaded state.");
        if (placementsByPlayerId == null) {
            if (status != GameSessionStatus.Scoring)
                throw new InvalidOperationException("History requires placements.");
            session.RecordScoringUpdate(now);
        } else {
            Dictionary<Guid, int> scoresByPlayerId = pointsByPlayerId.ToDictionary(pair => pair.Key, pair => pair.Value ?? throw new InvalidOperationException("Missing points."));
            PlacementRules.ValidateResolution(scoresByPlayerId, placementsByPlayerId);
            if (status == GameSessionStatus.Completed) {
                TerraformingMarsPlacements plan = TerraformingMarsPlacements.Create(session, scoresByPlayerId);
                foreach (Guid playerId in scoresByPlayerId.Keys.Except(plan.Ties.SelectMany(block => block.PlayerIds)))
                    if (placementsByPlayerId[playerId] != plan.PlacementsByPlayerId[playerId])
                        throw new InvalidOperationException("An unaffected placement was changed.");
                session.RecordHistoricalCorrection(now);
            } else
                session.Complete(now);
        }

        // The module roster is included above and contains one entry for every session participant.
        foreach (GameSessionPlayer player in session.Players) {
            player.TerraformingMars!.Points = pointsByPlayerId[player.PlayerId];
            if (placementsByPlayerId != null)
                player.Placement = placementsByPlayerId[player.PlayerId];
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return now;
    }
}
