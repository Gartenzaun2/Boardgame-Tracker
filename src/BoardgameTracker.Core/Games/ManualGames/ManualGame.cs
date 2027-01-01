using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Games.ManualGames;

public enum ManualResultMode { None, Cooperative, Winner, Placements }
public enum ManualPointsMode { None, PerPlayer, Shared }
public enum ManualPointsResultMode { Manual, Highest, Lowest }

public sealed record ManualGameOptions(
    ManualResultMode ResultMode = ManualResultMode.Placements,
    ManualPointsMode PointsMode = ManualPointsMode.PerPlayer,
    bool AllowNegativePoints = true, bool AllowTies = true,
    ManualPointsResultMode PointsResultMode = ManualPointsResultMode.Highest,
    bool CapturePlayerOrder = false, bool CapturePlayerColors = false,
    IReadOnlyCollection<PlayerColor>? AllowedColors = null) {
    public ManualGameOptions Normalize() {
        if (!Enum.IsDefined(ResultMode) || !Enum.IsDefined(PointsMode) || !Enum.IsDefined(PointsResultMode))
            throw new ArgumentException("Unknown scoring mode.");
        if (PointsMode == ManualPointsMode.Shared && ResultMode != ManualResultMode.Cooperative)
            throw new ArgumentException("Shared points require a cooperative result.");
        bool competitive = ResultMode is ManualResultMode.Winner or ManualResultMode.Placements;
        return this with {
            AllowNegativePoints = PointsMode != ManualPointsMode.None && AllowNegativePoints,
            AllowTies = competitive && AllowTies,
            PointsResultMode = competitive && PointsMode == ManualPointsMode.PerPlayer ? PointsResultMode : ManualPointsResultMode.Manual
        };
    }
}

/// <summary>One manual game's capture configuration; shared metadata remains on Game.</summary>
public sealed class ManualGame : Entity<Guid> {
    protected override Guid? Identity
        => GameId != Guid.Empty ? GameId : null;

    private ManualGame() { }

    public ManualGame(Game game, ManualGameOptions options) {
        ArgumentNullException.ThrowIfNull(game);
        if (!MatchesKey(game.Key))
            throw new ArgumentException("A manual game must use the reserved key namespace.", nameof(game));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(game.MaxPlayers, 12);
        Game = game;
        GameId = game.Id;
        SetConfiguration(options);
    }

    public static string CreateKey()
        => "manual:" + Guid.NewGuid().ToString("D");

    public static bool MatchesKey(string key)
        => key.StartsWith("manual:", StringComparison.Ordinal)
        && Guid.TryParseExact(key[7..], "D", out Guid id) && id != Guid.Empty;

    /// <summary>Loaded by default.</summary>
    public Game Game { get; private set; } = null!;

    public Guid GameId { get; private set; }

    public ManualResultMode ResultMode { get; private set; }

    public ManualPointsMode PointsMode { get; private set; }

    public bool AllowNegativePoints { get; private set; }

    public bool AllowTies { get; private set; }

    public ManualPointsResultMode PointsResultMode { get; private set; }

    public bool CapturePlayerOrder { get; private set; }

    public bool CapturePlayerColors { get; private set; }

    // Bit zero represents Blue (enum value 1). The stored mask is independent of capture enablement.
    public int AllowedColorMask { get; private set; }

    public IReadOnlyList<PlayerColor> AllowedColors
        => Enum.GetValues<PlayerColor>().Where(color => (AllowedColorMask & ColorBit(color)) != 0).ToArray();

    private static int ColorBit(PlayerColor color)
        => 1 << ((int)color - 1);

    public ScoringRulesSnapshot CaptureScoringRules()
        => new(ResultMode, PointsMode, AllowNegativePoints, AllowTies, PointsResultMode);

    public void SetConfiguration(ManualGameOptions options) {
        ArgumentNullException.ThrowIfNull(options);
        ManualGameOptions normalized = options.Normalize();
        IReadOnlyCollection<PlayerColor> colors = normalized.AllowedColors ?? Enum.GetValues<PlayerColor>();
        if (colors.Any(color => !Enum.IsDefined(color)) || colors.Distinct().Count() < Game.MaxPlayers)
            throw new ArgumentException("Select enough distinct catalog colors for the maximum player count.", nameof(options));

        AllowedColorMask = colors.Aggregate(0, (mask, color) => mask | ColorBit(color));
        ResultMode = normalized.ResultMode;
        PointsMode = normalized.PointsMode;
        AllowNegativePoints = normalized.AllowNegativePoints;
        AllowTies = normalized.AllowTies;
        PointsResultMode = normalized.PointsResultMode;
        CapturePlayerOrder = normalized.CapturePlayerOrder;
        CapturePlayerColors = normalized.CapturePlayerColors;
    }

    public void UpdateMetadata(string name, string badgeText, int minPlayers, int maxPlayers) {
        if (maxPlayers != Game.MaxPlayers)
            throw new InvalidOperationException("The maximum player count cannot change after creation.");
        Game.SetMetadata(name, badgeText, minPlayers, maxPlayers);
    }
}
