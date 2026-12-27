using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames.GameSessions;

public sealed class ManualSessionQuery(IDbContextFactory<BoardgameTrackerDbContext> factory)
{
    public async Task<Guid?> FindOpenAsync(string gameKey, Guid groupId, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.ManualGameSessions
            .Where(row => row.Session.Game.Key == gameKey && row.Session.GroupId == groupId
                && (row.Session.Status == GameSessionStatus.Running || row.Session.Status == GameSessionStatus.Scoring))
            .Select(row => (Guid?)row.GameSessionId).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<ManualGameSession?> GetAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        await using BoardgameTrackerDbContext db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.ManualGameSessions
            .Include(row => row.Session).ThenInclude(session => session.Players).ThenInclude(player => player.Manual)
            .SingleOrDefaultAsync(row => row.GameSessionId == sessionId, cancellationToken);
    }
}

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
        GameSession session = await db.ManualGameSessions.AsTracking().IgnoreAutoIncludes()
            .Where(detail => detail.GameSessionId == id).Select(detail => detail.Session).SingleOrDefaultAsync(token)
            ?? throw new InvalidOperationException("The manual session does not exist.");
        if (session.Status is not (GameSessionStatus.Running or GameSessionStatus.Scoring))
            throw new InvalidOperationException("Only an open manual session can be changed here.");
        return session;
    }
}
