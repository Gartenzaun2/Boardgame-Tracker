using BoardgameTracker.Core;

namespace BoardgameTracker.Application.Games.ArkNova.Content;

/// <summary>Overrides a translated name for one stable resource identity. Symbols remain on the domain card.</summary>
public sealed class ArkNovaUserContent : Entity<(string ResourceType, string ObjectId)> {
    protected override (string ResourceType, string ObjectId)? Identity
        => ResourceType.Length > 0 && ObjectId.Length > 0 ? (ResourceType, ObjectId) : null;

    public const int MaximumNameLength = 120;
    public const string SpecialCard = "special-card";
    public const string ZooPlan = "zoo-plan";
    private ArkNovaUserContent() { }
    public ArkNovaUserContent(string resourceType, string objectId, string name) {
        if (resourceType == SpecialCard) {
            if (!Guid.TryParseExact(objectId, "D", out Guid id) || id == Guid.Empty || id.ToString() != objectId)
                throw new ArgumentException("Invalid special-card identity.", nameof(objectId));
        } else if (resourceType == ZooPlan) {
            if (!int.TryParse(objectId, out int number) || number is < 1 or > 17 || number.ToString() != objectId)
                throw new ArgumentException("Invalid zoo-plan number.", nameof(objectId));
        } else
            throw new ArgumentException("Unknown Ark Nova resource type.", nameof(resourceType));
        ResourceType = resourceType;
        ObjectId = objectId;
        Name = name;
    }

    public string ResourceType { get; private set; } = string.Empty;

    public string ObjectId { get; private set; } = string.Empty;
    public string Name {
        get;
        set {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            string trimmed = value.Trim();
            if (trimmed.Length > MaximumNameLength)
                throw new ArgumentException("The content name is too long.", "name");
            field = trimmed;
        }
    } = string.Empty;
}
