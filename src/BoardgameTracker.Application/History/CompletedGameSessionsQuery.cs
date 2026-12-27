using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.History;

/// <summary>Builds history rows from recorded results and current player and group names.</summary>
public sealed class CompletedGameSessionsQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public CompletedGameSessionsQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task<IReadOnlyList<HistoryGameSession>> ListAsync(string? gameKey = null, Guid? groupId = null, CancellationToken cancellationToken = default) {
        await using var db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var sessions = await db.GameSessions
            .Where(s => s.Status == GameSessionStatus.Completed && (gameKey == null || s.Game.Key == gameKey)
                && (groupId == null || s.GroupId == groupId))
            .Select(s => new {
                s.Id, s.Game.Key, GameName = s.Game.Name, s.GroupId, GroupName = s.Group.Name,
                Timing = new GameSessionTiming(s.StartedAt, s.EndedAt, null, s.PausedDuration, s.AdministrationDuration),
                Players = s.Players.Select(p => new { p.PlayerId, p.Player.Name, p.Placement, p.Order }).ToArray()
            }).ToListAsync(cancellationToken);
        // SQLite cannot translate DateTimeOffset ordering. Keep the minimal local projection
        // and sort it in memory; changing persisted timestamp types is not warranted here.
        return sessions.OrderByDescending(s => s.Timing.StartedAt).ThenBy(s => s.Id).Select(s => new HistoryGameSession(
            s.Id, s.Key, s.GameName, s.GroupId, s.GroupName, s.Timing,
            s.Players.OrderBy(p => p.Placement ?? int.MaxValue).ThenBy(p => p.Order).ThenBy(p => p.Name, StringComparer.CurrentCulture)
                .Select(p => new HistoryPlayer(p.PlayerId, p.Name, p.Placement)).ToArray())).ToArray();
    }
}

public sealed record HistoryPlayer(Guid PlayerId, string Name, int? Placement);
public sealed record HistoryGameSession(Guid GameSessionId, string GameKey, string GameName, Guid GroupId, string GroupName,
    GameSessionTiming Timing, IReadOnlyList<HistoryPlayer> Players);
