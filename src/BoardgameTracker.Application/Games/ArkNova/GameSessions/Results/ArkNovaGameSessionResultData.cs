using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;

// Live scoring and historical correction share the persisted result structure,
// not the rules governing when that structure may be changed.
public sealed record ArkNovaGameSessionResultData(
    GameSession GameSession,
    IReadOnlyList<ArkNovaGameSessionPlayer> Players,
    IReadOnlyList<ArkNovaGameSessionSpecialCardAssignment> SpecialCards,
    IReadOnlyDictionary<int, string> ZooPlanNamesByNumber,
    IReadOnlyList<ArkNovaSpecialCardData> CardCatalog) {
    public ArkNovaSpecialCardData[] GetSpecialCardsForPlayer(Guid playerId)
        => SpecialCards
            .Where(assignment => assignment.PlayerId == playerId)
            .Select(assignment => CardCatalog.Single(card => card.Card.Id == assignment.SpecialCardId))
            .ToArray();
}
