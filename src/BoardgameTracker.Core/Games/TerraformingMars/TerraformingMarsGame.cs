namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>
/// Identifies the Terraforming Mars game across application and persistence slices.
/// The stable key is persisted and must not depend on the current UI language.
/// </summary>
public static class TerraformingMarsGame {
    public const string Key = "terraforming-mars";
    public const string Name = "Terraforming Mars";
    public const string BadgeText = "TFM";
    public const int MinPlayers = 2;
    public const int MaxPlayers = 5;
}
