using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;

public sealed record ArkNovaGameSessionCompletionPlan(
    IReadOnlyDictionary<Guid, int> ScoresByPlayerId,
    IReadOnlyDictionary<Guid, int> DefaultPlacementsByPlayerId,
    bool HasTies) {
    /// <summary>Builds a provisional ranking from a loaded scoring session. Completion checks the persisted scores again.</summary>
    public static ArkNovaGameSessionCompletionPlan CreateForScoring(GameSession gameSession, IReadOnlyList<ArkNovaGameSessionPlayer> arkNovaSessionPlayers) {
        if (gameSession.Status != GameSessionStatus.Scoring)
            throw new InvalidOperationException("Only a session in scoring can be completed.");

        Dictionary<Guid, int> scoresByPlayerId = ArkNovaScoringRules.CreateScores(arkNovaSessionPlayers);
        IReadOnlyDictionary<Guid, int> placementsByPlayerId = PlacementRules.CreateDefaultPlacements(scoresByPlayerId);
        bool hasTies = scoresByPlayerId.Values.Distinct().Count() != scoresByPlayerId.Count;
        return new(scoresByPlayerId, placementsByPlayerId, hasTies);
    }
}
