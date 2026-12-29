namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>A corporation keeps its identity across renames and archival. Official names come from the catalog.</summary>
public sealed class TerraformingMarsCorporation : Entity<TerraformingMarsCorporationId> {
    protected override TerraformingMarsCorporationId? Identity => Id == default ? null : Id;

    private TerraformingMarsCorporation() { }

    public static TerraformingMarsCorporation CreateBuiltIn(TerraformingMarsCorporationId id) {
        if (id == default || id.IsUserDefined)
            throw new ArgumentException("Expected a catalog key.", nameof(id));
        return new() { Id = id };
    }

    /// <summary>Creates user content with a new GUID or preserves the GUID supplied by an import.</summary>
    public static TerraformingMarsCorporation CreateUserDefined(string name, bool archived = false, Guid? id = null) {
        TerraformingMarsCorporation corporation = new() { Id = new(id ?? Guid.CreateVersion7()) };
        corporation.Edit(name, archived);
        return corporation;
    }

    public TerraformingMarsCorporationId Id { get; private set; }
    public string? UserName { get; private set; }
    public bool IsArchived { get; private set; }

    public void Edit(string name, bool archived) {
        if (!Id.IsUserDefined)
            throw new InvalidOperationException("Built-in corporations cannot be edited.");
        UserName = TerraformingMarsMaterialRules.NormalizeName(name);
        IsArchived = archived;
    }
}
