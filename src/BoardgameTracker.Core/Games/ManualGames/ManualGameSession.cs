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
    public ManualGameSession(GameSession gameSession, ManualGame game) {
        ArgumentNullException.ThrowIfNull(gameSession);
        ArgumentNullException.ThrowIfNull(game);
        if (game.GameId != gameSession.GameId)
            throw new ArgumentException("Scoring rules must belong to this session's game.", nameof(game));
        GameSession = gameSession;
        GameSessionId = gameSession.Id;
        ScoringRulesSnapshot = game.CaptureScoringRules();
    }
    // A transfer reconstructs only recorded result kinds, never the current game's capture options.
    public static ManualGameSession CreateFromImportedResult(Guid gameSessionId, ScoringRulesSnapshot snapshot) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(snapshot);
        snapshot.Validate();
        return new() { GameSessionId = gameSessionId, ScoringRulesSnapshot = snapshot };
    }

    public bool? CooperativeWon { get; private set; }

    public int? SharedPoints { get; private set; }

    public IOrderedEnumerable<GameSessionPlayer> OrderedSessionPlayers()
        => GameSession.Players.OrderBy(sessionPlayer => sessionPlayer.Order)
            .ThenBy(sessionPlayer => sessionPlayer.Player.Name, StringComparer.CurrentCulture);

    public ManualScoreInput[] GetScoreInputs()
        => OrderedSessionPlayers().Select(ToScoreInput).ToArray();

    // Writes need only the result columns. Sorting by name would require loading Player as well.
    private static ManualScoreInput ToScoreInput(GameSessionPlayer sessionPlayer)
        => new(sessionPlayer.PlayerId, sessionPlayer.Points, sessionPlayer.Placement);

    public void ApplyScoringDraft(IReadOnlyList<ManualScoreInput> input, bool? cooperativeWon, int? sharedPoints, DateTimeOffset now) {
        ManualScoreInput[] values = ValidateDraft(input, cooperativeWon, sharedPoints);
        if (!HasChanges(values, cooperativeWon, sharedPoints))
            return;

        GameSession.RecordScoringUpdate(now);
        ApplyValues(values, cooperativeWon, sharedPoints);
    }

    public void CompleteScoring(IReadOnlyList<ManualScoreInput>? input, bool? cooperativeWon, int? sharedPoints, DateTimeOffset now) {
        ManualScoreInput[] values;
        if (input == null) {
            values = GameSession.Players.Select(ToScoreInput).ToArray();
            cooperativeWon = CooperativeWon;
            sharedPoints = SharedPoints;
        } else
            values = ValidateDraft(input, cooperativeWon, sharedPoints);

        IReadOnlyDictionary<Guid, int?> placements = ManualScoringRules.ResolveFinal(ScoringRulesSnapshot, values, cooperativeWon, sharedPoints);
        GameSession.Complete(now);
        ApplyValues(values, cooperativeWon, sharedPoints);
        foreach (GameSessionPlayer sessionPlayer in GameSession.Players)
            sessionPlayer.Placement = placements[sessionPlayer.PlayerId];
    }

    public void CorrectResult(IReadOnlyList<ManualScoreInput> values, bool? cooperativeWon, int? sharedPoints, DateTimeOffset now) {
        if (GameSession.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only a completed game session can be corrected.");
        ValidatePlayers(values);
        ManualHistoricalResult form = ManualHistoricalResult.FromValues(GameSession.Players.Select(ToScoreInput).ToArray(),
            ScoringRulesSnapshot, CooperativeWon, SharedPoints);
        form.ValidateCorrection(values, ScoringRulesSnapshot, cooperativeWon, sharedPoints);
        if (!HasChanges(values, cooperativeWon, sharedPoints))
            return;

        GameSession.RecordHistoricalCorrection(now);
        ApplyValues(values, cooperativeWon, sharedPoints);
    }

    private ManualScoreInput[] ValidateDraft(IReadOnlyList<ManualScoreInput> input, bool? cooperativeWon, int? sharedPoints) {
        if (GameSession.Status != GameSessionStatus.Scoring)
            throw new InvalidOperationException("Only scoring sessions accept draft changes.");
        ValidatePlayers(input);

        // A tie decision belongs to the old scores. Keep manually assigned ranks independent.
        bool resetPlacements = ScoringRulesSnapshot.PointsResultMode != ManualPointsResultMode.Manual
            && input.Any(value => value.Points != GameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == value.PlayerId).Points);
        ManualScoreInput[] values = resetPlacements
            ? input.Select(value => value with { Placement = null }).ToArray()
            : input.ToArray();
        ManualScoringRules.ValidateDraft(ScoringRulesSnapshot, values, cooperativeWon, sharedPoints);
        return values;
    }

    private void ValidatePlayers(IReadOnlyList<ManualScoreInput> values) {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != GameSession.Players.Count
            || !values.Select(value => value.PlayerId).ToHashSet().SetEquals(GameSession.Players.Select(sessionPlayer => sessionPlayer.PlayerId)))
            throw new ArgumentException("The draft must contain exactly the persisted players.", nameof(values));
    }

    private bool HasChanges(IReadOnlyList<ManualScoreInput> values, bool? cooperativeWon, int? sharedPoints)
        => CooperativeWon != cooperativeWon || SharedPoints != sharedPoints
            || !GameSession.Players.Select(ToScoreInput).ToHashSet().SetEquals(values);

    private void ApplyValues(IReadOnlyList<ManualScoreInput> values, bool? cooperativeWon, int? sharedPoints) {
        SetResult(cooperativeWon, sharedPoints);
        foreach (GameSessionPlayer sessionPlayer in GameSession.Players) {
            ManualScoreInput value = values.Single(value => value.PlayerId == sessionPlayer.PlayerId);
            sessionPlayer.Points = value.Points;
            sessionPlayer.Placement = value.Placement;
        }
    }

    public void SetResult(bool? cooperativeWon, int? sharedPoints) {
        if (ScoringRulesSnapshot.ResultMode != ManualResultMode.Cooperative && cooperativeWon.HasValue
            || ScoringRulesSnapshot.PointsMode != ManualPointsMode.Shared && sharedPoints.HasValue)
            throw new ArgumentException("Session values do not match their historical modes.");
        CooperativeWon = cooperativeWon;
        SharedPoints = sharedPoints;
    }

    /// <summary>Loaded explicitly for module queries.</summary>
    public GameSession GameSession { get; private set; } = null!;

    public Guid GameSessionId { get; private set; }

    public ScoringRulesSnapshot ScoringRulesSnapshot { get; private set; } = null!;
}
