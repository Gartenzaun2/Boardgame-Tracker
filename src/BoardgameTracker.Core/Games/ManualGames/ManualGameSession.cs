using BoardgameTracker.Core.GameSessions;
namespace BoardgameTracker.Core.Games.ManualGames;

/// <summary>Immutable scoring contract captured when a manual session starts.</summary>
public sealed record ScoringRulesSnapshot(
    ManualResultMode ResultMode, ManualPointsMode PointsMode, bool AllowNegativePoints,
    bool AllowTies, ManualPointsResultMode PointsResultMode) {
    public void Validate() {
        ManualGameOptions options = new(ResultMode, PointsMode, AllowNegativePoints, AllowTies, PointsResultMode);
        if (options.Normalize() != options)
            throw new ArgumentException("Scoring rules must be normalized.");
    }
}

public sealed class ManualGameSession : Entity<Guid> {
    protected override Guid? Identity
        => GameSessionId != Guid.Empty ? GameSessionId : null;

    private ManualGameSession() { }
    public ManualGameSession(GameSession session, ManualGame game) {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(game);
        if (game.GameId != session.GameId)
            throw new ArgumentException("Scoring rules must belong to this session's game.", nameof(game));
        Session = session;
        GameSessionId = session.Id;
        ScoringRulesSnapshot = game.CaptureScoringRules();
    }
    // A transfer reconstructs only recorded result kinds, never the current game's capture options.
    public static ManualGameSession FromImportedResult(Guid gameSessionId, ScoringRulesSnapshot snapshot) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(snapshot);
        snapshot.Validate();
        return new() { GameSessionId = gameSessionId, ScoringRulesSnapshot = snapshot };
    }

    public bool? CooperativeWon { get; private set; }
    public int? SharedPoints { get; private set; }

    public IOrderedEnumerable<GameSessionPlayer> OrderedParticipants()
        => Session.Players.OrderBy(player => player.Order)
            .ThenBy(player => player.Player.Name, StringComparer.CurrentCulture);

    public ManualScoreInput[] GetScoreInputs()
        => OrderedParticipants().Select(player =>
            new ManualScoreInput(player.PlayerId, player.Manual?.Points, player.Placement)).ToArray();

    public void SetResult(bool? cooperativeWon, int? sharedPoints) {
        if (ScoringRulesSnapshot.ResultMode != ManualResultMode.Cooperative && cooperativeWon.HasValue
            || ScoringRulesSnapshot.PointsMode != ManualPointsMode.Shared && sharedPoints.HasValue)
            throw new ArgumentException("Session values do not match their historical modes.");
        CooperativeWon = cooperativeWon;
        SharedPoints = sharedPoints;
    }

    /// <summary>Loaded explicitly for module queries.</summary>
    public GameSession Session { get; private set; } = null!;
    public Guid GameSessionId { get; private set; }
    public ScoringRulesSnapshot ScoringRulesSnapshot { get; private set; } = null!;
}

/// <summary>Optional manual points, independent of shared placements and historical participant metadata.</summary>
public sealed class ManualGameSessionPlayer : Entity<(Guid GameSessionId, Guid PlayerId)> {
    protected override (Guid GameSessionId, Guid PlayerId)? Identity
        => GameSessionId != Guid.Empty && PlayerId != Guid.Empty ? (GameSessionId, PlayerId) : null;

    private ManualGameSessionPlayer() { }
    public ManualGameSessionPlayer(Guid gameSessionId, Guid playerId, int? points = null) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        GameSessionId = gameSessionId;
        PlayerId = playerId;
        Points = points;
    }
    public Guid GameSessionId { get; private set; }
    public Guid PlayerId { get; private set; }
    public int? Points { get; private set; }
    public void SetPoints(int? points)
        => Points = points;
}
