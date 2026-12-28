using System.Collections.ObjectModel;
using System.Windows.Input;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.App.Presentation.GameSessions;

/// <summary>Provides ranked or ungrouped choices for the shared scoring control. Modules own draft persistence.</summary>
public interface IPlacementSelection {
    ObservableCollection<PlacementGroupViewModel> PlacementGroups { get; }
}

/// <summary>A missing score hides the points column. A missing placement is an undecided choice.</summary>
public sealed record PlacementPlayerViewModel(Guid PlayerId, string Name, int? Score, int? Placement, IReadOnlyList<PlacementOptionViewModel> PlacementOptions, PlayerColor? Color) {
    public string ColorName => Color is PlayerColor color ? PlayerColorPresentation.GetName(color) : string.Empty;
    public bool HasColor => Color != null;
    public PlayerColorStyle? ColorStyle => Color is PlayerColor color ? PlayerColorPalette.Get(color) : null;
    // Four chips fit the compact row. Larger groups need the full card width for wrapping.
    public bool HasChoices => PlacementOptions.Count > 0;
    public bool WrapChoices => PlacementOptions.Count > 4;
    public bool HasScore => Score.HasValue;
    public string ScoreText => HasScore ? string.Format(AppResources.PointsFormat, Score) : string.Empty;

    public static PlacementPlayerViewModel CreateForScore(Guid playerId, string name, int score, int placement, PlayerColor? color, IEnumerable<TieBlock> ties, ICommand command) {
        TieBlock? tie = ties.SingleOrDefault(block => block.PlayerIds.Contains(playerId));
        return Create(playerId, name, score, placement, color, tie?.AvailablePlacements ?? [], command);
    }

    public static PlacementPlayerViewModel Create(Guid playerId, string name, int? score, int? placement, PlayerColor? color, IEnumerable<int> ranks, ICommand command, string? winnerLabel = null) {
        PlacementOptionViewModel[] options = ranks
            .Select(rank => new PlacementOptionViewModel(playerId, rank, placement == rank, command, winnerLabel))
            .ToArray();
        return new(playerId, name, score, placement, options, color);
    }
}

/// <summary>A null rank groups unassigned players or a flat selection without a heading.</summary>
public sealed record PlacementGroupViewModel(int? Placement, IReadOnlyList<PlacementPlayerViewModel> Players) {
    public bool HasRank => Placement.HasValue;
    public string Title => HasRank ? string.Format(AppResources.PlaceFormat, Placement) : string.Empty;

    /// <summary>Keep empty targets visible even when all players have moved to another rank.</summary>
    public static void RefreshRanked(ObservableCollection<PlacementGroupViewModel> groups, IEnumerable<PlacementPlayerViewModel> players, IEnumerable<int> ranks) {
        ILookup<int?, PlacementPlayerViewModel> playersByRank = players.ToLookup(player => player.Placement);
        groups.Clear();
        if (playersByRank.Contains(null))
            groups.Add(new(null, playersByRank[null].ToArray()));
        foreach (int rank in ranks)
            groups.Add(new(rank, playersByRank[rank].ToArray()));
    }
}

public sealed record PlacementOptionViewModel(Guid PlayerId, int Placement, bool IsSelected, ICommand Command, string? WinnerLabel) {
    public bool IsWinnerChoice => WinnerLabel != null;
    public string Text => WinnerLabel ?? Placement.ToString();
    public string Description => WinnerLabel ?? string.Format(AppResources.PlaceFormat, Placement);
}
