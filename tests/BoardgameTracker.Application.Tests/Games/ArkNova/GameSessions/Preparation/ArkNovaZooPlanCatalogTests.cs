using BoardgameTracker.Application.Games.ArkNova.GameSessions.Preparation;

namespace BoardgameTracker.Application.Tests.Games.ArkNova.GameSessions.Preparation;

public sealed class ArkNovaZooPlanCatalogTests {
    [Fact(DisplayName = "Catalog contains seventeen unique plans")]
    public void CatalogContainsSeventeenUniquePlans() {
        Assert.Equal(17, ArkNovaZooPlanCatalog.All.Count);
        Assert.Equal(17, ArkNovaZooPlanCatalog.All.Select(plan => plan.Number).Distinct().Count());
    }

    [Fact(DisplayName = "Catalog uses expected plan numbers")]
    public void CatalogUsesExpectedPlanNumbers() {
        Assert.Equal(Enumerable.Range(1, 17), ArkNovaZooPlanCatalog.All.Select(plan => plan.Number));
    }

    [Fact(DisplayName = "Draw pool contains only regular plans")]
    public void DrawPoolContainsOnlyRegularPlans() {
        Assert.Equal(Enumerable.Range(1, 14), ArkNovaZooPlanCatalog.DrawPool.Select(plan => plan.Number));
    }
}
