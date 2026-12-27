using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.GameSessions;

/// <summary>Serializes widget and app writes under the SQLite writer lock before checking the persisted revision.</summary>
public sealed class TerraformingMarsRunningGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory, TimeProvider clock) {
    public Task<bool> AdvanceAsync(Guid id, long revision, DateTimeOffset modifiedAt, CancellationToken token = default)
        => ChangeAsync(id, modifiedAt, detail => detail.TryAdvance(revision, clock.GetUtcNow()), token);

    public Task<bool> CorrectAsync(Guid id, long revision, DateTimeOffset modifiedAt, CancellationToken token = default)
        => ChangeAsync(id, modifiedAt, detail => detail.TryCorrect(revision, clock.GetUtcNow()), token);

    private async Task<bool> ChangeAsync(Guid id, DateTimeOffset modifiedAt, Func<TerraformingMarsGameSession, bool> change, CancellationToken token) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        TerraformingMarsGameSession? detail = await LoadAsync(db, id, token);
        if (detail == null || detail.Session.ModifiedAt != modifiedAt || !change(detail))
            return false;

        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }

    public async Task<GameSessionTiming> BeginScoringAsync(Guid id, long revision, DateTimeOffset modifiedAt, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        TerraformingMarsGameSession detail = await LoadAsync(db, id, token) ?? throw new InvalidOperationException();
        if (detail.Session.Status == GameSessionStatus.Scoring)
            return detail.Session.GetTiming();
        if (detail.Session.ModifiedAt != modifiedAt)
            throw new InvalidOperationException("Stale session.");

        detail.BeginScoring(revision, clock.GetUtcNow());
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return detail.Session.GetTiming();
    }

    public async Task DiscardAsync(Guid id, long revision, DateTimeOffset modifiedAt, CancellationToken token = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(token);
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        TerraformingMarsGameSession detail = await LoadAsync(db, id, token) ?? throw new InvalidOperationException();
        if (detail.Session.Status == GameSessionStatus.Completed || detail.Revision != revision || detail.Session.ModifiedAt != modifiedAt)
            throw new InvalidOperationException("Stale session.");

        db.Remove(detail.Session);
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }

    private static Task<TerraformingMarsGameSession?> LoadAsync(BoardgameTrackerDbContext db, Guid id, CancellationToken token)
        => db.Set<TerraformingMarsGameSession>().AsTracking().IgnoreAutoIncludes()
            .Include(detail => detail.Session).Include(detail => detail.Generations)
            .SingleOrDefaultAsync(detail => detail.GameSessionId == id, token);
}
