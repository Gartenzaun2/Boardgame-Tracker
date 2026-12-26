namespace BoardgameTracker.Core.Games.ManualGames;

public enum ManualResultMode { None, Cooperative, Winner, Placements }
public enum ManualPointsMode { None, PerPlayer, Shared }
public enum ManualPointsResultMode { Manual, Highest, Lowest }

public sealed record ManualGameOptions(
    ManualResultMode ResultMode = ManualResultMode.Placements,
    ManualPointsMode PointsMode = ManualPointsMode.PerPlayer,
    bool AllowNegativePoints = true, bool AllowTies = true,
    ManualPointsResultMode PointsResultMode = ManualPointsResultMode.Highest,
    bool CapturePlayerOrder = false, bool CapturePlayerColors = false) {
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

    public void SetConfiguration(ManualGameOptions options) {
        ArgumentNullException.ThrowIfNull(options);
        ManualGameOptions normalized = options.Normalize();
        ResultMode = normalized.ResultMode;
        PointsMode = normalized.PointsMode;
        AllowNegativePoints = normalized.AllowNegativePoints;
        AllowTies = normalized.AllowTies;
        PointsResultMode = normalized.PointsResultMode;
        CapturePlayerOrder = normalized.CapturePlayerOrder;
        CapturePlayerColors = normalized.CapturePlayerColors;
    }

    public void UpdateMetadata(Game game, string name, string badgeText, int minPlayers, int maxPlayers) {
        ArgumentNullException.ThrowIfNull(game);
        if (game.Id != GameId || !MatchesKey(game.Key))
            throw new ArgumentException("Metadata must belong to this manual game.", nameof(game));
        if (maxPlayers != game.MaxPlayers)
            throw new InvalidOperationException("The maximum player count cannot change after creation.");
        game.SetMetadata(name, badgeText, minPlayers, maxPlayers);
    }
}
