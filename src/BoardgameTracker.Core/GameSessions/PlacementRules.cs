namespace BoardgameTracker.Core.GameSessions;

/// <summary>Players eligible for the same contiguous range of ranks, independent of their current choices.</summary>
public sealed record PlacementBlock(int FirstRank, IReadOnlyList<Guid> PlayerIds) {
    public IReadOnlyList<int> AvailablePlacements => Enumerable.Range(FirstRank, PlayerIds.Count).ToArray();

    public bool ContainsRank(int rank)
        => rank >= FirstRank && rank < FirstRank + PlayerIds.Count;
}

/// <summary>Builds competition ranks and checks the choices allowed within each original score block.</summary>
public static class PlacementRules {
    /// <summary>Each player consumes one position even when several share the first rank of a block.</summary>
    /// <example>
    /// Scores of 12, 12 and 8 give the tied players positions 1 and 2 to choose from.
    /// Even if both keep rank 1, the player with 8 points starts at rank 3.
    /// </example>
    public static PlacementBlock[] CreateScoreBlocks(IReadOnlyDictionary<Guid, int> scoresByPlayerId, bool lowestWins = false) {
        ArgumentNullException.ThrowIfNull(scoresByPlayerId);
        IEnumerable<IGrouping<int, Guid>> groups = scoresByPlayerId.GroupBy(score => score.Value, score => score.Key);
        if (lowestWins)
            groups = groups.OrderBy(group => group.Key);
        else
            groups = groups.OrderByDescending(group => group.Key);

        List<PlacementBlock> blocks = [];
        int firstRank = 1;
        foreach (IGrouping<int, Guid> group in groups) {
            Guid[] playerIds = group.ToArray();
            blocks.Add(new(firstRank, playerIds));
            firstRank += playerIds.Length;
        }

        return [.. blocks];
    }

    public static Dictionary<Guid, int> CreateDefaultPlacements(IReadOnlyDictionary<Guid, int> scoresByPlayerId) {
        Dictionary<Guid, int> placementsByPlayerId = [];
        foreach (PlacementBlock block in CreateScoreBlocks(scoresByPlayerId)) {
            foreach (Guid playerId in block.PlayerIds)
                placementsByPlayerId.Add(playerId, block.FirstRank);
        }

        return placementsByPlayerId;
    }

    /// <summary>Every score needs a rank in its own block. Shared and vacant ranks remain valid.</summary>
    public static void ValidateResolution(IReadOnlyDictionary<Guid, int> scoresByPlayerId, IReadOnlyDictionary<Guid, int> placementsByPlayerId)
        => GetValidatedBlocks(scoresByPlayerId, placementsByPlayerId);

    internal static PlacementBlock[] GetValidatedBlocks(IReadOnlyDictionary<Guid, int> scoresByPlayerId, IReadOnlyDictionary<Guid, int> placementsByPlayerId) {
        ArgumentNullException.ThrowIfNull(scoresByPlayerId);
        ArgumentNullException.ThrowIfNull(placementsByPlayerId);
        if (scoresByPlayerId.Count == 0 || scoresByPlayerId.Count != placementsByPlayerId.Count)
            throw new ArgumentException("Every scored player needs exactly one placement.", nameof(placementsByPlayerId));

        PlacementBlock[] blocks = CreateScoreBlocks(scoresByPlayerId);
        foreach (PlacementBlock block in blocks) {
            foreach (Guid playerId in block.PlayerIds) {
                if (!placementsByPlayerId.TryGetValue(playerId, out int rank) || !block.ContainsRank(rank))
                    throw new ArgumentException("A placement is missing or outside its original score block.", nameof(placementsByPlayerId));
            }
        }

        return blocks;
    }

    /// <summary>A winner-only result leaves all other players unranked. An empty draft is allowed.</summary>
    public static void ValidateWinners(IReadOnlyCollection<int?> ranks, bool allowTies, bool complete) {
        if (ranks.Any(rank => rank is not (null or 1)))
            throw new ArgumentException("Only first place may be recorded.", nameof(ranks));

        int winners = ranks.Count(rank => rank == 1);
        if (complete && winners == 0 || !allowTies && winners > 1)
            throw new ArgumentException("The winner selection does not match the scoring rules.", nameof(ranks));
    }

    /// <summary>Checks a full result that requires first place. Free tie resolution can leave other ranks vacant.</summary>
    public static void ValidateFullResult(IReadOnlyCollection<int?> ranks, bool allowTies, bool requireCompetitionRanks) {
        if (!ranks.Contains(1) || ranks.Any(rank => rank == null || rank < 1 || rank > ranks.Count))
            throw new ArgumentException("Every player needs a valid rank and someone must be first.", nameof(ranks));

        int expectedRank = 1;
        foreach (IGrouping<int?, int?> group in ranks.GroupBy(rank => rank).OrderBy(group => group.Key)) {
            if (requireCompetitionRanks && group.Key != expectedRank || !allowTies && group.Count() > 1)
                throw new ArgumentException("The placements do not match the scoring rules.", nameof(ranks));
            expectedRank += group.Count();
        }
    }
}
