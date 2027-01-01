using BoardgameTracker.Application.History;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.History;

/// <summary>Reads the saved result mode because shared first places alone cannot distinguish winners from a full ranking.</summary>
public sealed class ManualHistoryDetailsQuery : IHistoryDetailsQuery {
    public bool Supports(string gameKey)
        => ManualGame.MatchesKey(gameKey);

    public Task<Dictionary<Guid, HistoryDetails>> LoadAsync(BoardgameTrackerDbContext db, IQueryable<Guid> gameSessionIds, CancellationToken token)
        => db.ManualGameSessions.Where(manualSession => gameSessionIds.Contains(manualSession.GameSessionId))
            .Select(manualSession => new {
                manualSession.GameSessionId, manualSession.ScoringRulesSnapshot.ResultMode,
                manualSession.CooperativeWon, manualSession.SharedPoints
            })
            .ToDictionaryAsync(manualSession => manualSession.GameSessionId, manualSession => new HistoryDetails(
                manualSession.ResultMode == ManualResultMode.Winner, manualSession.CooperativeWon, manualSession.SharedPoints), token);
}
