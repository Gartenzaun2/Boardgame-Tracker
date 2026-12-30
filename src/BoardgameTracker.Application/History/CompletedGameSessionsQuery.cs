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

    internal static async Task<CompletedSessionStart?> FindLatestStartAsync(
        BoardgameTrackerDbContext db, Guid gameId, Guid groupId, CancellationToken cancellationToken) {
        CompletedSessionStart[] starts = await db.GameSessions
            .Where(gameSession => gameSession.GameId == gameId && gameSession.GroupId == groupId && gameSession.Status == GameSessionStatus.Completed)
            .Select(gameSession => new CompletedSessionStart(gameSession.Id, gameSession.StartedAt))
            .ToArrayAsync(cancellationToken);

        // SQLite cannot order DateTimeOffset by instant. Compare only the projected starts in memory.
        return starts.OrderByDescending(session => session.StartedAt).ThenBy(session => session.Id).FirstOrDefault();
    }

    public async Task<IReadOnlyList<HistoryGameSession>> ListAsync(string? gameKey = null, Guid? groupId = null, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var sessions = await db.GameSessions
            .Where(gameSession => gameSession.Status == GameSessionStatus.Completed && (gameKey == null || gameSession.Game.Key == gameKey)
                && (groupId == null || gameSession.GroupId == groupId))
            .Select(gameSession => new {
                gameSession.Id, gameSession.Game.Key, GameName = gameSession.Game.Name, gameSession.GroupId, GroupName = gameSession.Group.Name,
                Timing = new GameSessionTiming(gameSession.StartedAt, gameSession.EndedAt, null, gameSession.PausedDuration, gameSession.AdministrationDuration),
                Players = gameSession.Players.Select(gameSessionPlayer => new { gameSessionPlayer.PlayerId, gameSessionPlayer.Player.Name, gameSessionPlayer.Placement, gameSessionPlayer.Order }).ToArray()
            }).ToListAsync(cancellationToken);
        // SQLite cannot translate DateTimeOffset ordering. Keep the minimal local projection
        // and sort it in memory; changing persisted timestamp types is not warranted here.
        return sessions
            .OrderByDescending(session => session.Timing.StartedAt)
            .ThenBy(session => session.Id)
            .Select(session => {
                HistoryPlayer[] players = session.Players
                    .OrderBy(player => player.Placement ?? int.MaxValue)
                    .ThenBy(player => player.Order)
                    .ThenBy(player => player.Name, StringComparer.CurrentCulture)
                    .Select(player => new HistoryPlayer(player.PlayerId, player.Name, player.Placement))
                    .ToArray();
                return new HistoryGameSession(session.Id, session.Key, session.GameName, session.GroupId, session.GroupName, session.Timing, players);
            }).ToArray();
    }
}

public sealed record HistoryPlayer(Guid PlayerId, string Name, int? Placement);
public sealed record HistoryGameSession(Guid GameSessionId, string GameKey, string GameName, Guid GroupId, string GroupName,
    GameSessionTiming Timing, IReadOnlyList<HistoryPlayer> Players);

internal sealed record CompletedSessionStart(Guid Id, DateTimeOffset StartedAt);
