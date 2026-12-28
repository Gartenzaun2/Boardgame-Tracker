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

    public Task<IReadOnlyList<GameEnablement>> ListAsync(CancellationToken cancellationToken = default)
        => ReadEnablementAsync(null, cancellationToken);

    public async Task<IReadOnlyList<GameEnablement>> ListEnabledAsync(CancellationToken cancellationToken = default)
        => (await ListAsync(cancellationToken)).Where(game => game.IsEnabled).ToArray();

    public async Task<GameEnablement> GetByKeyAsync(string gameKey, CancellationToken cancellationToken = default)
        => await FindByKeyAsync(gameKey, cancellationToken) ?? throw new InvalidOperationException("The selected game is no longer available.");

    public async Task<GameEnablement?> FindByKeyAsync(string gameKey, CancellationToken cancellationToken = default)
        => (await ReadEnablementAsync(gameKey, cancellationToken)).SingleOrDefault(game => game.Game.Key == gameKey);

    /// <summary>Several open game sessions still identify a single target if they belong to the same game.</summary>
    public async Task<string?> GetSingleGameKeyWithOpenGameSessionsAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        string[] gameKeys = await db.GameSessions
            .Where(gameSession => GameSessionStatusSets.Open.Contains(gameSession.Status))
            .Select(gameSession => gameSession.Game.Key)
            .Distinct().Take(2).ToArrayAsync(cancellationToken);

        return gameKeys.Length == 1 ? gameKeys[0] : null;
    }

    /// <summary>Prioritizes open game sessions, then recent starts. Games without a start remain selectable.</summary>
    public async Task<IReadOnlyList<GameSelectionOverview>> ListEnabledForSelectionAsync(CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        IReadOnlyList<GameEnablement> games = await ReadEnablementAsync(db, null, cancellationToken);

        // Compare DateTimeOffset values in memory because SQLite cannot aggregate them by instant.
        var starts = await db.GameSessions
            .Select(gameSession => new { gameSession.GameId, gameSession.StartedAt })
            .ToArrayAsync(cancellationToken);
        Dictionary<Guid, DateTimeOffset?> lastStartedAtByGameId = starts
            .GroupBy(start => start.GameId)
            .ToDictionary(group => group.Key, group => group.Max(start => (DateTimeOffset?)start.StartedAt));

        return games.Where(game => game.IsEnabled)
            .Select(game => new GameSelectionOverview(game.Game, game.HasOpenGameSessions, lastStartedAtByGameId.GetValueOrDefault(game.Game.Id)))
            .OrderByDescending(game => game.HasOpenGameSessions)
            .ThenByDescending(game => game.LastStartedAt)
            .ThenBy(game => game.Game.Key, StringComparer.Ordinal)
            .ToArray();
    }

    private async Task<IReadOnlyList<GameEnablement>> ReadEnablementAsync(string? gameKey, CancellationToken cancellationToken) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await ReadEnablementAsync(db, gameKey, cancellationToken);
    }

    private async Task<IReadOnlyList<GameEnablement>> ReadEnablementAsync(BoardgameTrackerDbContext db, string? gameKey, CancellationToken cancellationToken) {
        var games = await db.Games
            .Where(game => gameKey == null || game.Key == gameKey)
            .OrderBy(game => game.Key)
            .Select(game => new {
                Game = game,
                HasOpenGameSessions = db.GameSessions.Any(gameSession => gameSession.GameId == game.Id
                    && GameSessionStatusSets.Open.Contains(gameSession.Status))
            }).ToArrayAsync(cancellationToken);

        // An open game session stays reachable even if an opt-out predates its start.
        return games.Select(game => {
            bool isEnabled = game.HasOpenGameSessions || _enabledStore.IsEnabled(game.Game.Key);
            return new GameEnablement(game.Game, isEnabled, game.HasOpenGameSessions);
        }).ToArray();
    }
}

public sealed record GameEnablement(Game Game, bool IsEnabled, bool HasOpenGameSessions);
public sealed record GameSelectionOverview(Game Game, bool HasOpenGameSessions, DateTimeOffset? LastStartedAt);
