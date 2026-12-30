using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Core.GameSessions;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;

public partial class TerraformingMarsScoringPlayerViewModel(GameSessionPlayer sessionPlayer) : GameSessionPlayerViewModel(sessionPlayer) {
    [ObservableProperty]
    public partial string PointsText { get; set; } = string.Empty;

    public int? Points => int.TryParse(PointsText, out int points) ? points : null;

    public int RequirePoints()
        => Points ?? throw new InvalidOperationException("Missing points.");
}
