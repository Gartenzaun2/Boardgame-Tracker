using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.History;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.History;

public sealed class TerraformingMarsHistoryDetailsQuery(TerraformingMarsContent content, Func<int, string> formatGenerations) : IHistoryDetailsQuery {
    public bool Supports(string gameKey)
        => gameKey == TerraformingMarsGame.Key;

    public Task<Dictionary<Guid, HistoryDetails>> LoadAsync(BoardgameTrackerDbContext db, IQueryable<Guid> sessionIds, CancellationToken token)
        => db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes()
            .Where(session => sessionIds.Contains(session.GameSessionId))
            .Select(session => new { session.GameSessionId, session.Plan, Count = session.Generations.Count })
            .ToDictionaryAsync(session => session.GameSessionId, session => new HistoryDetails(
                First: session.Count > 0 ? formatGenerations(session.Count) : null,
                Second: session.Plan == null ? null : content.Name(session.Plan)), token);
}
