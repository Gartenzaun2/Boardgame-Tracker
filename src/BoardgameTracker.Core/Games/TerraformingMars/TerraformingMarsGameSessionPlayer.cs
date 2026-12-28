using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Games.TerraformingMars;

/// <summary>Stores optional points for one player under the same composite key as the session roster.</summary>
public sealed class TerraformingMarsGameSessionPlayer : Entity<(Guid GameSessionId, Guid PlayerId)> {
    protected override (Guid GameSessionId, Guid PlayerId)? Identity
        => GameSessionId != Guid.Empty && PlayerId != Guid.Empty ? (GameSessionId, PlayerId) : null;

    private TerraformingMarsGameSessionPlayer() { }

    public TerraformingMarsGameSessionPlayer(Guid gameSessionId, Guid playerId, string? corporationId, int? points = null) {
        ArgumentOutOfRangeException.ThrowIfEqual(gameSessionId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(playerId, Guid.Empty);
        GameSessionId = gameSessionId;
        PlayerId = playerId;
        CorporationId = corporationId;
        Points = points;
    }

    public Guid GameSessionId { get; private set; }

    public Guid PlayerId { get; private set; }

    public TerraformingMarsMaterialKind CorporationKind { get; private set; } = TerraformingMarsMaterialKind.Corporation;
    public string? CorporationId { get; private set; }

    /// <summary>Included by the session query for display, even for archived corporations.</summary>
    public TerraformingMarsMaterial? Corporation { get; private set; }
    public int? Points { get; set; }
}
