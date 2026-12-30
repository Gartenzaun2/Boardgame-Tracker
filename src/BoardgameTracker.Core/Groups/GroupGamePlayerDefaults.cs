using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Groups;

/// <summary>Starting order and color defaults for a member of a group playing a particular game.</summary>
public sealed class GroupGamePlayerDefaults : Entity<(Guid GroupId, Guid GameId, Guid PlayerId)> {
    protected override (Guid GroupId, Guid GameId, Guid PlayerId)? Identity
        => GroupId != Guid.Empty && GameId != Guid.Empty && PlayerId != Guid.Empty ? (GroupId, GameId, PlayerId) : null;

    private GroupGamePlayerDefaults() { }

    public GroupGamePlayerDefaults(Guid groupId, Guid gameId, Guid playerId, PlayerColor? color, int? order = null) {
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(gameId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        GroupId = groupId;
        GameId = gameId;
        PlayerId = playerId;
        if (order is <= 0)
            throw new ArgumentOutOfRangeException(nameof(order));
        if (order == null && color == null)
            throw new ArgumentException("At least one default is required.");
        Order = order;
        Color = color;
    }

    public Guid GroupId { get; private set; }

    public Guid GameId { get; private set; }

    public Guid PlayerId { get; private set; }

    public int? Order { get; private set; }

    public PlayerColor? Color {
        get;
        set {
            if (value.HasValue && !Enum.IsDefined(value.Value))
                throw new ArgumentOutOfRangeException("color");
            if (value == null && Order == null)
                throw new ArgumentException("At least one default is required.");
            field = value;
        }
    }

    /// <summary>Orders must cover the entire group. Colors may cover only some members.</summary>
    public static IReadOnlyList<GroupGamePlayerDefaults> Create(Group group, Guid gameId,
        IReadOnlyDictionary<Guid, PlayerColor> colors, IReadOnlyDictionary<Guid, int>? orders = null) {
        HashSet<Guid> members = [.. group.Players.Select(groupPlayer => groupPlayer.PlayerId)];
        if (!members.IsSupersetOf(colors.Keys) || colors.Values.Distinct().Count() != colors.Count)
            throw new ArgumentException("Only distinct member colors are allowed.", nameof(colors));
        if (orders != null) {
            if (!members.SetEquals(orders.Keys))
                throw new ArgumentException("Order must cover all group members.", nameof(orders));
            GameSession.ValidateStartingOrder(orders.Values.Select(order => (int?)order).ToArray());
        }

        return members.Where(id => orders != null || colors.ContainsKey(id))
            .Select(id => new GroupGamePlayerDefaults(group.Id, gameId, id,
                colors.TryGetValue(id, out PlayerColor color) ? color : null, orders?[id])).ToArray();
    }
}
