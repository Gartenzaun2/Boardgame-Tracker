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
        if (gameSessionResult.Session.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed sessions can be corrected.");
        OriginalScoresByPlayerId = gameSessionResult.Session.Players.ToDictionary(participant => participant.PlayerId, participant =>
            participant.ArkNova?.Attractiveness is int attractiveness && participant.ArkNova.Conservation is int conservation
                ? (int?)ArkNovaScoringRules.CalculateNewScore(attractiveness, conservation) : null);
        Data = gameSessionResult;
    }

    internal IReadOnlyDictionary<Guid, int?> OriginalScoresByPlayerId { get; }

    public IOrderedEnumerable<GameSessionPlayer> PlayersByPlacement()
        => Data.Session.Players
            .OrderBy(participant => participant.Placement)
            .ThenBy(participant => participant.Order)
            .ThenBy(participant => participant.Player.Name, StringComparer.CurrentCulture);

    public bool Saved { get; internal set; }

    public ArkNovaGameSessionResultData Data { get; private set; }

    public void RefreshCardCatalog(IReadOnlyList<ArkNovaSpecialCardData> catalog)
        => Data = Data with { CardCatalog = catalog };

    public void SetScore(Guid playerId, int? attractiveness, int? conservation, int? reputation) {
        GameSessionPlayer player = Data.Session.Players.SingleOrDefault(participant => participant.PlayerId == playerId)
            ?? throw new ArgumentException("Unknown player.");
        player.ArkNova!.SetScoreValues(attractiveness, conservation, reputation);
    }

    public void SetCard(Guid playerId, Guid cardId, bool assigned) {
        if (cardId == Guid.Empty || !Data.Session.Players.Any(participant => participant.PlayerId == playerId))
            throw new ArgumentException("Invalid card assignment.");
        bool exists = Data.SpecialCards.Any(assignment => assignment.PlayerId == playerId && assignment.SpecialCardId == cardId);
        if (assigned && !exists && !Data.CardCatalog.Any(card => card.Card.Id == cardId && !card.Card.IsArchived))
            throw new InvalidOperationException("Archived or unknown cards cannot be newly assigned.");
        List<ArkNovaGameSessionSpecialCardAssignment> cards = Data.SpecialCards
            .Where(assignment => assignment.PlayerId != playerId || assignment.SpecialCardId != cardId).ToList();
        if (assigned)
            cards.Add(new(Data.Session.Id, playerId, cardId));
        Data = Data with { SpecialCards = cards };
    }
}
