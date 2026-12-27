using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games;

/// <summary>Reads shared game metadata and effective enablement for settings and regular game selections.</summary>
public sealed class GamesQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly IGameEnabledStore _enabledStore;

    public GamesQuery(IDbContextFactory<BoardgameTrackerDbContext> factory, IGameEnabledStore enabledStore) {
        _contextFactory = factory;
        _enabledStore = enabledStore;
    }

    public Task<IReadOnlyList<GameInfo>> GetAllAsync(CancellationToken cancellationToken = default)
        => ReadGamesAsync(null, cancellationToken);

    public async Task<IReadOnlyList<GameInfo>> GetEnabledAsync(CancellationToken cancellationToken = default)
        => (await GetAllAsync(cancellationToken)).Where(game => game.IsEnabled).ToArray();

    public async Task<GameInfo> GetAsync(string gameKey, CancellationToken cancellationToken = default)
        => (await ReadGamesAsync(gameKey, cancellationToken)).Single(game => game.Game.Key == gameKey);

    private async Task<IReadOnlyList<GameInfo>> ReadGamesAsync(string? gameKey, CancellationToken cancellationToken) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await ReadGamesAsync(db, gameKey, cancellationToken);
    }

    internal async Task<IReadOnlyList<GameInfo>> ReadGamesAsync(BoardgameTrackerDbContext db, string? gameKey, CancellationToken cancellationToken) {
        var games = await db.Games.Where(game => gameKey == null || game.Key == gameKey).OrderBy(game => game.Key)
            .Select(game => new {
                Game = game,
                HasOpenSessions = db.GameSessions.Any(session => session.GameId == game.Id
                    && GameSessionStatusSets.Open.Contains(session.Status))
            }).ToArrayAsync(cancellationToken);

        // An open session stays reachable even if an opt-out predates its start.
        return games.Select(game => new GameInfo(game.Game,
            game.HasOpenSessions || _enabledStore.IsEnabled(game.Game.Key), game.HasOpenSessions)).ToArray();
    }
}

public sealed record GameInfo(Game Game, bool IsEnabled, bool HasOpenSessions);
