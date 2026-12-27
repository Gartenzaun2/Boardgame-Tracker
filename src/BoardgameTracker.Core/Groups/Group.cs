using BoardgameTracker.Core.Names;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Groups;

/// <summary>
/// Aggregate root for a fixed group composition, its default player order and lifecycle flags.
/// </summary>
public sealed class Group : Entity<Guid> {
    protected override Guid? Identity
        => Id != Guid.Empty ? Id : null;

    private readonly List<GroupPlayer> _players = [];

    private Group() { }

    public Group(string name, IReadOnlyList<Player> players, Guid? id = null) {
        ArgumentNullException.ThrowIfNull(players);
        Id = id ?? Guid.CreateVersion7();
        ArgumentOutOfRangeException.ThrowIfEqual(Id, Guid.Empty);
        Name = name;
        if (players.Count == 0 || players.Distinct().Count() != players.Count)
            throw new ArgumentException("The group needs a nonempty list of distinct players.", nameof(players));
        foreach (Player player in players)
            _players.Add(new GroupPlayer(Id, player, _players.Count + 1));
    }

    /// <summary>Import uses mapped keys only. Reload before following member navigation properties.</summary>
    public static Group CreateFromImportedMembership(string name, IReadOnlyList<Guid> playerIds, Guid id)
        => new(name, playerIds, id);

    internal Group(string name, IReadOnlyList<Guid> playerIds, Guid? id = null) {
        ArgumentNullException.ThrowIfNull(playerIds);
        Id = id ?? Guid.CreateVersion7();
        ArgumentOutOfRangeException.ThrowIfEqual(Id, Guid.Empty);
        Name = name;
        if (playerIds.Count == 0 || playerIds.Distinct().Count() != playerIds.Count)
            throw new ArgumentException("The group needs a nonempty list of distinct players.", nameof(playerIds));
        foreach (Guid playerId in playerIds)
            _players.Add(new GroupPlayer(Id, playerId, _players.Count + 1));
    }

    public Guid Id { get; private set; }

    public string Name {
        get;
        set => field = EntityName.Normalize(value);
    } = string.Empty;

    public bool IsArchived { get; set; }

    /// <summary>Include explicitly when membership is needed.</summary>
    public IReadOnlyCollection<GroupPlayer> Players => _players;

    public void SetDefaultOrder(IReadOnlyList<Guid> orderedPlayerIds) {
        ArgumentNullException.ThrowIfNull(orderedPlayerIds);

        if (orderedPlayerIds.Count != _players.Count)
            throw new ArgumentException("The order must include every group player.", nameof(orderedPlayerIds));
        if (orderedPlayerIds.Distinct().Count() != orderedPlayerIds.Count)
            throw new ArgumentException("The order cannot repeat a player.", nameof(orderedPlayerIds));

        Dictionary<Guid, GroupPlayer> playersById = _players.ToDictionary(groupPlayer => groupPlayer.PlayerId);
        if (!orderedPlayerIds.All(playersById.ContainsKey))
            throw new ArgumentException("The order contains an unknown player.", nameof(orderedPlayerIds));

        for (int index = 0; index < orderedPlayerIds.Count; index++)
            playersById[orderedPlayerIds[index]].SetDefaultOrder(index + 1);
    }

    /// <summary>Only an explicitly recorded session order replaces the group's default.</summary>
    public void ApplyStartingOrder(GameSession gameSession) {
        ArgumentNullException.ThrowIfNull(gameSession);
        if (gameSession.GroupId != Id)
            throw new ArgumentException("The session must belong to this group.", nameof(gameSession));
        if (gameSession.HasStartingOrder)
            SetDefaultOrder(gameSession.Players.OrderBy(player => player.Order).Select(player => player.PlayerId).ToArray());
    }
}
