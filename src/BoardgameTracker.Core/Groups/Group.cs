using BoardgameTracker.Core.Names;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
namespace BoardgameTracker.Core.Groups;

/// <summary>
/// Aggregate root for a fixed group composition, its default player order and lifecycle flags.
/// </summary>
public sealed class Group : Entity<Guid>
{
    protected override Guid? Identity
        => Id != Guid.Empty ? Id : null;

    private readonly List<GroupPlayer> _players = [];

    private Group()
    {
    }

    public Group(string name, IReadOnlyList<Player> players, Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(players);
        Id = id ?? Guid.CreateVersion7();
        ArgumentOutOfRangeException.ThrowIfEqual(Id, Guid.Empty);
        SetName(name);
        if (players.Count == 0 || players.Distinct().Count() != players.Count)
            throw new ArgumentException("The group needs a nonempty list of distinct players.", nameof(players));
        foreach (Player player in players)
            _players.Add(new GroupPlayer(Id, player, _players.Count + 1));
    }

    /// <summary>Import uses mapped keys only. Reload before following member navigation properties.</summary>
    public static Group FromImportedMembership(string name, IReadOnlyList<Guid> playerIds, Guid id)
        => new(name, playerIds, id);

    internal Group(string name, IReadOnlyList<Guid> playerIds, Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(playerIds);
        Id = id ?? Guid.CreateVersion7();
        ArgumentOutOfRangeException.ThrowIfEqual(Id, Guid.Empty);
        SetName(name);
        if (playerIds.Count == 0 || playerIds.Distinct().Count() != playerIds.Count)
            throw new ArgumentException("The group needs a nonempty list of distinct players.", nameof(playerIds));
        foreach (Guid playerId in playerIds)
            _players.Add(new GroupPlayer(Id, playerId, _players.Count + 1));
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool IsArchived { get; private set; }

    /// <summary>Include explicitly when membership is needed.</summary>
    public IReadOnlyCollection<GroupPlayer> Players => _players;

    public void SetName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = EntityName.Normalize(name);
    }

    public void SetArchived(bool isArchived)
        => IsArchived = isArchived;

    public void SetDefaultOrder(IReadOnlyList<Guid> orderedPlayerIds)
    {
        ArgumentNullException.ThrowIfNull(orderedPlayerIds);

        if (orderedPlayerIds.Count != _players.Count
            || orderedPlayerIds.Distinct().Count() != orderedPlayerIds.Count
            || orderedPlayerIds.Any(id => _players.All(player => player.PlayerId != id)))
        {
            throw new ArgumentException(
                "The order must contain every group player exactly once.",
                nameof(orderedPlayerIds));
        }

        for (int index = 0; index < orderedPlayerIds.Count; index++)
        {
            GroupPlayer player = _players.Single(
                candidate => candidate.PlayerId == orderedPlayerIds[index]);
            player.SetDefaultOrder(index + 1);
        }
    }

    /// <summary>Only an explicitly recorded session order replaces the group's default.</summary>
    public void ApplyStartingOrder(GameSession gameSession)
    {
        ArgumentNullException.ThrowIfNull(gameSession);
        if (gameSession.GroupId != Id)
            throw new ArgumentException("The session must belong to this group.", nameof(gameSession));
        if (gameSession.HasStartingOrder)
            SetDefaultOrder(gameSession.Players.OrderBy(player => player.Order).Select(player => player.PlayerId).ToArray());
    }
}
