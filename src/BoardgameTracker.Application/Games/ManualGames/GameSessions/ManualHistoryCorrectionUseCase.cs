using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Edits a completed result using its recorded result form even if the current game settings have changed.</summary>
public sealed class ManualHistoryCorrectionUseCase {
    private readonly TimeProvider _timeProvider;
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ManualHistoryCorrectionUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory, TimeProvider? timeProvider = null) {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _contextFactory = factory;
    }

    public async Task SaveCorrectionAsync(Guid gameSessionId, IReadOnlyList<ManualScoreInput> values, CancellationToken cancellationToken = default, bool? cooperativeWon = null, int? sharedPoints = null) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        ManualGameSession manualSession = await ManualScoringUseCase.LoadAsync(db, gameSessionId, cancellationToken, includeGame: true);
        if (manualSession.GameSession.Status != GameSessionStatus.Completed || !ManualGame.MatchesKey(manualSession.GameSession.Game.Key))
            throw new InvalidOperationException("Only completed ManualGames sessions can be corrected.");
        manualSession.CorrectResult(values, cooperativeWon, sharedPoints, _timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
