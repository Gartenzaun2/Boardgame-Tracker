using System.Text.Json;
using BoardgameTracker.Application.Settings;
using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.Application.Games.TerraformingMars.Content;

/// <summary>Owns the fixed material keys and the exceptions to corporation uniqueness.</summary>
public sealed class TerraformingMarsCatalog : GameContentCatalog {
    private readonly HashSet<string> _repeatable = [];
    private readonly HashSet<(TerraformingMarsMaterialKind Kind, string Id)> _keys = [];
    public IEnumerable<(TerraformingMarsMaterialKind Kind, string Id)> Keys => _keys;

    public static TerraformingMarsCatalog LoadBuiltIn() {
        using Stream stream = typeof(TerraformingMarsCatalog).Assembly.GetManifestResourceStream(
            "BoardgameTracker.Application.Games.TerraformingMars.Content.content.json") ?? throw new InvalidDataException();
        using JsonDocument document = JsonDocument.Parse(stream);
        return new(document);
    }

    private TerraformingMarsCatalog(JsonDocument document) : base(TerraformingMarsGame.Key, document) {
        Read(document.RootElement.GetProperty("plans"), TerraformingMarsMaterialKind.Plan);
        Read(document.RootElement.GetProperty("corporations"), TerraformingMarsMaterialKind.Corporation);
    }

    private void Read(JsonElement entries, TerraformingMarsMaterialKind kind) {
        ReadNames(entries, kind.ToString());
        foreach (JsonProperty entry in entries.EnumerateObject()) {
            _keys.Add((kind, entry.Name));
            if (kind == TerraformingMarsMaterialKind.Corporation && entry.Value.TryGetProperty("repeatable", out JsonElement flag) && flag.GetBoolean())
                _repeatable.Add(entry.Name);
        }
    }

    public bool CanRepeat(string id)
        => _repeatable.Contains(id);

    public void ValidateSelection(bool? capture, IEnumerable<string?> selections) {
        HashSet<string> assigned = [];
        foreach (string? id in selections) {
            if (capture.HasValue && capture.Value != (id != null))
                throw new InvalidDataException("InvalidCorporationCapture");
            if (id == null || CanRepeat(id))
                continue;

            if (!assigned.Add(id))
                throw new InvalidDataException("DuplicateCorporation");
        }
    }
}
