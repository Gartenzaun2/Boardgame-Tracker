using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Preserves the relative decisions of unchanged tied groups, including when their rank range shifts.</summary>
public sealed record TerraformingMarsPlacements(Dictionary<Guid, int> PlacementsByPlayerId, IReadOnlyList<TieBlock> Ties) {
    public static TerraformingMarsPlacements Create(GameSession session, IReadOnlyDictionary<Guid, int> scoresByPlayerId) {
        Dictionary<Guid, int> placementsByPlayerId = PlacementRules.CreateDefaultPlacements(scoresByPlayerId);
        IReadOnlyList<TieBlock> blocks = TieBlock.Create(scoresByPlayerId, placementsByPlayerId);
        if (session.Status != GameSessionStatus.Completed)
            return new(placementsByPlayerId, blocks);

        // Completed sessions have a score and placement for every participant.
        Dictionary<Guid, int> previousScoresByPlayerId = session.Players.ToDictionary(player => player.PlayerId, player => player.TerraformingMars!.Points!.Value);
        ILookup<int, Guid> playerIdsByScore = previousScoresByPlayerId.ToLookup(score => score.Value, score => score.Key);
        Dictionary<Guid, int> previousPlacementsByPlayerId = session.Players.ToDictionary(player => player.PlayerId, player => player.Placement!.Value);
        Dictionary<Guid, int> defaultPlacementsByPlayerId = PlacementRules.CreateDefaultPlacements(previousScoresByPlayerId);
        List<TieBlock> affected = [];
        foreach (TieBlock block in blocks) {
            int score = scoresByPlayerId[block.PlayerIds[0]];
            if (!block.PlayerIds.ToHashSet().SetEquals(playerIdsByScore[score])) {
                affected.Add(block);
                continue;
            }

            foreach (Guid playerId in block.PlayerIds)
                placementsByPlayerId[playerId] += previousPlacementsByPlayerId[playerId] - defaultPlacementsByPlayerId[playerId];
        }
        return new(placementsByPlayerId, affected);
    }
}
