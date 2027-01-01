using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.History;

/// <summary>Builds history rows from recorded results and current player and group names.</summary>
public sealed class CompletedGameSessionsQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    private readonly IEnumerable<IHistoryDetailsQuery> _details;

    public CompletedGameSessionsQuery(IDbContextFactory<BoardgameTrackerDbContext> factory, IEnumerable<IHistoryDetailsQuery>? details = null) {
        _details = details ?? [];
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
        IQueryable<GameSession> completed = db.GameSessions
            .Where(gameSession => gameSession.Status == GameSessionStatus.Completed && (gameKey == null || gameSession.Game.Key == gameKey)
                && (groupId == null || gameSession.GroupId == groupId));
        var sessions = await completed
            .Select(gameSession => new {
                gameSession.Id, gameSession.Game.Key, gameSession.Game.BadgeText, GameName = gameSession.Game.Name, gameSession.GroupId, GroupName = gameSession.Group.Name,
                Timing = new GameSessionTiming(gameSession.StartedAt, gameSession.EndedAt, null, gameSession.PausedDuration, gameSession.AdministrationDuration),
                Players = gameSession.Players.Select(gameSessionPlayer => new { gameSessionPlayer.PlayerId, gameSessionPlayer.Player.Name, gameSessionPlayer.Placement, gameSessionPlayer.Order, gameSessionPlayer.Points }).ToArray()
            }).ToListAsync(cancellationToken);
        // Reuse the filtered subquery instead of issuing a detail request per card or sending an unbounded ID list.
        Dictionary<Guid, HistoryDetails> details = [];
        HashSet<string> keys = sessions.Select(session => session.Key).ToHashSet();
        foreach (IHistoryDetailsQuery query in _details.Where(query => keys.Any(query.Supports))) {
            foreach ((Guid id, HistoryDetails value) in await query.LoadAsync(db, completed.Select(session => session.Id), cancellationToken))
                details.Add(id, value);
        }

        // SQLite cannot translate DateTimeOffset ordering. Keep the minimal local projection
        // and sort it in memory; changing persisted timestamp types is not warranted here.
        return sessions
            .OrderByDescending(session => session.Timing.StartedAt)
            .ThenBy(session => session.Id)
            .Select(session => {
                HistoryDetails detail = details.GetValueOrDefault(session.Id) ?? new();
                HistoryPlayer[] players = session.Players
                    .OrderBy(player => player.Placement ?? int.MaxValue)
                    .ThenBy(player => player.Order)
                    .ThenBy(player => player.Name, StringComparer.CurrentCulture)
                    .Select(player => new HistoryPlayer(player.PlayerId, player.Name, player.Placement,
                        detail.CalculatedPoints?.GetValueOrDefault(player.PlayerId) ?? player.Points))
                    .ToArray();
                return new HistoryGameSession(session.Id, session.Key, session.GameName, session.GroupId, session.GroupName, session.Timing, players, session.BadgeText, detail);
            }).ToArray();
    }
}

public sealed record HistoryPlayer(Guid PlayerId, string Name, int? Placement, int? Points = null);
public sealed record HistoryGameSession(Guid GameSessionId, string GameKey, string GameName, Guid GroupId, string GroupName,
    GameSessionTiming Timing, IReadOnlyList<HistoryPlayer> Players, string BadgeText, HistoryDetails Details);

public sealed record HistoryDetails(bool WinnersOnly = false, bool? CooperativeWon = null, int? SharedPoints = null,
    string? First = null, string? Second = null, bool ShowTrophy = false, IReadOnlyDictionary<Guid, int?>? CalculatedPoints = null);

public interface IHistoryDetailsQuery {
    bool Supports(string gameKey);
    Task<Dictionary<Guid, HistoryDetails>> LoadAsync(BoardgameTrackerDbContext db, IQueryable<Guid> sessionIds, CancellationToken token);
}

internal sealed record CompletedSessionStart(Guid Id, DateTimeOffset StartedAt);
