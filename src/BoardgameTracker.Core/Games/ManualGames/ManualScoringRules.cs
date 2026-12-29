using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.ManualGames;

public sealed record ManualScoreInput(Guid PlayerId, int? Points, int? Placement);
public enum ManualDecisionKind { None, Winners, Placements, WinnerTie, PlacementTies }
public sealed record ManualDecision(ManualDecisionKind Kind, IReadOnlyList<PlacementBlock> Blocks);

/// <summary>Applies the session snapshot to drafts and new results, including cooperative and points-only games.</summary>
public static class ManualScoringRules {
    /// <summary>Identifies which players still need a result choice under the recorded scoring rules.</summary>
    /// <remarks>
    /// Manual decisions include every player. With automatic ranking, a winner-only result needs
    /// only a tie at the top resolved, while full placements include every tied block.
    /// Incomplete points also return <c>None</c>, so this result alone cannot authorize completion.
    /// </remarks>
    public static ManualDecision GetDecision(ScoringRulesSnapshot rules, IReadOnlyList<ManualScoreInput> players) {
        if (rules.ResultMode is not (ManualResultMode.Winner or ManualResultMode.Placements))
            return new(ManualDecisionKind.None, []);
        if (rules.PointsResultMode == ManualPointsResultMode.Manual)
            return new(rules.ResultMode == ManualResultMode.Placements ? ManualDecisionKind.Placements : ManualDecisionKind.Winners,
                [new(1, players.Select(player => player.PlayerId).ToArray())]);
        if (players.Count == 0 || players.Any(player => player.Points == null))
            return new(ManualDecisionKind.None, []);

        IReadOnlyList<PlacementBlock> blocks = CreateScoreBlocks(rules, players);
        if (rules.ResultMode != ManualResultMode.Placements)
            return blocks[0].PlayerIds.Count > 1 ? new(ManualDecisionKind.WinnerTie, [blocks[0]]) : new(ManualDecisionKind.None, []);
        PlacementBlock[] ties = blocks.Where(block => block.PlayerIds.Count > 1).ToArray();
        return new(ties.Length > 0 ? ManualDecisionKind.PlacementTies : ManualDecisionKind.None, ties);
    }

    public static void ValidateDraft(ScoringRulesSnapshot rules, IReadOnlyList<ManualScoreInput> players, bool? cooperativeWon = null, int? sharedPoints = null) {
        rules.Validate();
        ValidateSessionValues(rules, cooperativeWon, sharedPoints, false);
        if (players.Count == 0 || players.Any(player => player.PlayerId == Guid.Empty)
            || players.Select(player => player.PlayerId).Distinct().Count() != players.Count)
            throw new ArgumentException("Each participant must occur exactly once.", nameof(players));
        if (rules.PointsMode != ManualPointsMode.PerPlayer && players.Any(player => player.Points.HasValue)
            || !rules.AllowNegativePoints && players.Any(player => player.Points < 0))
            throw new ArgumentException("Points do not match the session's scoring rules.", nameof(players));

        if (rules.ResultMode is not (ManualResultMode.Winner or ManualResultMode.Placements)) {
            if (players.Any(player => player.Placement.HasValue))
                throw new ArgumentException("This session does not capture results.", nameof(players));
            return;
        }

        if (players.Any(player => player.Placement is int rank && (rank < 1 || rank > players.Count)))
            throw new ArgumentException("A placement is outside the participant range.", nameof(players));
        if (rules.ResultMode == ManualResultMode.Winner)
            PlacementRules.ValidateWinners(players.Select(player => player.Placement).ToArray(), rules.AllowTies, complete: false);

        if (rules.PointsResultMode == ManualPointsResultMode.Manual)
            return;
        if (players.Any(player => player.Points == null)) {
            if (players.Any(player => player.Placement.HasValue))
                throw new ArgumentException("Automatic decisions require complete points.", nameof(players));
            return;
        }
        Dictionary<Guid, int?> placementsByPlayerId = players.ToDictionary(player => player.PlayerId, player => player.Placement);
        foreach (PlacementBlock block in CreateScoreBlocks(rules, players)) {
            foreach (Guid playerId in block.PlayerIds) {
                if (placementsByPlayerId[playerId] is int rank && !block.ContainsRank(rank))
                    throw new ArgumentException("A decision cannot move a player outside their point block.", nameof(players));
            }
        }
    }

    public static IReadOnlyDictionary<Guid, int?> ResolveFinal(ScoringRulesSnapshot rules, IReadOnlyList<ManualScoreInput> players, bool? cooperativeWon = null, int? sharedPoints = null) {
        ValidateDraft(rules, players, cooperativeWon, sharedPoints);
        ValidateSessionValues(rules, cooperativeWon, sharedPoints, true);
        if (rules.PointsMode == ManualPointsMode.PerPlayer && players.Any(player => player.Points == null))
            throw new ArgumentException("All participants need recorded points.", nameof(players));
        Dictionary<Guid, int?> placementsByPlayerId = players.ToDictionary(player => player.PlayerId, player => player.Placement);
        if (rules.ResultMode is not (ManualResultMode.Winner or ManualResultMode.Placements))
            return placementsByPlayerId;
        bool manual = rules.PointsResultMode == ManualPointsResultMode.Manual;
        if (!manual) {
            // Fill unique ranks before final validation. Full results still require a choice for every tied
            // player, whereas a winner-only result leaves non-winners unranked.
            foreach (PlacementBlock block in CreateScoreBlocks(rules, players)) {
                if (block.PlayerIds.Count == 1 && (rules.ResultMode == ManualResultMode.Placements || block.FirstRank == 1))
                    placementsByPlayerId[block.PlayerIds[0]] = block.FirstRank;
            }
        }

        if (rules.ResultMode == ManualResultMode.Winner)
            PlacementRules.ValidateWinners(placementsByPlayerId.Values, rules.AllowTies, complete: true);
        else
            PlacementRules.ValidateFullResult(placementsByPlayerId.Values, rules.AllowTies, requireCompetitionRanks: manual);

        return placementsByPlayerId;
    }

    private static void ValidateSessionValues(ScoringRulesSnapshot rules, bool? cooperativeWon, int? sharedPoints, bool complete) {
        if (rules.ResultMode != ManualResultMode.Cooperative && cooperativeWon.HasValue
            || complete && rules.ResultMode == ManualResultMode.Cooperative && !cooperativeWon.HasValue)
            throw new ArgumentException("A cooperative result requires a shared outcome only.");
        if (rules.PointsMode != ManualPointsMode.Shared && sharedPoints.HasValue
            || complete && rules.PointsMode == ManualPointsMode.Shared && !sharedPoints.HasValue
            || !rules.AllowNegativePoints && sharedPoints < 0)
            throw new ArgumentException("Shared points do not match the scoring rules.");
    }

    /// <summary>Called only once every participant has a score.</summary>
    private static PlacementBlock[] CreateScoreBlocks(ScoringRulesSnapshot rules, IReadOnlyList<ManualScoreInput> players)
        => PlacementRules.CreateScoreBlocks(players.ToDictionary(player => player.PlayerId, player => player.Points!.Value), rules.PointsResultMode == ManualPointsResultMode.Lowest);
}
