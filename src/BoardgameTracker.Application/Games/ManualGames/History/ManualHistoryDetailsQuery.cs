using BoardgameTracker.Application.History;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.History;

public sealed class ManualHistoryDetailsQuery : IHistoryDetailsQuery {
    public bool Supports(string gameKey)
        => ManualGame.MatchesKey(gameKey);

    public Task<Dictionary<Guid, HistoryDetails>> LoadAsync(BoardgameTrackerDbContext db, IQueryable<Guid> sessionIds, CancellationToken token)
        => db.ManualGameSessions.Where(session => sessionIds.Contains(session.GameSessionId))
            .Select(session => new { session.GameSessionId, session.ScoringRulesSnapshot.ResultMode, session.CooperativeWon, session.SharedPoints })
            .ToDictionaryAsync(session => session.GameSessionId, session => new HistoryDetails(
                session.ResultMode == ManualResultMode.Winner, session.CooperativeWon, session.SharedPoints), token);
}
