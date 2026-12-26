using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

public sealed class ManualRunningGameSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> factory)
{
    public async Task<Guid?> FindOpenAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.ManualGameSessions
            .Where(row => row.Session.Game.Key == gameKey && row.Session.GroupId == groupId
                && (row.Session.Status == GameSessionStatus.Running || row.Session.Status == GameSessionStatus.Scoring))
            .Select(row => (Guid?)row.GameSessionId).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ManualRunningData?> GetAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        ManualGameSession? detail = await db.ManualGameSessions.Include(row => row.Session)
            .SingleOrDefaultAsync(row => row.GameSessionId == sessionId, cancellationToken);
        return detail is null ? null : ToRunningData(detail);
    }

    internal static ManualRunningData ToRunningData(ManualGameSession detail)
    {
        GameSession session = detail.Session;
        return new(session.Id, session.Game, session.Group, session.Status, session.GetTiming(),
            detail.ScoringRulesSnapshot, session.Players.OrderBy(player => player.Order)
                .ThenBy(player => player.Player.Name, StringComparer.CurrentCulture).ToArray());
    }
}

public sealed record ManualRunningData(Guid SessionId, Game Game, Group Group,
    GameSessionStatus Status, GameSessionTiming Timing, ScoringRulesSnapshot ScoringRules,
    IReadOnlyList<GameSessionPlayer> Players);

public sealed class ManualRunningGameSessionUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory)
{
    public async Task<GameSessionTiming> BeginScoringAsync(Guid sessionId, DateTimeOffset endedAt, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        GameSession session = await GetOpenAsync(db, sessionId, cancellationToken);
        if (session.Status == GameSessionStatus.Running)
        {
            session.BeginScoring(endedAt);
            await db.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return session.GetTiming();
    }

    public async Task DiscardAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        GameSession session = await GetOpenAsync(db, sessionId, cancellationToken);
        db.GameSessions.Remove(session);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<GameSession> GetOpenAsync(BoardgameTrackerDbContext db, Guid id, CancellationToken token)
    {
        if (!await db.ManualGameSessions.AnyAsync(session => session.GameSessionId == id, token))
            throw new InvalidOperationException("The manual session does not exist.");
        GameSession session = await db.GameSessions.AsTracking().IgnoreAutoIncludes().SingleAsync(session => session.Id == id, token);
        if (session.Status is not (GameSessionStatus.Running or GameSessionStatus.Scoring))
            throw new InvalidOperationException("Only an open manual session can be changed here.");
        return session;
    }
}
