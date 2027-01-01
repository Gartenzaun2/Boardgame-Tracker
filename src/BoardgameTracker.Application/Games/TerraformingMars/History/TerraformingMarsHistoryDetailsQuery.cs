using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.History;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.TerraformingMars;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.TerraformingMars.History;

/// <summary>Counts recorded generations and resolves the historical plan even if it is no longer selectable.</summary>
public sealed class TerraformingMarsHistoryDetailsQuery(TerraformingMarsContent content, Func<int, string> formatGenerations) : IHistoryDetailsQuery {
    public bool Supports(string gameKey)
        => gameKey == TerraformingMarsGame.Key;

    public Task<Dictionary<Guid, HistoryDetails>> LoadAsync(BoardgameTrackerDbContext db, IQueryable<Guid> gameSessionIds, CancellationToken token)
        => db.Set<TerraformingMarsGameSession>().IgnoreAutoIncludes()
            .Where(tfmSession => gameSessionIds.Contains(tfmSession.GameSessionId))
            .Select(tfmSession => new { tfmSession.GameSessionId, tfmSession.Plan, GenerationCount = tfmSession.Generations.Count })
            .ToDictionaryAsync(tfmSession => tfmSession.GameSessionId, tfmSession => new HistoryDetails(
                PrimaryInformation: tfmSession.GenerationCount > 0 ? formatGenerations(tfmSession.GenerationCount) : null,
                SecondaryInformation: tfmSession.Plan == null ? null : content.Name(tfmSession.Plan)), token);
}
