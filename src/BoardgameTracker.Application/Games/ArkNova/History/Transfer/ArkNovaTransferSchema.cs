using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.Content;
using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using System.Text.Json;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Games.ArkNova.History.Transfer;

public sealed record ArkNovaTransferReferences(ArkNovaTransferCard[] SpecialCards);
public sealed record ArkNovaTransferCard(Guid Id, string? UserName, ArkNovaCardSymbol? Symbol1, ArkNovaCardSymbol? Symbol2, ArkNovaCardSymbol? Symbol3, bool IsArchived);
public sealed record ArkNovaTransferGameSession(ArkNovaTransferPlayer[] Players);
public sealed record ArkNovaTransferPlayer(Guid PlayerId, PlayerColor Color,
    int SelectedZooPlanNumber, int Attractiveness, int Conservation, int? Reputation, Guid[] SpecialCardIds);

/// <summary>Checks Ark Nova history and converts older zoo plan selections to the current session format.</summary>
public sealed class ArkNovaTransferSchema : IGameTransferSchema {
    public string GameKey => ArkNovaGame.Key;
    public int SchemaVersion => 3;
    public bool SupportsVersion(int version)
        => version is 2 or 3;

    public JsonElement NormalizeGameSessionData(int version, JsonElement data)
        => JsonSerializer.SerializeToElement(ReadGameSession(version, data), BgtFormat.JsonOptions);

    /// <summary>Reads the selected plans. Version 2 also records the offers, so check their uniqueness and each choice before discarding the unused options.</summary>
    public static ArkNovaTransferGameSession ReadGameSession(int version, JsonElement data) {
        if (version == 3) {
            ArkNovaTransferGameSession session = Read<ArkNovaTransferGameSession>(data);
            BgtFormat.CheckCollection(session.Players);
            return session;
        }
        if (version != 2)
            throw new InvalidDataException("UpdateRequired");

        LegacyGameSession legacy = Read<LegacyGameSession>(data);
        BgtFormat.CheckCollection(legacy.Players);
        List<int> offered = [];
        foreach (LegacyPlayer player in legacy.Players) {
            if (player.ZooPlanOption1Number is < 1 or > 14
                || player.ZooPlanOption2Number is < 1 or > 14
                || player.ZooPlanOption1Number == player.ZooPlanOption2Number
                || (player.SelectedZooPlanNumber != player.ZooPlanOption1Number
                    && player.SelectedZooPlanNumber != player.ZooPlanOption2Number))
                throw new InvalidDataException("InvalidZooPlans");
            offered.Add(player.ZooPlanOption1Number);
            offered.Add(player.ZooPlanOption2Number);
        }
        if (offered.Distinct().Count() != offered.Count)
            throw new InvalidDataException("InvalidZooPlans");

        return new(legacy.Players.Select(player => new ArkNovaTransferPlayer(
            player.PlayerId, player.Color, player.SelectedZooPlanNumber, player.Attractiveness,
            player.Conservation, player.Reputation, player.SpecialCardIds)).ToArray());
    }

    private sealed record LegacyGameSession(LegacyPlayer[] Players);
    private sealed record LegacyPlayer(Guid PlayerId, PlayerColor Color,
        int ZooPlanOption1Number, int ZooPlanOption2Number, int SelectedZooPlanNumber,
        int Attractiveness, int Conservation, int? Reputation, Guid[] SpecialCardIds);
    public static T Read<T>(JsonElement data)
        => data.Deserialize<T>(BgtFormat.JsonOptions) ?? throw new InvalidDataException("InvalidGameData");

    public void Validate(BgtGame game, IReadOnlyList<BgtGameSession> gameSessions) {
        ArkNovaTransferReferences references = Read<ArkNovaTransferReferences>(game.Data);
        BgtFormat.CheckCollection(references.SpecialCards);
        BgtFormat.CheckIds(references.SpecialCards.Select(card => card.Id));
        HashSet<Guid> builtInIds = ArkNovaSpecialCardDefaults.Create().Select(card => card.Id).ToHashSet();
        foreach (ArkNovaTransferCard card in references.SpecialCards) {
            _ = new ArkNovaSpecialCard(card.Id, card.Symbol1, card.Symbol2, card.Symbol3);
            if (card.UserName != null)
                _ = new ArkNovaUserContent(ArkNovaUserContent.SpecialCard, card.Id.ToString(), card.UserName);
            else if (!builtInIds.Contains(card.Id))
                throw new InvalidDataException("MissingUserCardName");
        }
        HashSet<Guid> cards = references.SpecialCards.Select(card => card.Id).ToHashSet();
        foreach (BgtGameSession gameSession in gameSessions) {
            ArkNovaTransferGameSession data = ReadGameSession(game.SchemaVersion, gameSession.Data);
            BgtFormat.CheckIds(data.Players.Select(player => player.PlayerId));
            if (data.Players.Length > 4 || !data.Players.Select(player => player.PlayerId).ToHashSet().SetEquals(gameSession.Players.Select(player => player.PlayerId))
                || data.Players.Select(player => player.Color).Distinct().Count() != data.Players.Length)
                throw new InvalidDataException("InvalidArkNovaPlayers");
            foreach (ArkNovaTransferPlayer player in data.Players) {
                if (!ArkNovaPlayerColors.Rules.Allows(player.Color))
                    throw new ArgumentOutOfRangeException(nameof(player.Color));
                ArkNovaGameSessionPlayer anSessionPlayer = new(gameSession.Id, player.PlayerId,
                    player.SelectedZooPlanNumber);
                anSessionPlayer.SetScoreValues(player.Attractiveness, player.Conservation, player.Reputation);
                BgtFormat.CheckIds(player.SpecialCardIds);
                if (player.SpecialCardIds.Any(id => !cards.Contains(id)))
                    throw new InvalidDataException("MissingSpecialCard");
            }
            PlacementRules.ValidateResolution(data.Players.ToDictionary(player => player.PlayerId,
                player => ArkNovaScoringRules.CalculateNewScore(player.Attractiveness, player.Conservation)),
                gameSession.Players.ToDictionary(player => player.PlayerId, player => player.Placement ?? throw new InvalidDataException("MissingArkNovaPlacement")));
        }
    }
}
