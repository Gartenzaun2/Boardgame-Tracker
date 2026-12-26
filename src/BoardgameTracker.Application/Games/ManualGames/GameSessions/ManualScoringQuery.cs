using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

public sealed record ManualScoringData(ManualRunningData Session, IReadOnlyList<ManualScoreInput> Values, bool? CooperativeWon = null, int? SharedPoints = null);

public sealed class ManualScoringQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
    public async Task<ManualScoringData?> GetAsync(Guid sessionId, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        ManualGameSession? detail = await db.ManualGameSessions
            .Include(row => row.Session).ThenInclude(session => session.Players).ThenInclude(player => player.Manual)
            .SingleOrDefaultAsync(row => row.GameSessionId == sessionId, cancellationToken);
        if (detail is null)
            return null;

        ManualRunningData session = ManualRunningGameSessionQuery.ToRunningData(detail);
        return new(session, session.Players.Select(player =>
            new ManualScoreInput(player.PlayerId, player.Manual?.Points, player.Placement)).ToArray(),
            detail.CooperativeWon, detail.SharedPoints);
    }
}
