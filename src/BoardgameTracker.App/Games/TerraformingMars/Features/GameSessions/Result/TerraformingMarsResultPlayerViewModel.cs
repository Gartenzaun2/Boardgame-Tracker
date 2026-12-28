using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;

public sealed class TerraformingMarsResultPlayerViewModel(Guid playerId, string name) : TerraformingMarsParticipantViewModel(playerId, name) {
    public int? Points { get; init; }
    public int? Placement { get; init; }
    public string PointsText => string.Format(AppResources.PointsFormat, Points);
    public string PlacementText => $"{Placement}.";
}
