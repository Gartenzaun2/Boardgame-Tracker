using System.Collections.ObjectModel;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.App.Presentation.GameSessions;

/// <summary>Exposes only the permitted choices in each independent points tie.</summary>
public interface IPlacementSelection {
    ObservableCollection<PlacementGroupViewModel> PlacementGroups { get; }
    void SelectPlacement(Guid playerId, int placement);
}

public sealed record PlacementPlayerViewModel(
    Guid PlayerId, string Name, int Score, int Placement, IReadOnlyList<PlacementOptionViewModel> PlacementOptions, PlayerColor? Color) {
    public string ColorName => Color is PlayerColor color ? PlayerColorPresentation.GetName(color) : string.Empty;
    public bool HasColor => Color is not null;
    public PlayerColorStyle? ColorStyle => Color is PlayerColor color ? PlayerColorPalette.Get(color) : null;
    public string ScoreText => string.Format(AppResources.PointsFormat, Score);
    public bool HasPlacementOptions => PlacementOptions.Count > 0;
}

public sealed record PlacementGroupViewModel(int Placement, IReadOnlyList<PlacementPlayerViewModel> Players) {
    public string Title => string.Format(AppResources.PlaceFormat, Placement);
}

public sealed record PlacementOptionViewModel(Guid PlayerId, int Placement, bool IsSelected) {
    public string Text => Placement.ToString();
    public string Description => string.Format(AppResources.PlaceFormat, Placement);
}
