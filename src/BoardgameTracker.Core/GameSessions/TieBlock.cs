using System.Collections.ObjectModel;

namespace BoardgameTracker.Core.GameSessions;

/// <summary>
/// Runtime resolution of one score tie, including shared places.
/// Only the final placements are persisted, not this block.
/// </summary>
public sealed class TieBlock {
    private readonly Dictionary<Guid, int> _placementsByPlayerId;

    private TieBlock(PlacementBlock block, IReadOnlyDictionary<Guid, int> currentPlacementsByPlayerId) {
        PlayerIds = block.PlayerIds.OrderBy(playerId => currentPlacementsByPlayerId[playerId]).ToArray();
        AvailablePlacements = block.AvailablePlacements;
        _placementsByPlayerId = PlayerIds.ToDictionary(playerId => playerId, playerId => currentPlacementsByPlayerId[playerId]);
        PlacementsByPlayerId = new ReadOnlyDictionary<Guid, int>(_placementsByPlayerId);
    }

    public IReadOnlyList<Guid> PlayerIds { get; }
    public IReadOnlyList<int> AvailablePlacements { get; }
    /// <summary>Exposes a read-only view of this block's current choices. Later selections are visible through the same view.</summary>
    public IReadOnlyDictionary<Guid, int> PlacementsByPlayerId { get; }

    public static TieBlock[] Create(IReadOnlyDictionary<Guid, int> scoresByPlayerId, IReadOnlyDictionary<Guid, int> currentPlacementsByPlayerId)
        => PlacementRules.GetValidatedBlocks(scoresByPlayerId, currentPlacementsByPlayerId)
            .Where(block => block.PlayerIds.Count > 1)
            .Select(block => new TieBlock(block, currentPlacementsByPlayerId))
            .ToArray();

    /// <summary>Ignore stale choices outside the editable blocks and update the complete result on success.</summary>
    public static bool TrySelectPlacement(IEnumerable<TieBlock> ties, IDictionary<Guid, int> placementsByPlayerId, Guid playerId, int placement) {
        TieBlock? block = ties.SingleOrDefault(candidate => candidate.PlayerIds.Contains(playerId));
        if (block == null || !block.AvailablePlacements.Contains(placement))
            return false;

        block.SelectPlacement(playerId, placement);
        placementsByPlayerId[playerId] = placement;
        return true;
    }

    /// <summary>Updates this block alone. Use <c>TrySelectPlacement</c> to keep the full session result in sync.</summary>
    public void SelectPlacement(Guid playerId, int placement) {
        if (!_placementsByPlayerId.ContainsKey(playerId))
            throw new ArgumentException("The player does not belong to this tie block.", nameof(playerId));
        if (!AvailablePlacements.Contains(placement))
            throw new ArgumentOutOfRangeException(nameof(placement), "The place does not belong to this tie block.");

        _placementsByPlayerId[playerId] = placement;
    }
}
