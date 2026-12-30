using Microsoft.EntityFrameworkCore.Storage;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.GameSessions;

/// <summary>Serializes widget and app writes under the SQLite writer lock before checking the persisted revision.</summary>
public sealed class TerraformingMarsRunningGameSessionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly TimeProvider _timeProvider;

    public TerraformingMarsRunningGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, TimeProvider timeProvider) {
        _contextFactory = contextFactory;
        _timeProvider = timeProvider;
    }

    public Task<bool> AdvanceAsync(Guid gameSessionId, long revision, DateTimeOffset modifiedAt, CancellationToken cancellationToken = default)
        => ChangeAsync(gameSessionId, modifiedAt, tfmSession => tfmSession.TryAdvance(revision, _timeProvider.GetUtcNow()), cancellationToken);

    public Task<bool> CorrectAsync(Guid gameSessionId, long revision, DateTimeOffset modifiedAt, CancellationToken cancellationToken = default)
        => ChangeAsync(gameSessionId, modifiedAt, tfmSession => tfmSession.TryCorrect(revision, _timeProvider.GetUtcNow()), cancellationToken);

    private async Task<bool> ChangeAsync(Guid gameSessionId, DateTimeOffset modifiedAt, Func<TerraformingMarsGameSession, bool> change, CancellationToken cancellationToken) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        TerraformingMarsGameSession? tfmSession = await LoadAsync(db, gameSessionId, cancellationToken);
        if (tfmSession == null || tfmSession.GameSession.ModifiedAt != modifiedAt || !change(tfmSession))
            return false;

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<GameSessionTiming> BeginScoringAsync(Guid gameSessionId, long revision, DateTimeOffset modifiedAt, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        TerraformingMarsGameSession tfmSession = await LoadAsync(db, gameSessionId, cancellationToken) ?? throw new InvalidOperationException();
        if (tfmSession.GameSession.Status == GameSessionStatus.Scoring)
            return tfmSession.GameSession.GetTiming();
        if (tfmSession.GameSession.ModifiedAt != modifiedAt)
            throw new InvalidOperationException("Stale session.");

        tfmSession.BeginScoring(revision, _timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return tfmSession.GameSession.GetTiming();
    }

    public async Task DiscardAsync(Guid gameSessionId, long revision, DateTimeOffset modifiedAt, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        TerraformingMarsGameSession tfmSession = await LoadAsync(db, gameSessionId, cancellationToken) ?? throw new InvalidOperationException();
        if (tfmSession.GameSession.Status == GameSessionStatus.Completed || tfmSession.Revision != revision || tfmSession.GameSession.ModifiedAt != modifiedAt)
            throw new InvalidOperationException("Stale session.");

        db.Remove(tfmSession.GameSession);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static Task<TerraformingMarsGameSession?> LoadAsync(BoardgameTrackerDbContext db, Guid gameSessionId, CancellationToken cancellationToken)
        => db.Set<TerraformingMarsGameSession>().AsTracking().IgnoreAutoIncludes()
            .Include(tfmSession => tfmSession.GameSession).Include(tfmSession => tfmSession.Generations)
            .SingleOrDefaultAsync(tfmSession => tfmSession.GameSessionId == gameSessionId, cancellationToken);
}
