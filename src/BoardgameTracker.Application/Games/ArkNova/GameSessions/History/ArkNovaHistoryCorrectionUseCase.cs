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
    private readonly TimeProvider _timeProvider;
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public ArkNovaHistoryCorrectionUseCase(IDbContextFactory<BoardgameTrackerDbContext> contextFactory, TimeProvider? timeProvider = null) {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _contextFactory = contextFactory;
    }

    public ArkNovaGameSessionCompletionPlan CreateCorrectionCompletionPlan(ArkNovaHistoryCorrectionDraft draft) {
        if (draft.Data.GameSession.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Not completed.");

        Dictionary<Guid, int> scoresByPlayerId = ArkNovaScoringRules.CreateScores(draft.Data.Players);
        IReadOnlyDictionary<Guid, int> defaultPlacementsByPlayerId = PlacementRules.CreateDefaultPlacements(scoresByPlayerId);
        bool scoresUnchanged = draft.OriginalScoresByPlayerId.All(pair => scoresByPlayerId[pair.Key] == pair.Value);

        // Renaming a player or changing reputation/cards must not discard a saved tie decision.
        // Only changed calculated scores require new default placements.
        if (scoresUnchanged) {
            Dictionary<Guid, int> savedPlacementsByPlayerId = draft.Data.GameSession.Players.ToDictionary(sessionPlayer => sessionPlayer.PlayerId, sessionPlayer => sessionPlayer.Placement ?? 0);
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
        var (gameSession, anSessionPlayers) = await ArkNovaSessionQuery.LoadAsync(dbContext, resultData.GameSession.Id, GameSessionStatus.Completed, trackChanges: true, cancellationToken)
            ?? throw new InvalidOperationException("Only completed Ark Nova sessions can be corrected.");
        if (!gameSession.Players.Select(sessionPlayer => sessionPlayer.PlayerId).ToHashSet().SetEquals(resultData.GameSession.Players.Select(sessionPlayer => sessionPlayer.PlayerId)))
            throw new InvalidOperationException("Participants cannot change.");
        foreach (ArkNovaGameSessionPlayer anSessionPlayer in anSessionPlayers) {
            ArkNovaGameSessionPlayer editedAnSessionPlayer = resultData.Players.Single(candidate => candidate == anSessionPlayer);
            anSessionPlayer.SetScoreValues(editedAnSessionPlayer.Attractiveness, editedAnSessionPlayer.Conservation, editedAnSessionPlayer.Reputation);
            anSessionPlayer.SessionPlayer.Placement = placements[anSessionPlayer.PlayerId];
        }
        ArkNovaGameSessionSpecialCardAssignment[] existingCards = await dbContext.ArkNovaGameSessionSpecialCardAssignments
            .Where(assignment => assignment.GameSessionId == gameSession.Id).ToArrayAsync(cancellationToken);
        Guid[] requestedCardIds = resultData.SpecialCards.Select(assignment => assignment.SpecialCardId).Distinct().ToArray();
        HashSet<Guid> activeCardIds = [];
        if (requestedCardIds.Length > 0)
            activeCardIds = (await dbContext.ArkNovaSpecialCards.Where(card => requestedCardIds.Contains(card.Id) && !card.IsArchived)
                .Select(card => card.Id).ToArrayAsync(cancellationToken)).ToHashSet();
        foreach (ArkNovaGameSessionSpecialCardAssignment assignment in resultData.SpecialCards) {
            bool active = activeCardIds.Contains(assignment.SpecialCardId);
            bool retained = existingCards.Contains(assignment);
            if (!active && !retained)
                throw new InvalidOperationException("Archived cards cannot be newly assigned.");
        }
        // ExecuteDelete bypasses tracking. Compare the assignment keys before replacing
        // the set so an unchanged correction does not manufacture a modification.
        if (!existingCards.ToHashSet().SetEquals(resultData.SpecialCards)) {
            await dbContext.ArkNovaGameSessionSpecialCardAssignments.Where(assignment => assignment.GameSessionId == gameSession.Id)
                .ExecuteDeleteAsync(cancellationToken);
            dbContext.ArkNovaGameSessionSpecialCardAssignments.AddRange(resultData.SpecialCards.Select(assignment =>
                new ArkNovaGameSessionSpecialCardAssignment(gameSession.Id, assignment.PlayerId, assignment.SpecialCardId)));
        } else if (!dbContext.ChangeTracker.HasChanges())
            return;


        gameSession.RecordHistoricalCorrection(_timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
