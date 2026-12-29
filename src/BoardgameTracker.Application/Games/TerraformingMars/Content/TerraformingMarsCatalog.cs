using System.Text.Json;
using BoardgameTracker.Application.Settings;
using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.Application.Games.TerraformingMars.Content;

/// <summary>Owns the fixed material keys and the exceptions to corporation uniqueness.</summary>
public sealed class TerraformingMarsCatalog : GameContentCatalog {
    private readonly HashSet<TerraformingMarsCorporationId> _repeatable = [];

    public IReadOnlySet<TerraformingMarsPlanId> PlanIds { get; }
    public IReadOnlySet<TerraformingMarsCorporationId> CorporationIds { get; }

    public static TerraformingMarsCatalog LoadBuiltIn() {
        using Stream stream = typeof(TerraformingMarsCatalog).Assembly.GetManifestResourceStream(
            "BoardgameTracker.Application.Games.TerraformingMars.Content.content.json") ?? throw new InvalidDataException();
        using JsonDocument document = JsonDocument.Parse(stream);
        return new(document);
    }

    private TerraformingMarsCatalog(JsonDocument document) : base(TerraformingMarsGame.Key, document) {
        JsonElement plans = document.RootElement.GetProperty("plans");
        JsonElement corporations = document.RootElement.GetProperty("corporations");
        ReadNames(plans, "Plan");
        ReadNames(corporations, "Corporation");
        PlanIds = plans.EnumerateObject().Select(entry => new TerraformingMarsPlanId(entry.Name)).ToHashSet();
        CorporationIds = corporations.EnumerateObject().Select(entry => new TerraformingMarsCorporationId(entry.Name)).ToHashSet();
        if (PlanIds.Any(id => id.IsUserDefined) || CorporationIds.Any(id => id.IsUserDefined))
            throw new InvalidDataException("GUIDs are reserved for user content.");

        foreach (JsonProperty entry in corporations.EnumerateObject()) {
            if (entry.Value.TryGetProperty("repeatable", out JsonElement flag) && flag.GetBoolean())
                _repeatable.Add(new(entry.Name));
        }
    }

    public bool CanRepeat(TerraformingMarsCorporationId id)
        => _repeatable.Contains(id);

    public void ValidateSelection(bool? capture, IEnumerable<TerraformingMarsCorporationId?> selections) {
        HashSet<TerraformingMarsCorporationId> assigned = [];
        foreach (TerraformingMarsCorporationId? selection in selections) {
            if (capture.HasValue && capture.Value != selection.HasValue)
                throw new InvalidDataException("InvalidCorporationCapture");
            if (selection is not TerraformingMarsCorporationId id || CanRepeat(id))
                continue;

            if (!assigned.Add(id))
                throw new InvalidDataException("DuplicateCorporation");
        }
    }
}
