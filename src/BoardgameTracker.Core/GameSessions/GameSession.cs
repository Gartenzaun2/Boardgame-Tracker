using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.GameSessions;

/// <summary>
/// Aggregate root for a persisted game session. It owns participants and protects
/// the GameSession lifecycle from Running through Scoring to Completed.
/// </summary>
public sealed class GameSession : Entity<Guid> {
    protected override Guid? Identity
        => Id != Guid.Empty ? Id : null;

    private readonly List<GameSessionPlayer> _players = [];

    private GameSession() { }

    /// <summary>Start from the current group, including its loaded group players.</summary>
    /// <remarks>
    /// With a preparation clock, <c>startedAt</c> marks the transition to play. The session inherits
    /// the earlier start and closes any open preparation pause at that transition. Net time up to
    /// that point becomes administration time. Without a clock, administration starts at zero.
    /// </remarks>
    public GameSession(Game game, Group group, DateTimeOffset startedAt, IReadOnlyList<Guid> playerIds,
        bool recordStartingOrder = true, PreparationTiming? preparation = null)
        : this(game.Id, group.Id, startedAt, playerIds, recordStartingOrder: recordStartingOrder, preparation: preparation, groupPlayers: group.Players.ToDictionary(groupPlayer => groupPlayer.PlayerId)) {
        Game = game;
        Group = group;
    }

    // Shared initialization for import and live sessions. Only live creation has a loaded group.
    internal GameSession(Guid gameId, Guid groupId, DateTimeOffset startedAt, IReadOnlyList<Guid> playerIds, Guid? id = null, bool recordStartingOrder = true, PreparationTiming? preparation = null, IReadOnlyDictionary<Guid, GroupPlayer>? groupPlayers = null) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(groupId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(playerIds);

        // Imported identities are validated during transfer. Live starts must match the
        // loaded group exactly, regardless of whether positions will be recorded.
        if (groupPlayers != null && (playerIds.Count != groupPlayers.Count
            || !groupPlayers.Keys.ToHashSet().SetEquals(playerIds)))
            throw new InvalidOperationException("The selected players must match the complete group.");

        if (playerIds.Count == 0) {
            throw new ArgumentException(
                "A game session must contain at least one player.",
                nameof(playerIds));
        }

        if (playerIds.Any(id => id == Guid.Empty)
            || playerIds.Distinct().Count() != playerIds.Count) {
            throw new ArgumentException(
                "Every player must occur exactly once.",
                nameof(playerIds));
        }

        Id = id ?? Guid.CreateVersion7();
        ArgumentOutOfRangeException.ThrowIfEqual(Id, Guid.Empty);
        GameId = gameId;
        GroupId = groupId;
        Status = GameSessionStatus.Running;
        if (preparation?.ModifiedAt > startedAt)
            throw new ArgumentOutOfRangeException(nameof(startedAt));

        StartedAt = preparation?.Timing.StartedAt ?? startedAt;
        PausedDuration = preparation?.Timing.PausedDuration ?? TimeSpan.Zero;
        PausedAt = preparation?.Timing.PausedAt;
        FinishPause(startedAt);
        AdministrationDuration = GetTiming().GetNetDuration(startedAt);
        ModifiedAt = startedAt;

        for (int index = 0; index < playerIds.Count; index++) {
            int? order = recordStartingOrder ? index + 1 : null;
            Guid playerId = playerIds[index];
            _players.Add(groupPlayers == null
                ? new GameSessionPlayer(Id, playerId, order)
                : new GameSessionPlayer(Id, groupPlayers[playerId].Player, order));
        }
    }

    /// <summary>Loaded by default.</summary>
    public Game Game { get; private set; } = null!;

    /// <summary>Loaded by default.</summary>
    public Group Group { get; private set; } = null!;

    public Guid Id { get; private set; }

    public Guid GameId { get; private set; }

    public Guid GroupId { get; private set; }

    public GameSessionStatus Status { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>Marks the end of play when scoring begins. Later score edits do not extend the session clock.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>Last persisted change to this game session, including module and player data.</summary>
    public DateTimeOffset ModifiedAt { get; private set; }

    public DateTimeOffset? PausedAt { get; private set; }

    /// <summary>Records administration time included in net duration. Null means the breakdown is unknown, while zero is a known duration.</summary>
    public TimeSpan? AdministrationDuration { get; private set; }

    /// <summary>Accumulates closed pauses only. An open pause is represented separately by <c>PausedAt</c>.</summary>
    public TimeSpan PausedDuration { get; private set; }

    /// <summary>Loaded by default. Order by the recorded position for display.</summary>
    public IReadOnlyCollection<GameSessionPlayer> Players => _players;

    public void CaptureColors(IReadOnlyDictionary<Guid, PlayerColor> colors) {
        ArgumentNullException.ThrowIfNull(colors);
        if (_players.Any(sessionPlayer => sessionPlayer.Color.HasValue))
            throw new InvalidOperationException("Historical colors have already been recorded.");
        if (colors.Values.Any(color => !Enum.IsDefined(color)))
            throw new ArgumentOutOfRangeException(nameof(colors));
        if (colors.Keys.Any(id => !_players.Any(sessionPlayer => sessionPlayer.PlayerId == id)))
            throw new ArgumentException("Only session participants may receive colors.", nameof(colors));
        if (colors.Values.Distinct().Count() != colors.Count)
            throw new ArgumentException("Session colors must be unique.", nameof(colors));
        foreach (GameSessionPlayer sessionPlayer in _players)
            if (colors.TryGetValue(sessionPlayer.PlayerId, out PlayerColor color))
                sessionPlayer.CaptureColor(color);
    }

    public bool HasStartingOrder => _players.Count > 0 && _players.All(sessionPlayer => sessionPlayer.Order.HasValue);

    public GameSessionTiming GetTiming()
        => new(StartedAt, EndedAt, PausedAt, PausedDuration, AdministrationDuration);

    public void SetPaused(bool paused, DateTimeOffset modifiedAt) {
        if (Status != GameSessionStatus.Running)
            throw new InvalidOperationException("Only a running GameSession can change its pause state.");
        if (paused == PausedAt.HasValue)
            return;
        if (modifiedAt < ModifiedAt)
            throw new ArgumentOutOfRangeException(nameof(modifiedAt));

        if (paused)
            PausedAt = modifiedAt;
        else
            FinishPause(modifiedAt);
        ModifiedAt = modifiedAt;
    }

    private void FinishPause(DateTimeOffset at) {
        if (PausedAt is not DateTimeOffset pausedAt)
            return;

        PausedDuration += at - pausedAt;
        PausedAt = null;
    }

    public static GameSession CreateFromCompletedHistory(Guid gameId, Guid groupId, DateTimeOffset startedAt,
        IReadOnlyList<Guid> playerIds, Guid id, bool recordStartingOrder, DateTimeOffset endedAt,
        DateTimeOffset modifiedAt, TimeSpan pausedDuration, TimeSpan? administrationDuration = null) {
        if (pausedDuration < TimeSpan.Zero || pausedDuration > endedAt - startedAt)
            throw new ArgumentOutOfRangeException(nameof(pausedDuration));

        if (administrationDuration < TimeSpan.Zero || administrationDuration > endedAt - startedAt - pausedDuration)
            throw new ArgumentOutOfRangeException(nameof(administrationDuration));

        GameSession gameSession = new(gameId, groupId, startedAt, playerIds, id, recordStartingOrder);
        gameSession.BeginScoring(endedAt);
        gameSession.Complete(modifiedAt);
        gameSession.PausedDuration = pausedDuration;
        gameSession.AdministrationDuration = administrationDuration;
        return gameSession;
    }

    public static void ValidateStartingOrder(IReadOnlyCollection<int?> orders) {
        ArgumentNullException.ThrowIfNull(orders);
        if (orders.Count == 0 || (orders.Any(order => order.HasValue)
            && !orders.Order().SequenceEqual(Enumerable.Range(1, orders.Count).Select(order => (int?)order))))
            throw new ArgumentException("Starting order must be absent for every participant or complete and contiguous from one.", nameof(orders));
    }

    /// <summary>Records progress without changing the clock. A later timestamp invalidates callbacks that still carry the previous modification time.</summary>
    internal void RecordProgress(DateTimeOffset now) {
        if (Status != GameSessionStatus.Running || now < ModifiedAt)
            throw new InvalidOperationException("Invalid progress timestamp.");
        ModifiedAt = now;
    }

    /// <summary>Stops play and enters scoring while the result is still editable.</summary>
    /// <remarks>
    /// Close any open pause before fixing the end time. The clock then uses the end time instead of
    /// the start of the pause, so the final pause must already be included in the accumulated duration.
    /// </remarks>
    /// <example>After 20 minutes of play and 5 minutes paused, entering scoring records 25 minutes
    /// of elapsed time and 5 minutes of pauses. Completing the result later leaves 20 net minutes.</example>
    public void BeginScoring(DateTimeOffset modifiedAt) {
        if (Status != GameSessionStatus.Running) {
            throw new InvalidOperationException(
                "Only a running GameSession can enter scoring.");
        }

        if (modifiedAt < ModifiedAt)
            throw new ArgumentOutOfRangeException(nameof(modifiedAt));

        FinishPause(modifiedAt);
        Status = GameSessionStatus.Scoring;
        EndedAt = modifiedAt;
        ModifiedAt = modifiedAt;
    }

    // The clock may return the same instant twice. Reject backwards writes without
    // manufacturing a later instant or extending the recorded play time.
    internal void ValidateResultTime(DateTimeOffset modifiedAt) {
        if (modifiedAt < ModifiedAt || modifiedAt < StartedAt || modifiedAt < EndedAt)
            throw new ArgumentOutOfRangeException(nameof(modifiedAt));
    }

    public void RecordScoringUpdate(DateTimeOffset modifiedAt) {
        if (Status != GameSessionStatus.Scoring)
            throw new InvalidOperationException("Only scoring sessions can save a scoring draft.");
        ValidateResultTime(modifiedAt);
        ModifiedAt = modifiedAt;
    }

    public void RecordHistoricalCorrection(DateTimeOffset modifiedAt) {
        if (Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed sessions can record a historical correction.");
        ValidateResultTime(modifiedAt);
        ModifiedAt = modifiedAt;
    }

    public void Complete(DateTimeOffset modifiedAt) {
        if (Status != GameSessionStatus.Scoring) {
            throw new InvalidOperationException(
                "Only a GameSession in scoring can be completed.");
        }

        ValidateResultTime(modifiedAt);

        Status = GameSessionStatus.Completed;
        EndedAt ??= modifiedAt;
        ModifiedAt = modifiedAt;
    }
}
