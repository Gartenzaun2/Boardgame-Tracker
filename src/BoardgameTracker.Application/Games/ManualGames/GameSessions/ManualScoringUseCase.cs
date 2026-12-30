using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Saves partial input without completing the game. Missing points remain distinct from zero.</summary>
public sealed class ManualScoringUseCase {
    private readonly TimeProvider _timeProvider;
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ManualScoringUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory, TimeProvider? timeProvider = null) {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _contextFactory = factory;
    }

    public async Task SaveDraftAsync(Guid gameSessionId, IReadOnlyList<ManualScoreInput> values, CancellationToken cancellationToken = default, bool? cooperativeWon = null, int? sharedPoints = null) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        ManualGameSession manualSession = await LoadAsync(db, gameSessionId, cancellationToken);
        manualSession.ApplyScoringDraft(values, cooperativeWon, sharedPoints, _timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    internal static async Task<ManualGameSession> LoadAsync(BoardgameTrackerDbContext db, Guid gameSessionId, CancellationToken token, bool includeGame = false) {
        IQueryable<ManualGameSession> query = db.ManualGameSessions.AsTracking().IgnoreAutoIncludes();
        if (includeGame)
            query = query.Include(manualSession => manualSession.GameSession).ThenInclude(gameSession => gameSession.Game);
        return await query
            .Include(manualSession => manualSession.GameSession).ThenInclude(gameSession => gameSession.Players)
            .SingleOrDefaultAsync(manualSession => manualSession.GameSessionId == gameSessionId, token)
            ?? throw new InvalidOperationException("Manual session not found.");
    }
}
