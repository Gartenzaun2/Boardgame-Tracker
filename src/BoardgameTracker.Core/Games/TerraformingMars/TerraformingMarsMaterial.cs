namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Stable reference key. Only user material stores an editable name.</summary>
public sealed class TerraformingMarsMaterial : Entity<(TerraformingMarsMaterialKind Kind, string Id)> {
    public const int MaxNameLength = 120;

    protected override (TerraformingMarsMaterialKind Kind, string Id)? Identity => Id == null ? null : (Kind, Id);

    private TerraformingMarsMaterial() { }

    public TerraformingMarsMaterial(TerraformingMarsMaterialKind kind, string id) {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (Guid.TryParse(id, out _))
            throw new ArgumentException("GUIDs are reserved for user content.", nameof(id));
        Kind = kind;
        Id = id;
    }

    public TerraformingMarsMaterial(TerraformingMarsMaterialKind kind, Guid id, string name, bool archived = false) {
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
        Kind = kind;
        Id = id.ToString();
        Edit(name, archived);
    }

    public TerraformingMarsMaterialKind Kind { get; private set; }
    public string Id { get; private set; } = null!;
    public string? UserName { get; private set; }
    public bool IsArchived { get; private set; }

    public void Edit(string name, bool archived) {
        if (!Guid.TryParse(Id, out _))
            throw new InvalidOperationException("Built-in material cannot be edited.");
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (name.Trim().Length > MaxNameLength)
            throw new ArgumentOutOfRangeException(nameof(name));
        UserName = name.Trim();
        IsArchived = archived;
    }
}

public enum TerraformingMarsMaterialKind { Plan, Corporation }
