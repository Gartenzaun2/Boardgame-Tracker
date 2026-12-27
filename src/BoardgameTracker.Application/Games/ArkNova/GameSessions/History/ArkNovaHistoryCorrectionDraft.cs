using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;
namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.History;

// A view-owned, non-persistent edit buffer. No status transition or partial writes.
public sealed class ArkNovaHistoryCorrectionDraft
{
    public ArkNovaHistoryCorrectionDraft(ArkNovaGameSessionResultData gameSessionResult)
    {
        if (gameSessionResult.Session.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed sessions can be corrected.");
        OriginalScores = gameSessionResult.Session.Players.ToDictionary(p => p.PlayerId, p =>
            p.ArkNova?.Attractiveness is int a && p.ArkNova.Conservation is int c
                ? (int?)ArkNovaScoringRules.CalculateNewScore(a, c) : null);
        Data = gameSessionResult;
    }
    internal IReadOnlyDictionary<Guid, int?> OriginalScores { get; }

    public IOrderedEnumerable<GameSessionPlayer> PlayersByPlacement()
        => Data.Session.Players.OrderBy(p => p.Placement).ThenBy(p => p.Order).ThenBy(p => p.Player.Name, StringComparer.CurrentCulture);
    public bool Saved { get; internal set; }
    public ArkNovaGameSessionResultData Data { get; private set; }
    public void RefreshCardCatalog(IReadOnlyList<ArkNovaSpecialCardData> catalog)
        => Data = Data with { CardCatalog = catalog };

    public void SetScore(Guid playerId, int? attractiveness, int? conservation, int? reputation)
    {
        GameSessionPlayer player = Data.Session.Players.SingleOrDefault(p => p.PlayerId == playerId)
            ?? throw new ArgumentException("Unknown player.");
        player.ArkNova!.SetScoreValues(attractiveness, conservation, reputation);
    }
    public void SetCard(Guid playerId, Guid cardId, bool assigned)
    {
        if (cardId == Guid.Empty || !Data.Session.Players.Any(p => p.PlayerId == playerId))
            throw new ArgumentException("Invalid card assignment.");
        bool exists = Data.SpecialCards.Any(c => c.PlayerId == playerId && c.SpecialCardId == cardId);
        if (assigned && !exists && !Data.CardCatalog.Any(c => c.Card.Id == cardId && !c.Card.IsArchived))
            throw new InvalidOperationException("Archived or unknown cards cannot be newly assigned.");
        List<ArkNovaGameSessionSpecialCardAssignment> cards = Data.SpecialCards
            .Where(c => c.PlayerId != playerId || c.SpecialCardId != cardId).ToList();
        if (assigned)
            cards.Add(new(Data.Session.Id, playerId, cardId));
        Data = Data with { SpecialCards = cards };
    }
}
