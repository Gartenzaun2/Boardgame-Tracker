using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Persistence;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.History;

public sealed class ArkNovaHistoryCorrectionUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, ArkNovaGameSessionResultQuery resultQuery)
{
    public async Task<ArkNovaHistoryCorrectionDraft> LoadCorrectionDraftAsync(Guid gameSessionId, CancellationToken cancellationToken = default)
    {
        ArkNovaGameSessionResultData? gameSessionResult = await resultQuery.LoadGameSessionResultAsync(gameSessionId, cancellationToken);
        if (gameSessionResult?.Session.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed sessions can be corrected.");
        return new(gameSessionResult);
    }
    public ArkNovaGameSessionCompletionPlan CreateCorrectionCompletionPlan(ArkNovaHistoryCorrectionDraft draft)
    {
        if (draft.Data.Session.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Not completed.");
        Dictionary<Guid, int> scores = draft.Data.Session.Players.ToDictionary(p => p.PlayerId, p =>
            ArkNovaScoringRules.CalculateNewScore(p.ArkNova!.Attractiveness ?? throw new InvalidOperationException("Required score missing."),
                p.ArkNova!.Conservation ?? throw new InvalidOperationException("Required score missing.")));
        IReadOnlyDictionary<Guid, int> defaultPlacements = ArkNovaPlacementRules.CreateDefaultPlacements(scores);
        bool unchanged = draft.OriginalScores.All(pair => scores[pair.Key] == pair.Value);
        // Renaming a player or changing reputation/cards must not discard a saved tie decision.
        // Only changed calculated scores require new default placements.
        if (unchanged)
        {
            Dictionary<Guid, int> savedPlacements = draft.Data.Session.Players.ToDictionary(p => p.PlayerId, p => p.Placement ?? 0);
            ArkNovaPlacementRules.ValidateResolution(scores, savedPlacements);
            return new(scores, savedPlacements, false);
        }
        return new(scores, defaultPlacements, scores.Values.Distinct().Count() != scores.Count);
    }
    public async Task SaveCorrectionAsync(ArkNovaHistoryCorrectionDraft draft, IReadOnlyDictionary<Guid, int> placements, CancellationToken cancellationToken = default)
    {
        ArkNovaGameSessionCompletionPlan completionPlan = CreateCorrectionCompletionPlan(draft);
        ArkNovaPlacementRules.ValidateResolution(completionPlan.Scores, placements);
        await PersistCorrectionAsync(draft.Data, placements, cancellationToken);
        draft.Saved = true;
    }
    // Replace scores, placements and assignments together; incremental writes could leave a partial correction.
    private async Task PersistCorrectionAsync(ArkNovaGameSessionResultData resultData, IReadOnlyDictionary<Guid, int> placements, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await dbContext.GameSessions.AsTracking().IgnoreAutoIncludes().Include(s => s.Players)
            .ThenInclude(p => p.ArkNova).SingleAsync(s => s.Id == resultData.Session.Id && s.Game.Key == ArkNovaGame.Key, cancellationToken);
        if (gameSession.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed Ark Nova sessions can be corrected.");
        if (!gameSession.Players.Select(p => p.PlayerId).ToHashSet().SetEquals(resultData.Session.Players.Select(p => p.PlayerId)))
            throw new InvalidOperationException("Participants cannot change.");
        foreach (GameSessionPlayer player in gameSession.Players)
        {
            ArkNovaGameSessionPlayer values = resultData.Session.Players.Single(p => p == player).ArkNova!;
            player.ArkNova!.SetScoreValues(values.Attractiveness, values.Conservation, values.Reputation);
            player.SetPlacement(placements[player.PlayerId]);
        }
        ArkNovaGameSessionSpecialCardAssignment[] existingCards = await dbContext.ArkNovaGameSessionSpecialCardAssignments
            .Where(c => c.GameSessionId == gameSession.Id).ToArrayAsync(cancellationToken);
        Guid[] requestedCards = resultData.SpecialCards.Select(assignment => assignment.SpecialCardId).Distinct().ToArray();
        HashSet<Guid> activeCards = [];
        if (requestedCards.Length > 0)
            activeCards = (await dbContext.ArkNovaSpecialCards.Where(card => requestedCards.Contains(card.Id) && !card.IsArchived)
                .Select(card => card.Id).ToArrayAsync(cancellationToken)).ToHashSet();
        foreach (ArkNovaGameSessionSpecialCardAssignment assignment in resultData.SpecialCards)
        {
            bool active = activeCards.Contains(assignment.SpecialCardId);
            bool retained = existingCards.Contains(assignment);
            if (!active && !retained)
                throw new InvalidOperationException("Archived cards cannot be newly assigned.");
        }
        await dbContext.ArkNovaGameSessionSpecialCardAssignments.Where(c => c.GameSessionId == gameSession.Id).ExecuteDeleteAsync(cancellationToken);
        dbContext.ArkNovaGameSessionSpecialCardAssignments.AddRange(resultData.SpecialCards.Select(c => new ArkNovaGameSessionSpecialCardAssignment(gameSession.Id, c.PlayerId, c.SpecialCardId)));
        gameSession.RecordHistoricalCorrection(DateTimeOffset.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task DeleteCompletedGameSessionAsync(Guid gameSessionId, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext dbContext = await contextFactory.CreateDbContextAsync(cancellationToken);
        GameSession gameSession = await dbContext.GameSessions.AsTracking().IgnoreAutoIncludes().SingleAsync(s => s.Id == gameSessionId && s.Game.Key == ArkNovaGame.Key, cancellationToken);
        if (gameSession.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed sessions can be deleted here.");
        dbContext.GameSessions.Remove(gameSession);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
