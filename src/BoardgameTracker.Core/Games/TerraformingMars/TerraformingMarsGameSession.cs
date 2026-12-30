using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Owns the immutable start options and the revisioned timeline of closed generations.</summary>
public sealed class TerraformingMarsGameSession : Entity<Guid> {
    private readonly List<TerraformingMarsGameSessionPlayer> _players = [];

    /// <summary>Included for full sessions. Even an unknown corporation has a participant row.</summary>
    public IReadOnlyCollection<TerraformingMarsGameSessionPlayer> Players => _players;

    public void CaptureCorporation(GameSessionPlayer sessionPlayer, TerraformingMarsCorporation? corporation) {
        if (!GameSession.Players.Contains(sessionPlayer) || _players.Any(tfmSessionPlayer => tfmSessionPlayer.PlayerId == sessionPlayer.PlayerId))
            throw new InvalidOperationException("Each session participant must have exactly one corporation record.");
        _players.Add(new(sessionPlayer, corporation));
    }

    private readonly List<TerraformingMarsGeneration> _generations = [];
    protected override Guid? Identity => GameSessionId == Guid.Empty ? null : GameSessionId;

    private TerraformingMarsGameSession() { }

    public TerraformingMarsGameSession(GameSession gameSession, TerraformingMarsPlan plan, bool captureCorporations, bool captureGenerations, bool drafting)
        : this(gameSession.Id, plan.Id, captureCorporations, captureGenerations, drafting) {
        GameSession = gameSession;
        Plan = plan;
    }

    /// <summary>Restores a historical row by key. Unknown options and plan may be null. Navigation loading belongs to the session query.</summary>
    public static TerraformingMarsGameSession CreateHistorical(Guid gameSessionId, TerraformingMarsPlanId? planId, bool? captureCorporations, bool? captureGenerations, bool? drafting, IEnumerable<long>? completedTicks = null)
        => new(gameSessionId, planId, captureCorporations, captureGenerations, drafting, completedTicks);

    private TerraformingMarsGameSession(Guid gameSessionId, TerraformingMarsPlanId? planId, bool? captureCorporations, bool? captureGenerations, bool? drafting, IEnumerable<long>? completedTicks = null) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        if (planId == default(TerraformingMarsPlanId))
            throw new ArgumentException("A supplied plan must have a key.", nameof(planId));
        if (captureGenerations == true && drafting == null)
            throw new ArgumentException("Tracked generations require a drafting choice.", nameof(drafting));
        if (captureGenerations != true && (drafting != captureGenerations || completedTicks != null))
            throw new ArgumentException("Untracked generations cannot have a draft or durations.");

        GameSessionId = gameSessionId;
        PlanId = planId;
        CaptureCorporations = captureCorporations;
        CaptureGenerations = captureGenerations;
        Drafting = drafting;

        if (completedTicks == null)
            return;

        foreach (long ticks in completedTicks)
            AppendGeneration(TimeSpan.FromTicks(ticks));
    }

    public Guid GameSessionId { get; private set; }

    /// <summary>Explicitly loaded for session queries and changes, omitted from segment-only exports.</summary>
    public GameSession GameSession { get; private set; } = null!;

    public TerraformingMarsPlanId? PlanId { get; private set; }

    /// <summary>Session queries include the recorded plan even if it is now inactive.</summary>
    public TerraformingMarsPlan? Plan { get; private set; }

    public bool? CaptureCorporations { get; private set; }
    public bool? CaptureGenerations { get; private set; }
    public bool? Drafting { get; private set; }

    /// <summary>Increases on both advance and undo to reject actions from a previous visit to the same generation.</summary>
    public long Revision { get; private set; }

    /// <summary>Absolute deadline for the next advance. Neither pause nor undo cancels it.</summary>
    public DateTimeOffset? LockedUntil { get; private set; }

    /// <summary>Explicitly loaded for timing, result and export. Use the segment number for chronological order.</summary>
    public IReadOnlyCollection<TerraformingMarsGeneration> Generations => _generations;

    /// <summary>Computes the open generation from net time left after administration and all closed generations.</summary>
    /// <example>
    /// With 40 net minutes, 5 minutes of administration and a closed 12-minute generation,
    /// the current generation has run for 23 minutes. Undoing that boundary restores 35 minutes
    /// without moving the session clock.
    /// </example>
    public TimeSpan CurrentDuration(GameSessionTiming timing, DateTimeOffset now) {
        TimeSpan administration = timing.AdministrationDuration ?? throw new InvalidOperationException("Tracked play requires known administration time.");
        TimeSpan play = timing.GetNetDuration(now) - administration;
        return play - TimeSpan.FromTicks(_generations.Sum(segment => segment.Duration.Ticks));
    }

    /// <summary>Uses the original seating order. Return the starter alone before drafting, otherwise list each seat once in hand-off order.</summary>
    public IReadOnlyList<string> GetRoute(IReadOnlyList<string> names) {
        int start = _generations.Count % names.Count;
        if (Drafting != true || _generations.Count == 0)
            return [names[start]];

        // The first draft starts generation two and proceeds clockwise.
        int direction = _generations.Count % 2 == 1 ? 1 : -1;
        return Enumerable.Range(0, names.Count)
            .Select(index => names[(start + index * direction + names.Count) % names.Count]).ToArray();
    }

    /// <summary>Closes the current generation and blocks another advance for five seconds.</summary>
    /// <returns>False for an inactive or untracked session, a stale revision, a timestamp before
    /// the last change or an active lock. Correction can undo the boundary during the lock.</returns>
    public bool TryAdvance(long expectedRevision, DateTimeOffset now) {
        if (!CanChange(expectedRevision, now) || LockedUntil > now)
            return false;

        AppendGeneration(CurrentDuration(GameSession.GetTiming(), now));
        LockedUntil = now.AddSeconds(5);
        RecordChange(now);
        return true;
    }

    public bool TryCorrect(long expectedRevision, DateTimeOffset now) {
        if (!CanChange(expectedRevision, now) || _generations.Count == 0)
            return false;

        // Removing the boundary returns its duration to the current interval. Keep the real-time lock.
        _generations.Remove(_generations.Single(segment => segment.Number == _generations.Count));
        RecordChange(now);
        return true;
    }

    public void BeginScoring(long expectedRevision, DateTimeOffset now) {
        if (Revision != expectedRevision)
            throw new InvalidOperationException("Stale generation state.");

        GameSession.BeginScoring(now);
        if (CaptureGenerations == true)
            AppendGeneration(CurrentDuration(GameSession.GetTiming(), now));
    }

    /// <summary>A draft can contain missing points. Zero is a recorded score.</summary>
    public void ApplyScoringDraft(DateTimeOffset expectedModifiedAt, IReadOnlyDictionary<Guid, int?> pointsByPlayerId, DateTimeOffset now) {
        ValidateScoring(GameSessionStatus.Scoring, expectedModifiedAt, pointsByPlayerId, now);
        if (GameSession.Players.All(sessionPlayer => sessionPlayer.Points == pointsByPlayerId[sessionPlayer.PlayerId]))
            return;

        GameSession.RecordScoringUpdate(now);
        foreach (GameSessionPlayer sessionPlayer in GameSession.Players)
            sessionPlayer.Points = pointsByPlayerId[sessionPlayer.PlayerId];
    }

    public void CompleteScoring(DateTimeOffset expectedModifiedAt, IReadOnlyDictionary<Guid, int?> pointsByPlayerId,
        IReadOnlyDictionary<Guid, int> placementsByPlayerId, DateTimeOffset now) {
        ValidateScoring(GameSessionStatus.Scoring, expectedModifiedAt, pointsByPlayerId, now);
        ValidateResult(pointsByPlayerId, placementsByPlayerId);
        GameSession.Complete(now);
        ApplyResult(pointsByPlayerId, placementsByPlayerId);
    }

    public void CorrectResult(DateTimeOffset expectedModifiedAt, IReadOnlyDictionary<Guid, int?> pointsByPlayerId,
        IReadOnlyDictionary<Guid, int> placementsByPlayerId, DateTimeOffset now) {
        ValidateScoring(GameSessionStatus.Completed, expectedModifiedAt, pointsByPlayerId, now);
        Dictionary<Guid, int> scores = ValidateResult(pointsByPlayerId, placementsByPlayerId);

        // Rebuild tie groups before replacing the old scores. Only affected groups may
        // receive a new tie decision, even if other ranks would also be valid in isolation.
        TerraformingMarsPlacements plan = TerraformingMarsPlacements.Create(GameSession, scores);
        foreach (Guid playerId in scores.Keys.Except(plan.Ties.SelectMany(block => block.PlayerIds)))
            if (placementsByPlayerId[playerId] != plan.PlacementsByPlayerId[playerId])
                throw new InvalidOperationException("An unaffected placement was changed.");

        if (GameSession.Players.All(sessionPlayer => sessionPlayer.Points == scores[sessionPlayer.PlayerId]
            && sessionPlayer.Placement == placementsByPlayerId[sessionPlayer.PlayerId]))
            return;

        GameSession.RecordHistoricalCorrection(now);
        ApplyResult(pointsByPlayerId, placementsByPlayerId);
    }

    private void ValidateScoring(GameSessionStatus requiredStatus, DateTimeOffset expectedModifiedAt,
        IReadOnlyDictionary<Guid, int?> pointsByPlayerId, DateTimeOffset now) {
        if (GameSession.Status != requiredStatus || GameSession.ModifiedAt != expectedModifiedAt
            || !pointsByPlayerId.Keys.ToHashSet().SetEquals(GameSession.Players.Select(sessionPlayer => sessionPlayer.PlayerId)))
            throw new InvalidOperationException("Stale scoring draft.");
        if (now < expectedModifiedAt)
            throw new InvalidOperationException("Scoring timestamp precedes the loaded state.");
    }

    private static Dictionary<Guid, int> ValidateResult(IReadOnlyDictionary<Guid, int?> pointsByPlayerId,
        IReadOnlyDictionary<Guid, int> placementsByPlayerId) {
        Dictionary<Guid, int> scores = pointsByPlayerId.ToDictionary(pair => pair.Key,
            pair => pair.Value ?? throw new InvalidOperationException("Missing points."));
        PlacementRules.ValidateResolution(scores, placementsByPlayerId);
        return scores;
    }

    private void ApplyResult(IReadOnlyDictionary<Guid, int?> pointsByPlayerId, IReadOnlyDictionary<Guid, int> placementsByPlayerId) {
        foreach (GameSessionPlayer sessionPlayer in GameSession.Players) {
            sessionPlayer.Points = pointsByPlayerId[sessionPlayer.PlayerId];
            sessionPlayer.Placement = placementsByPlayerId[sessionPlayer.PlayerId];
        }
    }

    private bool CanChange(long expectedRevision, DateTimeOffset now)
        => GameSession.Status == GameSessionStatus.Running && CaptureGenerations == true
            && Revision == expectedRevision && now >= GameSession.ModifiedAt;

    private void RecordChange(DateTimeOffset now) {
        Revision++;
        GameSession.RecordProgress(now);
    }

    private void AppendGeneration(TimeSpan duration)
        => _generations.Add(new(GameSessionId, _generations.Count + 1, duration));
}
