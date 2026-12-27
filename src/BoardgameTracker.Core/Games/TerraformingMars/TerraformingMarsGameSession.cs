using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Owns the immutable start options and the revisioned timeline of closed generations.</summary>
public sealed class TerraformingMarsGameSession : Entity<Guid> {
    private readonly List<TerraformingMarsGeneration> _generations = [];
    protected override Guid? Identity => GameSessionId == Guid.Empty ? null : GameSessionId;

    private TerraformingMarsGameSession() { }

    public TerraformingMarsGameSession(Guid gameSessionId, string? planId, bool? captureCorporations, bool? captureGenerations,
        bool? drafting, IEnumerable<long>? completedTicks = null) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        if (captureGenerations == true ? drafting is null : drafting != captureGenerations || completedTicks is not null)
            throw new ArgumentException("Inconsistent generation options.");
        GameSessionId = gameSessionId;
        PlanId = planId;
        CaptureCorporations = captureCorporations;
        CaptureGenerations = captureGenerations;
        Drafting = drafting;
        if (completedTicks is not null)
            foreach (long ticks in completedTicks)
                Append(TimeSpan.FromTicks(ticks));
    }

    public Guid GameSessionId { get; private set; }
    public GameSession Session { get; private set; } = null!;
    public TerraformingMarsMaterialKind PlanKind { get; private set; } = TerraformingMarsMaterialKind.Plan;
    public string? PlanId { get; private set; }
    public TerraformingMarsMaterial? Plan { get; private set; }
    public bool? CaptureCorporations { get; private set; }
    public bool? CaptureGenerations { get; private set; }
    public bool? Drafting { get; private set; }
    public long Revision { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }
    public IReadOnlyCollection<TerraformingMarsGeneration> Generations => _generations;

    public TimeSpan CurrentDuration(GameSessionTiming timing, DateTimeOffset now) {
        TimeSpan play = timing.GetNetDuration(now) - timing.AdministrationDuration!.Value;
        return play - TimeSpan.FromTicks(_generations.Sum(segment => segment.Duration.Ticks));
    }

    public IReadOnlyList<string> GetRoute(IReadOnlyList<string> names) {
        int start = _generations.Count % names.Count;
        if (Drafting != true || _generations.Count == 0)
            return [names[start]];

        int direction = _generations.Count % 2 == 1 ? 1 : -1;
        return Enumerable.Range(0, names.Count + 1)
            .Select(index => names[(start + index * direction + names.Count) % names.Count]).ToArray();
    }

    public bool TryAdvance(long expectedRevision, DateTimeOffset now) {
        if (!CanChange(expectedRevision, now) || LockedUntil > now)
            return false;

        Append(CurrentDuration(Session.GetTiming(), now));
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
        Session.BeginScoring(now);
        if (CaptureGenerations == true)
            Append(CurrentDuration(Session.GetTiming(), now));
    }

    private bool CanChange(long expectedRevision, DateTimeOffset now)
        => Session.Status == GameSessionStatus.Running && CaptureGenerations == true
            && Revision == expectedRevision && now >= Session.ModifiedAt;

    private void RecordChange(DateTimeOffset now) {
        Revision++;
        Session.RecordProgress(now);
    }

    private void Append(TimeSpan duration)
        => _generations.Add(new(GameSessionId, _generations.Count + 1, duration));
}
