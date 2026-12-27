using BoardgameTracker.Core.Games.ArkNova;

namespace BoardgameTracker.Application.Games.ArkNova.SpecialCards;

public sealed record ArkNovaSpecialCardData(ArkNovaSpecialCard Card, string Name)
{
    public IReadOnlyList<ArkNovaCardSymbol> Symbols => new[] { Card.Symbol1, Card.Symbol2, Card.Symbol3 }.OfType<ArkNovaCardSymbol>().ToArray();
}
