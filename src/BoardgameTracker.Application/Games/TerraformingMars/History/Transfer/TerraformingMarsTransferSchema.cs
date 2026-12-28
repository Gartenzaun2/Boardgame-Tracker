using System.Text.Json;
using System.Text.Json.Serialization;
using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Games.TerraformingMars.History.Transfer;

public sealed record TerraformingMarsTransferMaterial(Guid Id, string UserName, bool IsArchived);
public sealed record TerraformingMarsTransferGame(TerraformingMarsTransferMaterial[] Plans, TerraformingMarsTransferMaterial[] Corporations);
public sealed record TerraformingMarsTransferPlayer(Guid PlayerId, PlayerColor? Color, string? CorporationId, int Points);
public sealed record TerraformingMarsTransferSession(string? PlanId, bool? CaptureCorporations, bool? CaptureGenerations, bool? Drafting, long[]? GenerationDurationTicks, TerraformingMarsTransferPlayer[] Players);

/// <summary>Validates history independently of local tracking options and active plans.</summary>
public sealed class TerraformingMarsTransferSchema : IGameTransferSchema {
    private readonly TerraformingMarsCatalog _catalog;

    public TerraformingMarsTransferSchema(TerraformingMarsCatalog catalog) {
        _catalog = catalog;
    }

    public string GameKey => TerraformingMarsGame.Key;
    public int SchemaVersion => 1;

    private static readonly JsonSerializerOptions Options = new(BgtFormat.JsonOptions) {
        NumberHandling = JsonNumberHandling.Strict
    };

    internal static T Read<T>(JsonElement data)
        => data.Deserialize<T>(Options) ?? throw new InvalidDataException("InvalidMaterialData");

    internal static string? Canonical(string? id)
        => Guid.TryParse(id, out Guid key) ? key.ToString() : id;

    public void Validate(BgtGame game, IReadOnlyList<BgtGameSession> gameSessions) {
        if (game.SchemaVersion != SchemaVersion || game.Key != GameKey)
            throw new InvalidDataException("InvalidGameSchema");
        TerraformingMarsTransferGame content = Read<TerraformingMarsTransferGame>(game.Data);
        HashSet<string> plans = ValidateMaterials(content.Plans, TerraformingMarsMaterialKind.Plan);
        HashSet<string> corporations = ValidateMaterials(content.Corporations, TerraformingMarsMaterialKind.Corporation);

        foreach (BgtGameSession session in gameSessions) {
            TerraformingMarsTransferSession data = Read<TerraformingMarsTransferSession>(session.Data);
            BgtFormat.CheckCollection(data.Players);
            BgtFormat.CheckIds(data.Players.Select(player => player.PlayerId));
            if (data.Players.Length is < TerraformingMarsGame.MinPlayers or > TerraformingMarsGame.MaxPlayers || session.Players.Length != data.Players.Length
                || !data.Players.Select(player => player.PlayerId).ToHashSet().SetEquals(session.Players.Select(player => player.PlayerId)))
                throw new InvalidDataException("InvalidParticipants");

            if (Canonical(data.PlanId) is string planId && !plans.Contains(planId))
                throw new InvalidDataException("UnknownPlan");

            string?[] selections = [.. data.Players.Select(player => Canonical(player.CorporationId))];
            if (selections.OfType<string>().Any(id => !corporations.Contains(id)))
                throw new InvalidDataException("UnknownCorporation");
            _catalog.ValidateSelection(data.CaptureCorporations, selections);
            TerraformingMarsPlayerColors.Rules.Validate(data.Players.Select(player => player.Color));
            GameSession.ValidateStartingOrder(session.Players.Select(player => player.Order).ToArray());
            ValidateDurations(session, data);
            PlacementRules.ValidateResolution(data.Players.ToDictionary(player => player.PlayerId, player => player.Points),
                session.Players.ToDictionary(player => player.PlayerId, player => player.Placement ?? throw new InvalidDataException("MissingPlacement")));
        }
    }

    private HashSet<string> ValidateMaterials(TerraformingMarsTransferMaterial[] entries, TerraformingMarsMaterialKind kind) {
        BgtFormat.CheckCollection(entries);
        BgtFormat.CheckIds(entries.Select(entry => entry.Id));
        HashSet<string> ids = _catalog.Keys.Where(key => key.Kind == kind).Select(key => key.Id).ToHashSet();
        foreach (TerraformingMarsTransferMaterial entry in entries) {
            if (string.IsNullOrWhiteSpace(entry.UserName) || entry.UserName.Trim().Length > TerraformingMarsMaterial.MaxNameLength)
                throw new InvalidDataException("InvalidUserName");
            ids.Add(entry.Id.ToString());
        }
        return ids;
    }

    private static void ValidateDurations(BgtGameSession session, TerraformingMarsTransferSession data) {
        if (data.CaptureGenerations != true) {
            if (data.Drafting != data.CaptureGenerations || data.GenerationDurationTicks != null)
                throw new InvalidDataException("UnexpectedGenerations");
            return;
        }

        if (data.Drafting == null || session.Players.Any(player => player.Order == null)
            || session.AdministrationDurationTicks is not long administration || data.GenerationDurationTicks is not { Length: > 0 } durations)
            throw new InvalidDataException("IncompleteGenerations");

        long remaining = (session.EndedAt - session.StartedAt).Ticks - session.PausedDurationTicks - administration;
        foreach (long duration in durations) {
            if (duration < 0 || duration > remaining)
                throw new InvalidDataException("InvalidGenerationDuration");
            remaining -= duration;
        }
        if (remaining != 0)
            throw new InvalidDataException("InvalidGenerationTotal");
    }
}
