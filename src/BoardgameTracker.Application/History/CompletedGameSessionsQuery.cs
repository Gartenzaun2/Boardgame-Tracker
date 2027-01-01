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
                gameSession.Id, gameSession.Game.Key, gameSession.Game.BadgeText, GameName = gameSession.Game.Name,
                gameSession.GroupId, GroupName = gameSession.Group.Name,
                Timing = new GameSessionTiming(gameSession.StartedAt, gameSession.EndedAt, null, gameSession.PausedDuration, gameSession.AdministrationDuration),
                Players = gameSession.Players.Select(sessionPlayer => new {
                    sessionPlayer.PlayerId, sessionPlayer.Player.Name, sessionPlayer.Placement, sessionPlayer.Order, sessionPlayer.Points
                }).ToArray()
            }).ToListAsync(cancellationToken);

        // Reuse the filtered subquery instead of issuing a detail request per card or sending an unbounded ID list.
        Dictionary<Guid, HistoryDetails> details = [];
        HashSet<string> keys = sessions.Select(session => session.Key).ToHashSet();
        IQueryable<Guid> gameSessionIds = completed.Select(gameSession => gameSession.Id);
        foreach (IHistoryDetailsQuery query in _details.Where(query => keys.Any(query.Supports))) {
            Dictionary<Guid, HistoryDetails> moduleDetails = await query.LoadAsync(db, gameSessionIds, cancellationToken);
            foreach ((Guid id, HistoryDetails value) in moduleDetails)
                details.Add(id, value);
        }

        // SQLite cannot translate DateTimeOffset ordering. Keep the minimal local projection
        // and sort it in memory; changing persisted timestamp types is not warranted here.
        return sessions
            .OrderByDescending(session => session.Timing.StartedAt)
            .ThenBy(session => session.Id)
            .Select(session => {
                HistoryDetails detail = details.GetValueOrDefault(session.Id) ?? new();
                HistoryPlayer[] players = HistoryPlayer.InResultOrder(session.Players.Select(sessionPlayer =>
                    new HistoryPlayer(sessionPlayer.PlayerId, sessionPlayer.Name, sessionPlayer.Placement,
                        detail.CalculatedPoints?.GetValueOrDefault(sessionPlayer.PlayerId) ?? sessionPlayer.Points, sessionPlayer.Order)));
                return new HistoryGameSession(session.Id, session.Key, session.GameName, session.GroupId, session.GroupName, session.Timing, players, session.BadgeText, detail);
            }).ToArray();
    }
}

public sealed record HistoryPlayer(Guid PlayerId, string Name, int? Placement, int? Points = null, int? StartingOrder = null) {
    /// <summary>
    /// Places recorded winners and ranks first. History keeps the original seats within a rank
    /// or among unranked participants. Previews omit seats, so names decide those groups.
    /// </summary>
    public static HistoryPlayer[] InResultOrder(IEnumerable<HistoryPlayer> players)
        => players.OrderBy(player => player.Placement ?? int.MaxValue)
            .ThenBy(player => player.StartingOrder)
            .ThenBy(player => player.Name, StringComparer.CurrentCulture)
            .ToArray();
}

public sealed record HistoryGameSession(Guid GameSessionId, string GameKey, string GameName, Guid GroupId, string GroupName,
    GameSessionTiming Timing, IReadOnlyList<HistoryPlayer> Players, string BadgeText, HistoryDetails Details);

/// <summary>Optional module data for one completed session. The shared card owns ordering, formatting and navigation.</summary>
/// <remarks>
/// Use the stored result form even if every player finished first. Only include facts known
/// for this session. Missing values leave no placeholder, separator or empty detail row.
/// </remarks>
/// <param name="WinnersOnly">Distinguishes winner selection from a full ranking with tied first places.</param>
/// <param name="CooperativeWon">The recorded team outcome, or null for a game without one.</param>
/// <param name="SharedPoints">A team score, including zero, when recorded.</param>
/// <param name="PrimaryInformation">First short, localized fact on the optional detail line.</param>
/// <param name="SecondaryInformation">A second fact that can also stand alone.</param>
/// <param name="TrophyDescription">Localized meaning of the trophy for the displayed information. Null hides it.</param>
/// <param name="CalculatedPoints">Display scores by player ID derived from historical inputs. Missing scores fall back to stored points.</param>
public sealed record HistoryDetails(bool WinnersOnly = false, bool? CooperativeWon = null, int? SharedPoints = null,
    string? PrimaryInformation = null, string? SecondaryInformation = null, string? TrophyDescription = null,
    IReadOnlyDictionary<Guid, int?>? CalculatedPoints = null) {
    public bool ShowTrophy => !string.IsNullOrWhiteSpace(TrophyDescription);
}

/// <summary>
/// Register one implementation in the game module when the shared participants, ranks and
/// points do not fully describe a result or the module contributes additional information.
/// </summary>
public interface IHistoryDetailsQuery {
    /// <summary>The history calls this module once per list load if any returned game key matches.</summary>
    bool Supports(string gameKey);

    /// <summary>Projects the module's historical data in bulk to avoid a database round trip for every card.</summary>
    /// <param name="db">The list query's context. The caller owns its lifetime.</param>
    /// <param name="gameSessionIds">All completed sessions matching the game and group filters, possibly across modules.
    /// Restrict the module's tables with this subquery before materializing results.</param>
    /// <param name="token">Cancels the list load.</param>
    /// <returns>One entry per supported session with known details. Omitted sessions use only the shared data.</returns>
    Task<Dictionary<Guid, HistoryDetails>> LoadAsync(BoardgameTrackerDbContext db, IQueryable<Guid> gameSessionIds, CancellationToken token);
}

internal sealed record CompletedSessionStart(Guid Id, DateTimeOffset StartedAt);
