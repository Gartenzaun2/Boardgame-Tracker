using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.GameSessions;

/// <summary>Persists scoring drafts, completion and points-only history edits against the loaded version.</summary>
public sealed class TerraformingMarsScoringUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory, TimeProvider clock) {
    public Task<DateTimeOffset> SaveDraftAsync(Guid id, DateTimeOffset expected, IReadOnlyDictionary<Guid, int?> points, CancellationToken token = default)
        => WriteAsync(id, expected, GameSessionStatus.Scoring, points, null, token);

    public Task<DateTimeOffset> CompleteAsync(Guid id, DateTimeOffset expected, IReadOnlyDictionary<Guid, int?> points,
        IReadOnlyDictionary<Guid, int> placements, CancellationToken token = default)
        => WriteAsync(id, expected, GameSessionStatus.Scoring, points, placements, token);

    public Task<DateTimeOffset> CorrectAsync(Guid id, DateTimeOffset expected, IReadOnlyDictionary<Guid, int?> points,
        IReadOnlyDictionary<Guid, int> placements, CancellationToken token = default)
        => WriteAsync(id, expected, GameSessionStatus.Completed, points, placements, token);

    private async Task<DateTimeOffset> WriteAsync(Guid id, DateTimeOffset expected, GameSessionStatus status,
        IReadOnlyDictionary<Guid, int?> points, IReadOnlyDictionary<Guid, int>? placements, CancellationToken token) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        TerraformingMarsGameSession detail = await db.Set<TerraformingMarsGameSession>().AsTracking().IgnoreAutoIncludes()
            .Include(item => item.Session).ThenInclude(session => session.Players).ThenInclude(player => player.TerraformingMars)
            .SingleAsync(item => item.GameSessionId == id, token);
        GameSession session = detail.Session;
        if (session.Status != status || session.ModifiedAt != expected || !points.Keys.ToHashSet().SetEquals(session.Players.Select(player => player.PlayerId)))
            throw new InvalidOperationException("Stale scoring draft.");

        DateTimeOffset now = clock.GetUtcNow();
        if (now < expected)
            throw new InvalidOperationException("Scoring timestamp precedes the loaded state.");
        if (placements == null) {
            if (status != GameSessionStatus.Scoring)
                throw new InvalidOperationException("History requires placements.");
            session.RecordScoringUpdate(now);
        } else {
            Dictionary<Guid, int> scores = points.ToDictionary(pair => pair.Key, pair => pair.Value ?? throw new InvalidOperationException("Missing points."));
            PlacementRules.ValidateResolution(scores, placements);
            if (status == GameSessionStatus.Completed) {
                TerraformingMarsPlacements plan = TerraformingMarsPlacements.Create(session, scores);
                foreach (Guid playerId in scores.Keys.Except(plan.Ties.SelectMany(block => block.PlayerIds)))
                    if (placements[playerId] != plan.Placements[playerId])
                        throw new InvalidOperationException("An unaffected placement was changed.");
                session.RecordHistoricalCorrection(now);
            } else
                session.Complete(now);
        }
        foreach (GameSessionPlayer player in session.Players) {
            player.TerraformingMars!.Points = points[player.PlayerId];
            if (placements != null)
                player.Placement = placements[player.PlayerId];
        }

        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return now;
    }
}
