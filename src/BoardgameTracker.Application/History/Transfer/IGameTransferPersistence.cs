using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Application.Persistence;
using System.Text.Json;
using BoardgameTracker.Core.Games;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.History.Transfer;

/// <summary>
/// Connects the shared history transfer to one module's reference data and session details.
/// The coordinator handles players, groups and session headers. Modules use the supplied context
/// so their writes participate in the same import transaction.
/// </summary>
public interface IGameTransferPersistence {
    /// <summary>Identifies the module in the snapshot. A module can handle multiple game keys via <c>CanHandle</c>.</summary>
    string GameKey { get; }
    bool CanHandle(string gameKey)
        => gameKey == GameKey;
    int SchemaVersion { get; }
    (PlannedGame[] Games, GameConflict[] Conflicts) PlanGames(BgtGame[] games, TransferSnapshot snapshot, GameResolution[] resolutions)
        => ([], []);
    Task<Game> ResolveGameAsync(BoardgameTrackerDbContext db, BgtGame game, PlannedGame? planned, CancellationToken cancellationToken)
        => db.Games.SingleAsync(candidate => candidate.Key == game.Key, cancellationToken);
    /// <summary>Captures module state relevant to import decisions in a stable order for comparison at commit time.</summary>
    Task<JsonElement> ReadSnapshotAsync(BoardgameTrackerDbContext db, CancellationToken cancellationToken);
    Task<JsonElement> ExportReferencesAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<Guid, JsonElement>> ExportGameSessionsAsync(BoardgameTrackerDbContext db, Guid[] gameSessionIds, CancellationToken cancellationToken);
    Task<TransferReferenceCount[]> PreviewAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions, CancellationToken cancellationToken);
    Task ImportAsync(BoardgameTrackerDbContext db, BgtGame game, IReadOnlyList<BgtGameSession> gameSessions,
        IReadOnlyDictionary<Guid, GameSession> sessionsById, IReadOnlyDictionary<Guid, Guid> localPlayerIdsByImportedPlayerId, CancellationToken cancellationToken);
}
