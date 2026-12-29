using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Validates the final draft against the rules captured at start and commits the result and status together.</summary>
public sealed class CompleteManualGameSessionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public CompleteManualGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task CompleteAsync(Guid gameSessionId, IReadOnlyList<ManualScoreInput>? values = null, CancellationToken cancellationToken = default, bool? cooperativeWon = null, int? sharedPoints = null) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        ManualGameSession context = await ManualScoringUseCase.LoadAsync(db, gameSessionId, cancellationToken);
        // Retried completion never writes over the completed historical result.
        if (context.Session.Status == GameSessionStatus.Completed)
            return;
        if (context.Session.Status != GameSessionStatus.Scoring)
            throw new InvalidOperationException("Only scoring sessions can be completed.");
        if (values != null)
            ManualScoringUseCase.ApplyDraft(context, values, cooperativeWon, sharedPoints);
        IReadOnlyDictionary<Guid, int?> placements = ManualScoringRules.ResolveFinal(context.ScoringRulesSnapshot, ManualScoringUseCase.ReadValues(context), context.CooperativeWon, context.SharedPoints);
        foreach (GameSessionPlayer player in context.Session.Players)
            player.Placement = placements[player.PlayerId];
        context.Session.Complete(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
