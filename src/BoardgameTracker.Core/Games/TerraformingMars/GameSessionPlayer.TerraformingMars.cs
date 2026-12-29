using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.Core.GameSessions;

public sealed partial class GameSessionPlayer {
    /// <summary>Explicitly included for Terraforming Mars scoring and display. Other games have no such row.</summary>
    public TerraformingMarsGameSessionPlayer? TerraformingMars { get; private set; }

    /// <summary>Captures the starting corporation, or a known omission when tracking is disabled.</summary>
    public void CaptureTerraformingMarsCorporation(TerraformingMarsCorporation? corporation) {
        if (TerraformingMars != null)
            throw new InvalidOperationException("The starting corporation has already been recorded.");
        TerraformingMars = new(this, corporation);
    }
}
