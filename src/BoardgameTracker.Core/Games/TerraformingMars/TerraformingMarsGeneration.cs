namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>One closed interval of net play, numbered from one.</summary>
public sealed class TerraformingMarsGeneration : Entity<(Guid GameSessionId, int Number)> {
    protected override (Guid GameSessionId, int Number)? Identity => Number == 0 ? null : (GameSessionId, Number);

    internal TerraformingMarsGeneration(Guid gameSessionId, int number, TimeSpan duration) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(number);
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);
        GameSessionId = gameSessionId;
        Number = number;
        Duration = duration;
    }

    public Guid GameSessionId { get; }
    public int Number { get; }
    public TimeSpan Duration { get; }
}
