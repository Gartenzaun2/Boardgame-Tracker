using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Stores the optional starting corporation for one player under the same composite key as the session roster.</summary>
public sealed class TerraformingMarsGameSessionPlayer : Entity<(Guid GameSessionId, Guid PlayerId)> {
    protected override (Guid GameSessionId, Guid PlayerId)? Identity
        => GameSessionId != Guid.Empty && PlayerId != Guid.Empty ? (GameSessionId, PlayerId) : null;

    private TerraformingMarsGameSessionPlayer() { }

    internal TerraformingMarsGameSessionPlayer(GameSessionPlayer sessionPlayer, TerraformingMarsCorporation? corporation)
        : this(sessionPlayer.GameSessionId, sessionPlayer.PlayerId, corporation?.Id) {
        SessionPlayer = sessionPlayer;
        Corporation = corporation;
    }

    private TerraformingMarsGameSessionPlayer(Guid gameSessionId, Guid playerId, TerraformingMarsCorporationId? corporationId) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        if (corporationId == default(TerraformingMarsCorporationId))
            throw new ArgumentException("A supplied corporation must have a key.", nameof(corporationId));

        GameSessionId = gameSessionId;
        PlayerId = playerId;
        CorporationId = corporationId;
    }

    public Guid GameSessionId { get; private set; }

    public Guid PlayerId { get; private set; }

    public TerraformingMarsCorporationId? CorporationId { get; private set; }

    /// <summary>Included by the session query for display, even for archived corporations.</summary>
    public TerraformingMarsCorporation? Corporation { get; private set; }

    /// <summary>Loaded by default. The shared participant owns points and placement.</summary>
    public GameSessionPlayer SessionPlayer { get; private set; } = null!;

    public static TerraformingMarsGameSessionPlayer CreateHistorical(GameSessionPlayer sessionPlayer, TerraformingMarsCorporationId? corporationId)
        => new(sessionPlayer.GameSessionId, sessionPlayer.PlayerId, corporationId) { SessionPlayer = sessionPlayer };
}
