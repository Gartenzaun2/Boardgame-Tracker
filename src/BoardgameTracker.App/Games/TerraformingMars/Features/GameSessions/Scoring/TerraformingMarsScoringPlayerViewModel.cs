using CommunityToolkit.Mvvm.ComponentModel;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;

public partial class TerraformingMarsScoringPlayerViewModel(Guid playerId, string name) : TerraformingMarsParticipantViewModel(playerId, name) {
    [ObservableProperty]
    public partial string PointsText { get; set; } = string.Empty;

    public int? Points => int.TryParse(PointsText, out int points) ? points : null;
}
