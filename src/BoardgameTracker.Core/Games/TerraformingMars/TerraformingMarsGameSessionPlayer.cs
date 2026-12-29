using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Stores optional points for one player under the same composite key as the session roster.</summary>
public sealed class TerraformingMarsGameSessionPlayer : Entity<(Guid GameSessionId, Guid PlayerId)> {
    protected override (Guid GameSessionId, Guid PlayerId)? Identity
        => GameSessionId != Guid.Empty && PlayerId != Guid.Empty ? (GameSessionId, PlayerId) : null;

    private TerraformingMarsGameSessionPlayer() { }

    internal TerraformingMarsGameSessionPlayer(GameSessionPlayer participant, TerraformingMarsCorporation? corporation)
        : this(participant.GameSessionId, participant.PlayerId, corporation?.Id, null)
        => Corporation = corporation;

    /// <summary>Imports points and an optional historical reference before the participant graph is loaded.</summary>
    public static TerraformingMarsGameSessionPlayer CreateHistorical(Guid gameSessionId, Guid playerId, TerraformingMarsCorporationId? corporationId, int points)
        => new(gameSessionId, playerId, corporationId, points);

    private TerraformingMarsGameSessionPlayer(Guid gameSessionId, Guid playerId, TerraformingMarsCorporationId? corporationId, int? points) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        if (corporationId == default(TerraformingMarsCorporationId))
            throw new ArgumentException("A supplied corporation must have a key.", nameof(corporationId));

        GameSessionId = gameSessionId;
        PlayerId = playerId;
        CorporationId = corporationId;
        Points = points;
    }

    public Guid GameSessionId { get; private set; }

    public Guid PlayerId { get; private set; }

    public TerraformingMarsCorporationId? CorporationId { get; private set; }

    /// <summary>Included by the session query for display, even for archived corporations.</summary>
    public TerraformingMarsCorporation? Corporation { get; private set; }

    public int? Points { get; set; }
}
