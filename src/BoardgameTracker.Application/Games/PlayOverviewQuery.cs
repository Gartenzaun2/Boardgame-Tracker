using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games;

/// <summary>Orders enabled games by open play and most recent start, including games that have never been played.</summary>
public sealed class PlayOverviewQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly GamesQuery _gamesQuery;

    public PlayOverviewQuery(IDbContextFactory<BoardgameTrackerDbContext> factory, GamesQuery gamesQuery) {
        _contextFactory = factory;
        _gamesQuery = gamesQuery;
    }

    public async Task<string?> GetSingleOpenGameKeyAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        string[] keys = await (from session in db.GameSessions
                              let game = session.Game
                              where GameSessionStatusSets.Open.Contains(session.Status)
                              select game.Key).Distinct().Take(2).ToArrayAsync(cancellationToken);
        return keys.Length == 1 ? keys[0] : null;
    }

    public async Task<IReadOnlyList<PlayGame>> ListAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        IReadOnlyList<GameInfo> games = await _gamesQuery.ReadGamesAsync(db, null, cancellationToken);

        // SQLite cannot aggregate DateTimeOffset with the required offset semantics.
        var starts = await db.GameSessions.Select(gameSession => new { gameSession.GameId, gameSession.StartedAt }).ToArrayAsync(cancellationToken);
        ILookup<Guid, DateTimeOffset?> startsByGameId = starts.ToLookup(row => row.GameId, row => (DateTimeOffset?)row.StartedAt);
        return games.Where(game => game.IsEnabled)
            .Select(game => new PlayGame(game.Game, game.HasOpenSessions, startsByGameId[game.Game.Id].Max()))
            .OrderByDescending(game => game.HasOpenSession).ThenByDescending(game => game.LastStartedAt).ThenBy(game => game.Game.Key, StringComparer.Ordinal).ToArray();
    }
}

public sealed record PlayGame(Game Game, bool HasOpenSession, DateTimeOffset? LastStartedAt);
