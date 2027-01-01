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

    /// <summary>
    /// Stores the palette even while color capture is off. Each persisted PlayerColor value
    /// identifies a bit, so renumbering the enum would reinterpret existing selections.
    /// </summary>
    /// <example>
    /// Blue = 1 and Red = 3 map to positions 0 and 2. Shifting 1 left by those positions
    /// gives 0001 and 0100. Bitwise OR combines them into 0101 (5). Bitwise AND with
    /// 0100 tests Red and returns a nonzero value. Yellow (0010) returns zero.
    /// Setting all twelve positions gives 2^12 - 1 = 4095, the SQLite default.
    /// </example>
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
        AllowedColorMask = CreateColorMask(normalized, Game.MaxPlayers);
        ResultMode = normalized.ResultMode;
        PointsMode = normalized.PointsMode;
        AllowNegativePoints = normalized.AllowNegativePoints;
        AllowTies = normalized.AllowTies;
        PointsResultMode = normalized.PointsResultMode;
        CapturePlayerOrder = normalized.CapturePlayerOrder;
        CapturePlayerColors = normalized.CapturePlayerColors;
    }

    private static int CreateColorMask(ManualGameOptions options, int maximumPlayers) {
        PlayerColor[] catalog = Enum.GetValues<PlayerColor>();
        IReadOnlyCollection<PlayerColor> selected = options.AllowedColors ?? catalog;
        HashSet<PlayerColor> colors = [.. selected];
        if (colors.Count != selected.Count || colors.Any(color => !Enum.IsDefined(color)))
            throw new ArgumentException("The palette must contain distinct catalog colors.", nameof(options));

        if (colors.Count < maximumPlayers) {
            if (options.CapturePlayerColors)
                throw new ArgumentException("Select a color for every possible seat.", nameof(options));

            // Raising the limit can leave a hidden draft too small. Complete it only at save
            // time so toggling capture back on before saving still reveals the user's choices.
            foreach (PlayerColor color in catalog) {
                colors.Add(color);
                if (colors.Count == maximumPlayers)
                    break;
            }
        }

        return colors.Aggregate(0, (mask, color) => mask | ColorBit(color));
    }

    public void UpdateMetadata(string name, string badgeText, int minPlayers, int maxPlayers) {
        if (maxPlayers != Game.MaxPlayers)
            throw new InvalidOperationException("The maximum player count cannot change after creation.");
        Game.SetMetadata(name, badgeText, minPlayers, maxPlayers);
    }
}
