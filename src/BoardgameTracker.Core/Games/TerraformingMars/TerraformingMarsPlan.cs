namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>A plan keeps its identity across renames and archival. Official names come from the catalog.</summary>
public sealed class TerraformingMarsPlan : Entity<TerraformingMarsPlanId> {
    protected override TerraformingMarsPlanId? Identity => Id == default ? null : Id;

    private TerraformingMarsPlan() { }

    public static TerraformingMarsPlan CreateBuiltIn(TerraformingMarsPlanId id) {
        if (id == default || id.IsUserDefined)
            throw new ArgumentException("Expected a catalog key.", nameof(id));
        return new() { Id = id };
    }

    /// <summary>Creates user content with a new GUID or preserves the GUID supplied by an import.</summary>
    public static TerraformingMarsPlan CreateUserDefined(string name, bool archived = false, Guid? id = null) {
        TerraformingMarsPlan plan = new() { Id = new(id ?? Guid.CreateVersion7()) };
        plan.Edit(name, archived);
        return plan;
    }

    public TerraformingMarsPlanId Id { get; private set; }
    public string? UserName { get; private set; }
    public bool IsArchived { get; private set; }

    public void Edit(string name, bool archived) {
        if (!Id.IsUserDefined)
            throw new InvalidOperationException("Built-in plans cannot be edited.");
        UserName = TerraformingMarsMaterialRules.NormalizeName(name);
        IsArchived = archived;
    }
}
