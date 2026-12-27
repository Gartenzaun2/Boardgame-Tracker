using BoardgameTracker.Core.Names;

namespace BoardgameTracker.Core.Players;

/// <summary>
/// Aggregate root for a reusable player or guest referenced by groups and game sessions.
/// </summary>
public sealed class Player : Entity<Guid> {
    protected override Guid? Identity
        => Id != Guid.Empty ? Id : null;

    private Player() { }

    public Player(string name, bool isGuest = false, Guid? id = null, DateTimeOffset? createdAt = null) {
        Id = id ?? Guid.CreateVersion7();
        ArgumentOutOfRangeException.ThrowIfEqual(Id, Guid.Empty);
        Name = name;
        IsGuest = isGuest;
        IsArchived = false;
        CreatedAt = createdAt ?? DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }

    public string Name {
        get;
        set => field = EntityName.Normalize(value);
    } = string.Empty;

    public bool IsGuest { get; set; }

    public bool IsArchived { get; set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
