namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Identifies a plan by its permanent catalog key or canonical user GUID.</summary>
/// <remarks>
/// Record equality and hashing use the normalized text within this type. A default struct
/// bypasses the constructor and has no key. Only nullable IDs can represent missing history.
/// </remarks>
public readonly record struct TerraformingMarsPlanId {
    private readonly string? _value;

    public TerraformingMarsPlanId(string value) {
        _value = TerraformingMarsMaterialRules.NormalizeId(value);
    }

    public TerraformingMarsPlanId(Guid id) {
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
        _value = id.ToString("D");
    }

    public string Value => _value ?? throw new InvalidOperationException("Uninitialized plan ID.");
    public bool IsUserDefined => Guid.TryParse(Value, out _);

    public override string ToString()
        => Value;
}
