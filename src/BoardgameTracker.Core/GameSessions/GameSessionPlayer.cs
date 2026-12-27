using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.GameSessions;

/// <summary>
/// Represents one participant snapshot inside a GameSession aggregate, including order and optional final placement.
/// </summary>
public sealed partial class GameSessionPlayer : Entity<(Guid GameSessionId, Guid PlayerId)> {
    protected override (Guid GameSessionId, Guid PlayerId)? Identity
        => GameSessionId != Guid.Empty && PlayerId != Guid.Empty ? (GameSessionId, PlayerId) : null;

    private GameSessionPlayer() { }

    internal GameSessionPlayer(Guid gameSessionId, Player player, int? order) : this(gameSessionId, player.Id, order)
        => Player = player;

    internal GameSessionPlayer(Guid gameSessionId, Guid playerId, int? order) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        if (order is <= 0)
            throw new ArgumentOutOfRangeException(nameof(order));

        GameSessionId = gameSessionId;
        PlayerId = playerId;
        Order = order;
    }

    /// <summary>Loaded by default.</summary>
    public Player Player { get; private set; } = null!;

    /// <summary>Loaded by default.</summary>
    public GameSessionPlayerColor? ColorSnapshot { get; private set; }

    public Guid GameSessionId { get; private set; }

    public Guid PlayerId { get; private set; }

    public int? Order { get; private set; }

    /// <summary>A one-based rank. A missing value means no place has been recorded.</summary>
    public int? Placement {
        get;
        set {
            if (value is <= 0)
                throw new ArgumentOutOfRangeException("placement");
            field = value;
        }
    }

    internal GameSessionPlayerColor CaptureColor(PlayerColor color)
        => ColorSnapshot = new(GameSessionId, PlayerId, color);
}
