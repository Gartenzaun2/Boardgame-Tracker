using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

/// <summary>Edits a completed result using its recorded result form even if the current game settings have changed.</summary>
public sealed class ManualHistoryCorrectionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ManualHistoryCorrectionUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task SaveCorrectionAsync(Guid gameSessionId, IReadOnlyList<ManualScoreInput> values, CancellationToken cancellationToken = default, bool? cooperativeWon = null, int? sharedPoints = null) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        ManualGameSession context = await ManualScoringUseCase.LoadAsync(db, gameSessionId, cancellationToken);
        string key = await db.Games.Where(game => game.Id == context.Session.GameId).Select(game => game.Key).SingleAsync(cancellationToken);
        if (context.Session.Status != GameSessionStatus.Completed || !ManualGame.MatchesKey(key))
            throw new InvalidOperationException("Only completed ManualGames sessions can be corrected.");
        ManualHistoricalResult form = ManualHistoricalResult.FromValues(ManualScoringUseCase.ReadValues(context), context.ScoringRulesSnapshot, context.CooperativeWon, context.SharedPoints);
        if (values.Count != context.Session.Players.Count
            || !values.Select(player => player.PlayerId).ToHashSet().SetEquals(context.Session.Players.Select(player => player.PlayerId)))
            throw new ArgumentException("Participants cannot change.", nameof(values));
        form.ValidateCorrection(values, context.ScoringRulesSnapshot, cooperativeWon, sharedPoints);
        context.SetResult(cooperativeWon, sharedPoints);
        foreach (ManualScoreInput value in values) {
            GameSessionPlayer participant = context.Session.Players.Single(player => player.PlayerId == value.PlayerId);
            if (form.HasPoints)
                participant.Manual!.Points = value.Points;
            if (form.Placements != ManualHistoricalPlacements.None)
                participant.Placement = value.Placement;
        }
        context.Session.RecordHistoricalCorrection(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
