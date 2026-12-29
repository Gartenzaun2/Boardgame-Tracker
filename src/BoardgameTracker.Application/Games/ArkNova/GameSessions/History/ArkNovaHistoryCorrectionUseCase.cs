using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Persistence;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.History;

/// <summary>Replaces a completed result atomically and keeps resolved ties when the calculated scores have not changed.</summary>
public sealed class ArkNovaHistoryCorrectionUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ArkNovaHistoryCorrectionUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory) {
        _contextFactory = contextFactory;
    }

    public ArkNovaGameSessionCompletionPlan CreateCorrectionCompletionPlan(ArkNovaHistoryCorrectionDraft draft) {
        if (draft.Data.Session.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Not completed.");

        Dictionary<Guid, int> scoresByPlayerId = draft.Data.Session.Players.ToDictionary(participant => participant.PlayerId, participant =>
            ArkNovaScoringRules.CalculateNewScore(participant.ArkNova!.Attractiveness ?? throw new InvalidOperationException("Required score missing."),
                participant.ArkNova!.Conservation ?? throw new InvalidOperationException("Required score missing.")));
        IReadOnlyDictionary<Guid, int> defaultPlacementsByPlayerId = PlacementRules.CreateDefaultPlacements(scoresByPlayerId);
        bool scoresUnchanged = draft.OriginalScoresByPlayerId.All(pair => scoresByPlayerId[pair.Key] == pair.Value);

        // Renaming a player or changing reputation/cards must not discard a saved tie decision.
        // Only changed calculated scores require new default placements.
        if (scoresUnchanged) {
            Dictionary<Guid, int> savedPlacementsByPlayerId = draft.Data.Session.Players.ToDictionary(participant => participant.PlayerId, participant => participant.Placement ?? 0);
            PlacementRules.ValidateResolution(scoresByPlayerId, savedPlacementsByPlayerId);
            return new(scoresByPlayerId, savedPlacementsByPlayerId, false);
        }

        bool hasTies = scoresByPlayerId.Values.Distinct().Count() != scoresByPlayerId.Count;
        return new(scoresByPlayerId, defaultPlacementsByPlayerId, hasTies);
    }

    public async Task SaveCorrectionAsync(ArkNovaHistoryCorrectionDraft draft, IReadOnlyDictionary<Guid, int> placements, CancellationToken cancellationToken = default) {
        ArkNovaGameSessionCompletionPlan completionPlan = CreateCorrectionCompletionPlan(draft);
        PlacementRules.ValidateResolution(completionPlan.ScoresByPlayerId, placements);
        await PersistCorrectionAsync(draft.Data, placements, cancellationToken);
        draft.Saved = true;
    }

    // Replace scores, placements and assignments together; incremental writes could leave a partial correction.
    private async Task PersistCorrectionAsync(ArkNovaGameSessionResultData resultData, IReadOnlyDictionary<Guid, int> placements, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext dbContext = await _contextFactory.CreateDbContextAsync(cancellationToken);
        await using IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        GameSession gameSession = await dbContext.GameSessions.AsTracking().IgnoreAutoIncludes().Include(session => session.Players)
            .ThenInclude(participant => participant.ArkNova).SingleAsync(session => session.Id == resultData.Session.Id && session.Game.Key == ArkNovaGame.Key, cancellationToken);
        if (gameSession.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed Ark Nova sessions can be corrected.");
        if (!gameSession.Players.Select(participant => participant.PlayerId).ToHashSet().SetEquals(resultData.Session.Players.Select(participant => participant.PlayerId)))
            throw new InvalidOperationException("Participants cannot change.");
        foreach (GameSessionPlayer player in gameSession.Players) {
            ArkNovaGameSessionPlayer values = resultData.Session.Players.Single(participant => participant == player).ArkNova!;
            player.ArkNova!.SetScoreValues(values.Attractiveness, values.Conservation, values.Reputation);
            player.Placement = placements[player.PlayerId];
        }
        ArkNovaGameSessionSpecialCardAssignment[] existingCards = await dbContext.ArkNovaGameSessionSpecialCardAssignments
            .Where(assignment => assignment.GameSessionId == gameSession.Id).ToArrayAsync(cancellationToken);
        Guid[] requestedCards = resultData.SpecialCards.Select(assignment => assignment.SpecialCardId).Distinct().ToArray();
        HashSet<Guid> activeCards = [];
        if (requestedCards.Length > 0)
            activeCards = (await dbContext.ArkNovaSpecialCards.Where(card => requestedCards.Contains(card.Id) && !card.IsArchived)
                .Select(card => card.Id).ToArrayAsync(cancellationToken)).ToHashSet();
        foreach (ArkNovaGameSessionSpecialCardAssignment assignment in resultData.SpecialCards) {
            bool active = activeCards.Contains(assignment.SpecialCardId);
            bool retained = existingCards.Contains(assignment);
            if (!active && !retained)
                throw new InvalidOperationException("Archived cards cannot be newly assigned.");
        }
        await dbContext.ArkNovaGameSessionSpecialCardAssignments.Where(assignment => assignment.GameSessionId == gameSession.Id).ExecuteDeleteAsync(cancellationToken);
        dbContext.ArkNovaGameSessionSpecialCardAssignments.AddRange(resultData.SpecialCards.Select(assignment => new ArkNovaGameSessionSpecialCardAssignment(gameSession.Id, assignment.PlayerId, assignment.SpecialCardId)));
        gameSession.RecordHistoricalCorrection(DateTimeOffset.UtcNow);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
