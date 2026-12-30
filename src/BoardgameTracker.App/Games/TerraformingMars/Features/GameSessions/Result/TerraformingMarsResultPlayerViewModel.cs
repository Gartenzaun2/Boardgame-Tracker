using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;

public sealed class TerraformingMarsResultPlayerViewModel(GameSessionPlayer sessionPlayer) : GameSessionPlayerViewModel(sessionPlayer) {
    public int? Points => SessionPlayer.Points;
    public int? Placement => SessionPlayer.Placement;
    public TerraformingMarsCorporationChoice? Corporation { get; init; }
    public bool HasCorporation => Corporation != null;
    public string PointsText => string.Format(AppResources.PointsFormat, Points);
    public string PlacementText => $"{Placement}.";
}
