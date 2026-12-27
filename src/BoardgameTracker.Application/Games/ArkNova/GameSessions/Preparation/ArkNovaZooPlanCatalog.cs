using BoardgameTracker.Core.Games.ArkNova;

namespace BoardgameTracker.Application.Games.ArkNova.GameSessions.Preparation;

/// <summary>
/// Provides the fixed Ark Nova zoo-plan identities in manual selection order.
/// Names and sketch resources are presentation concerns and are intentionally not
/// part of this Application catalog.
/// </summary>
public static class ArkNovaZooPlanCatalog {
    public static IReadOnlyList<ArkNovaZooPlan> All { get; } =
    [
        .. Enumerable.Range(1, 17).Select(number => new ArkNovaZooPlan(number))
    ];

    public static IReadOnlyList<ArkNovaZooPlan> DrawPool { get; } =
        [.. All.Where(plan => plan.Number <= 14)];
}
