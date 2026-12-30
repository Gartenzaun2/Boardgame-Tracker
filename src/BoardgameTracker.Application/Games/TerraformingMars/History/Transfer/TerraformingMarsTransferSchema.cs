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

    // Schema 1 uses nullable strings. Normalize alternate GUID spellings before validating
    // membership or duplicates, and keep the two catalogs distinct even for identical GUIDs.
    internal static TerraformingMarsPlanId? ReadPlanId(string? value) {
        try {
            return value == null ? null : new TerraformingMarsPlanId(value);
        } catch (ArgumentException exception) {
            throw new InvalidDataException("UnknownPlan", exception);
        }
    }

    internal static TerraformingMarsCorporationId? ReadCorporationId(string? value) {
        try {
            return value == null ? null : new TerraformingMarsCorporationId(value);
        } catch (ArgumentException exception) {
            throw new InvalidDataException("UnknownCorporation", exception);
        }
    }

    public void Validate(BgtGame game, IReadOnlyList<BgtGameSession> gameSessions) {
        if (game.SchemaVersion != SchemaVersion || game.Key != GameKey)
            throw new InvalidDataException("InvalidGameSchema");
        TerraformingMarsTransferGame content = Read<TerraformingMarsTransferGame>(game.Data);
        ValidateMaterials(content.Plans);
        ValidateMaterials(content.Corporations);
        HashSet<TerraformingMarsPlanId> plans = [.. _catalog.PlanIds, .. content.Plans.Select(entry => new TerraformingMarsPlanId(entry.Id))];
        HashSet<TerraformingMarsCorporationId> corporations = [.. _catalog.CorporationIds,
            .. content.Corporations.Select(entry => new TerraformingMarsCorporationId(entry.Id))];

        foreach (BgtGameSession gameSession in gameSessions) {
            TerraformingMarsTransferSession data = Read<TerraformingMarsTransferSession>(gameSession.Data);
            BgtFormat.CheckCollection(data.Players);
            BgtFormat.CheckIds(data.Players.Select(player => player.PlayerId));
            if (data.Players.Length is < TerraformingMarsGame.MinPlayers or > TerraformingMarsGame.MaxPlayers || gameSession.Players.Length != data.Players.Length
                || !data.Players.Select(player => player.PlayerId).ToHashSet().SetEquals(gameSession.Players.Select(player => player.PlayerId)))
                throw new InvalidDataException("InvalidParticipants");

            if (ReadPlanId(data.PlanId) is TerraformingMarsPlanId planId && !plans.Contains(planId))
                throw new InvalidDataException("UnknownPlan");

            TerraformingMarsCorporationId?[] selections = [.. data.Players.Select(player => ReadCorporationId(player.CorporationId))];
            if (selections.OfType<TerraformingMarsCorporationId>().Any(id => !corporations.Contains(id)))
                throw new InvalidDataException("UnknownCorporation");
            _catalog.ValidateSelection(data.CaptureCorporations, selections);
            TerraformingMarsPlayerColors.Rules.Validate(data.Players.Select(player => player.Color));
            GameSession.ValidateStartingOrder(gameSession.Players.Select(player => player.Order).ToArray());
            ValidateDurations(gameSession, data);
            PlacementRules.ValidateResolution(data.Players.ToDictionary(player => player.PlayerId, player => player.Points),
                gameSession.Players.ToDictionary(sessionPlayer => sessionPlayer.PlayerId, sessionPlayer => sessionPlayer.Placement ?? throw new InvalidDataException("MissingPlacement")));
        }
    }

    private static void ValidateMaterials(TerraformingMarsTransferMaterial[] entries) {
        BgtFormat.CheckCollection(entries);
        BgtFormat.CheckIds(entries.Select(entry => entry.Id));
        if (entries.Any(entry => !TerraformingMarsMaterialRules.IsValidName(entry.UserName)))
            throw new InvalidDataException("InvalidUserName");
    }

    private static void ValidateDurations(BgtGameSession gameSession, TerraformingMarsTransferSession data) {
        if (data.CaptureGenerations != true) {
            if (data.Drafting != data.CaptureGenerations || data.GenerationDurationTicks != null)
                throw new InvalidDataException("UnexpectedGenerations");
            return;
        }

        if (data.Drafting == null || gameSession.Players.Any(player => player.Order == null)
            || gameSession.AdministrationDurationTicks is not long administration || data.GenerationDurationTicks is not { Length: > 0 } durations)
            throw new InvalidDataException("IncompleteGenerations");

        long remaining = (gameSession.EndedAt - gameSession.StartedAt).Ticks - gameSession.PausedDurationTicks - administration;
        foreach (long duration in durations) {
            if (duration < 0 || duration > remaining)
                throw new InvalidDataException("InvalidGenerationDuration");
            remaining -= duration;
        }
        if (remaining != 0)
            throw new InvalidDataException("InvalidGenerationTotal");
    }
}
