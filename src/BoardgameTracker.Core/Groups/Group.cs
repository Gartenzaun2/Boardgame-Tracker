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

    public Group(
        string name,
        IReadOnlyList<Guid> playerIds, Guid? id = null)
    {
        ArgumentNullException.ThrowIfNull(playerIds);

        Id = id ?? Guid.CreateVersion7();
        ArgumentOutOfRangeException.ThrowIfEqual(Id, Guid.Empty);
        SetName(name);
        SetInitialPlayers(playerIds);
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

    private void SetInitialPlayers(IReadOnlyList<Guid> playerIds)
    {
        if (playerIds.Count == 0)
        {
            throw new ArgumentException(
                "A group must contain at least one player.",
                nameof(playerIds));
        }

        if (playerIds.Any(id => id == Guid.Empty))
        {
            throw new ArgumentException(
                "A group player must reference a valid player.",
                nameof(playerIds));
        }

        if (playerIds.Distinct().Count() != playerIds.Count)
        {
            throw new ArgumentException(
                "A player can only belong to a group once.",
                nameof(playerIds));
        }

        for (int index = 0; index < playerIds.Count; index++)
        {
            _players.Add(new GroupPlayer(Id, playerIds[index], index + 1));
        }
    }
}
