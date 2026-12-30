using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Preserves the relative decisions of unchanged tied groups, including when their rank range shifts.</summary>
public sealed record TerraformingMarsPlacements(Dictionary<Guid, int> PlacementsByPlayerId, IReadOnlyList<TieBlock> Ties) {
    /// <summary>Returns proposed placements and the tied groups that still need a decision.</summary>
    /// <remarks>
    /// Live scoring offers all ties. For a correction, reuse a decision only when the same players
    /// still share the same score. Move each player's offset from the old block's first rank to the
    /// new block's first rank. Only changed blocks remain editable.
    /// </remarks>
    /// <example>
    /// Two players tied at 50 points previously occupied ranks 2 and 3. If a corrected score moves
    /// the leader below both of them, their block now starts at 1. The player previously assigned
    /// rank 3 keeps the offset of one and moves to rank 2.
    /// </example>
    public static TerraformingMarsPlacements Create(GameSession gameSession, IReadOnlyDictionary<Guid, int> scoresByPlayerId) {
        Dictionary<Guid, int> placementsByPlayerId = PlacementRules.CreateDefaultPlacements(scoresByPlayerId);
        IReadOnlyList<TieBlock> blocks = TieBlock.Create(scoresByPlayerId, placementsByPlayerId);
        if (gameSession.Status != GameSessionStatus.Completed)
            return new(placementsByPlayerId, blocks);

        // Completed sessions have a score and placement for every participant.
        Dictionary<Guid, int> previousScoresByPlayerId = gameSession.Players.ToDictionary(sessionPlayer => sessionPlayer.PlayerId, sessionPlayer =>
            sessionPlayer.Points ?? throw new InvalidOperationException("Missing historical points."));
        ILookup<int, Guid> playerIdsByScore = previousScoresByPlayerId.ToLookup(score => score.Value, score => score.Key);
        Dictionary<Guid, int> previousPlacementsByPlayerId = gameSession.Players.ToDictionary(sessionPlayer => sessionPlayer.PlayerId, sessionPlayer =>
            sessionPlayer.Placement ?? throw new InvalidOperationException("Missing historical placement."));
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
