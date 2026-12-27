using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Preserves the relative decisions of unchanged tied groups, including when their rank range shifts.</summary>
public sealed record TerraformingMarsPlacements(Dictionary<Guid, int> Placements, IReadOnlyList<TieBlock> Ties) {
    public static TerraformingMarsPlacements Create(GameSession session, IReadOnlyDictionary<Guid, int> scores) {
        Dictionary<Guid, int> placements = new(PlacementRules.CreateDefaultPlacements(scores));
        IReadOnlyList<TieBlock> blocks = TieBlock.Create(scores, placements);
        if (session.Status != GameSessionStatus.Completed)
            return new(placements, blocks);

        Dictionary<Guid, int> previous = session.Players.ToDictionary(player => player.PlayerId, player => player.TerraformingMars!.Points!.Value);
        IReadOnlyDictionary<Guid, int> defaults = PlacementRules.CreateDefaultPlacements(previous);
        List<TieBlock> affected = [];
        foreach (TieBlock block in blocks) {
            int score = scores[block.PlayerIds[0]];
            if (!block.PlayerIds.ToHashSet().SetEquals(previous.Where(pair => pair.Value == score).Select(pair => pair.Key))) {
                affected.Add(block);
                continue;
            }

            foreach (GameSessionPlayer player in session.Players.Where(player => block.PlayerIds.Contains(player.PlayerId)))
                placements[player.PlayerId] += player.Placement!.Value - defaults[player.PlayerId];
        }
        return new(placements, affected);
    }
}
