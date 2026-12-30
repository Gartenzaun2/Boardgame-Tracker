using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.History;

// A view-owned, non-persistent edit buffer. No status transition or partial writes.
public sealed class ArkNovaHistoryCorrectionDraft {
    public ArkNovaHistoryCorrectionDraft(ArkNovaGameSessionResultData gameSessionResult) {
        if (gameSessionResult.GameSession.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed sessions can be corrected.");
        OriginalScoresByPlayerId = gameSessionResult.Players.ToDictionary(anSessionPlayer => anSessionPlayer.PlayerId, anSessionPlayer =>
            anSessionPlayer.Attractiveness is int attractiveness && anSessionPlayer.Conservation is int conservation
                ? (int?)ArkNovaScoringRules.CalculateNewScore(attractiveness, conservation) : null);
        Data = gameSessionResult;
    }

    internal IReadOnlyDictionary<Guid, int?> OriginalScoresByPlayerId { get; }

    public IOrderedEnumerable<ArkNovaGameSessionPlayer> PlayersByPlacement()
        => Data.Players
            .OrderBy(anSessionPlayer => anSessionPlayer.SessionPlayer.Placement)
            .ThenBy(anSessionPlayer => anSessionPlayer.SessionPlayer.Order)
            .ThenBy(anSessionPlayer => anSessionPlayer.SessionPlayer.Player.Name, StringComparer.CurrentCulture);

    public bool Saved { get; internal set; }

    public ArkNovaGameSessionResultData Data { get; private set; }

    public void RefreshCardCatalog(IReadOnlyList<ArkNovaSpecialCardData> catalog)
        => Data = Data with { CardCatalog = catalog };

    public void SetScore(Guid playerId, int? attractiveness, int? conservation, int? reputation) {
        ArkNovaGameSessionPlayer anSessionPlayer = Data.Players.SingleOrDefault(anSessionPlayer => anSessionPlayer.PlayerId == playerId)
            ?? throw new ArgumentException("Unknown player.");
        anSessionPlayer.SetScoreValues(attractiveness, conservation, reputation);
    }

    public void SetCard(Guid playerId, Guid cardId, bool assigned) {
        if (cardId == Guid.Empty || !Data.Players.Any(anSessionPlayer => anSessionPlayer.PlayerId == playerId))
            throw new ArgumentException("Invalid card assignment.");
        bool exists = Data.SpecialCards.Any(assignment => assignment.PlayerId == playerId && assignment.SpecialCardId == cardId);
        if (assigned && !exists && !Data.CardCatalog.Any(card => card.Card.Id == cardId && !card.Card.IsArchived))
            throw new InvalidOperationException("Archived or unknown cards cannot be newly assigned.");
        List<ArkNovaGameSessionSpecialCardAssignment> cards = Data.SpecialCards
            .Where(assignment => assignment.PlayerId != playerId || assignment.SpecialCardId != cardId).ToList();
        if (assigned)
            cards.Add(new(Data.GameSession.Id, playerId, cardId));
        Data = Data with { SpecialCards = cards };
    }
}
