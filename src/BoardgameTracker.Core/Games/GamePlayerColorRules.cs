using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Games;

/// <summary>A game's allowed subset of the shared semantic colors. Empty means no player colors.</summary>
public sealed class GamePlayerColorRules(string gameKey, IReadOnlyList<PlayerColor> allowedColors) {
    public string GameKey { get; } = gameKey;
    public IReadOnlyList<PlayerColor> AllowedColors { get; } = Array.AsReadOnly(allowedColors.ToArray());

    public bool Allows(PlayerColor color)
        => AllowedColors.Contains(color);

    /// <summary>
    /// Assigns colors to distinct group members in preparation order. The first player with a valid
    /// default reserves it. Only then do players without a reservation receive the first free color
    /// in palette order, so an earlier gap cannot take a later player's default.
    /// </summary>
    /// <exception cref="InvalidOperationException">The palette has too few distinct colors for the group.</exception>
    public static Dictionary<Guid, PlayerColor> AssignPreparationColors(IReadOnlyList<GroupPlayer> orderedGroupPlayers, IReadOnlyDictionary<Guid, PlayerColor> defaultColorsByPlayerId, IReadOnlyList<PlayerColor> allowedColors) {
        Dictionary<Guid, PlayerColor> colorsByPlayerId = [];
        HashSet<PlayerColor> usedColors = [];

        foreach (GroupPlayer groupPlayer in orderedGroupPlayers) {
            if (!defaultColorsByPlayerId.TryGetValue(groupPlayer.PlayerId, out PlayerColor color) || !allowedColors.Contains(color))
                continue;

            if (usedColors.Add(color))
                colorsByPlayerId[groupPlayer.PlayerId] = color;
        }

        foreach (GroupPlayer groupPlayer in orderedGroupPlayers.Where(groupPlayer => !colorsByPlayerId.ContainsKey(groupPlayer.PlayerId))) {
            PlayerColor color = allowedColors.First(candidate => !usedColors.Contains(candidate));
            colorsByPlayerId[groupPlayer.PlayerId] = color;
            usedColors.Add(color);
        }

        return colorsByPlayerId;
    }

    public void Validate(IEnumerable<PlayerColor?> selection) {
        PlayerColor[] assigned = [.. selection.OfType<PlayerColor>()];
        if (assigned.Any(color => !Allows(color)))
            throw new ArgumentOutOfRangeException(nameof(selection), "A selected player color is not allowed for this game.");
        if (assigned.Distinct().Count() != assigned.Length)
            throw new InvalidOperationException("Group default colors must be unique within the game.");
    }
}
