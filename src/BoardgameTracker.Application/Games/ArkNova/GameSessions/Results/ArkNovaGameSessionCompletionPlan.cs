using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;

public sealed record ArkNovaGameSessionCompletionPlan(
    IReadOnlyDictionary<Guid, int> Scores,
    IReadOnlyDictionary<Guid, int> DefaultPlacements,
    bool HasTies) {
    /// <summary>Builds a provisional ranking from a loaded scoring session. Completion checks the persisted scores again.</summary>
    public static ArkNovaGameSessionCompletionPlan CreateForScoring(GameSession session) {
        if (session.Status != GameSessionStatus.Scoring)
            throw new InvalidOperationException("Only a session in scoring can be completed.");
        Dictionary<Guid, int> scores = CreateScores(session);
        IReadOnlyDictionary<Guid, int> placements = ArkNovaPlacementRules.CreateDefaultPlacements(scores);

        return new ArkNovaGameSessionCompletionPlan(
            scores,
            placements,
            scores.GroupBy(x => x.Value).Any(group => group.Count() > 1));
    }

    internal static Dictionary<Guid, int> CreateScores(GameSession session) {
        if (session.Players.Count == 0 || session.Players.Any(x => x.ArkNova?.Attractiveness is null || x.ArkNova!.Conservation is null))
            throw new InvalidOperationException("Attractiveness and conservation are required for every player.");

        return session.Players.ToDictionary(
            player => player.PlayerId,
            player => ArkNovaScoringRules.CalculateNewScore(
                player.ArkNova!.Attractiveness!.Value,
                player.ArkNova!.Conservation!.Value));
    }
}
