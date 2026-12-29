namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Defines the shared storage syntax of plan and corporation keys and editable names.</summary>
public static class TerraformingMarsMaterialRules {
    public const int MaxNameLength = 120;

    internal static string NormalizeId(string value) {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (Guid.TryParse(value, out Guid id)) {
            ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
            return id.ToString("D");
        }

        // Catalog membership is checked by the module that owns the embedded translations.
        if (!IsCatalogKey(value))
            throw new ArgumentException("Expected a catalog key or a non-empty GUID.", nameof(value));
        return value;
    }

    public static bool IsCatalogKey(string value)
        => !Guid.TryParse(value, out _) && value.Split('-').All(part => part.Length > 0
            && part.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character)));

    public static bool IsValidName(string? name)
        => name?.Trim().Length is > 0 and <= MaxNameLength;

    internal static string NormalizeName(string name) {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        string trimmed = name.Trim();
        if (!IsValidName(trimmed))
            throw new ArgumentOutOfRangeException(nameof(name));
        return trimmed;
    }
}
