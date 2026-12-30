using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Validates the final draft against the rules captured at start and commits the result and status together.</summary>
public sealed class CompleteManualGameSessionUseCase {
    private readonly TimeProvider _timeProvider;
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public CompleteManualGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory, TimeProvider? timeProvider = null) {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _contextFactory = factory;
    }

    public async Task CompleteAsync(Guid gameSessionId, IReadOnlyList<ManualScoreInput>? values = null, CancellationToken cancellationToken = default, bool? cooperativeWon = null, int? sharedPoints = null) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        ManualGameSession manualSession = await ManualScoringUseCase.LoadAsync(db, gameSessionId, cancellationToken);
        // Retried completion never writes over the completed historical result.
        if (manualSession.GameSession.Status == GameSessionStatus.Completed)
            return;
        manualSession.CompleteScoring(values, cooperativeWon, sharedPoints, _timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
