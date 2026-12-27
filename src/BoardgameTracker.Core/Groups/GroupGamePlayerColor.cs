using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Groups;

/// <summary>Optional color default for a member of a group playing a particular game.</summary>
public sealed class GroupGamePlayerColor : Entity<(Guid GroupId, Guid GameId, Guid PlayerId)> {
    protected override (Guid GroupId, Guid GameId, Guid PlayerId)? Identity
        => GroupId != Guid.Empty && GameId != Guid.Empty && PlayerId != Guid.Empty ? (GroupId, GameId, PlayerId) : null;

    private GroupGamePlayerColor() { }

    public GroupGamePlayerColor(Guid groupId, Guid gameId, Guid playerId, PlayerColor defaultColor) {
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(gameId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        GroupId = groupId;
        GameId = gameId;
        PlayerId = playerId;
        DefaultColor = defaultColor;
    }

    public Guid GroupId { get; private set; }

    public Guid GameId { get; private set; }

    public Guid PlayerId { get; private set; }
    public PlayerColor DefaultColor {
        get;
        set {
            if (!Enum.IsDefined(value))
                throw new ArgumentOutOfRangeException("color");
            field = value;
        }
    }

    /// <summary>Requires the complete group membership; empty colors mean no color defaults.</summary>
    public static IReadOnlyList<GroupGamePlayerColor> Create(Group group, Guid gameId, IReadOnlyDictionary<Guid, PlayerColor> colors) {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(colors);
        if (colors.Keys.Any(id => !group.Players.Any(player => player.PlayerId == id)))
            throw new ArgumentException("Only group members may receive color defaults.", nameof(colors));
        if (colors.Values.Distinct().Count() != colors.Count)
            throw new ArgumentException("Group/game colors must be unique.", nameof(colors));
        return colors.Select(pair => new GroupGamePlayerColor(group.Id, gameId, pair.Key, pair.Value)).ToArray();
    }
}
