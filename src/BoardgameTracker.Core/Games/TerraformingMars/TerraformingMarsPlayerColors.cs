using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Games.TerraformingMars;

public static class TerraformingMarsPlayerColors {
    public static GamePlayerColorRules Rules { get; } = new(TerraformingMarsGame.Key,
        [PlayerColor.Green, PlayerColor.Blue, PlayerColor.Yellow, PlayerColor.Red, PlayerColor.Black]);
}
