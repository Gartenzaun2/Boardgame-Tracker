using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.Core.GameSessions;

public sealed partial class GameSessionPlayer {
    /// <summary>Explicitly included for Terraforming Mars scoring and display. Other games have no such row.</summary>
    public TerraformingMarsGameSessionPlayer? TerraformingMars { get; private set; }
}
