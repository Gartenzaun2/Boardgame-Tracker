using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.ManualGames;

/// <summary>Stores optional points for one player under the same composite key as the session roster.</summary>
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

    public int? Points { get; set; }
}
