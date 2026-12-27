using BoardgameTracker.Core.Games;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games;

/// <summary>Checks for open games before writing a local opt-out so an unfinished game remains reachable.</summary>
public sealed class SetGameEnabledUseCase {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly IGameEnabledStore _gameEnabledStore;

    public SetGameEnabledUseCase(IDbContextFactory<BoardgameTrackerDbContext> factory, IGameEnabledStore store) {
        _contextFactory = factory;
        _gameEnabledStore = store;
    }

    public async Task<GameInfo> SetEnabledAsync(string gameKey, bool enabled, CancellationToken cancellationToken = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameKey);
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        // Keep the current session check protected through the preference write.
        // This transaction only reads SQLite; disposing it makes no database changes.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        Game? game = await db.Games.SingleOrDefaultAsync(game => game.Key == gameKey, cancellationToken);
        if (game is null)
            throw new InvalidOperationException("The game does not exist.");
        bool hasOpenSessions = await db.GameSessions.AnyAsync(session => session.GameId == game.Id
            && GameSessionStatusSets.Open.Contains(session.Status), cancellationToken);
        if (!enabled && hasOpenSessions)
            throw new GameEnablementBlockedException();
        _gameEnabledStore.SetEnabled(gameKey, enabled);
        return new(game, enabled || hasOpenSessions, hasOpenSessions);
    }
}

public sealed class GameEnablementBlockedException() : InvalidOperationException("A game with an open session cannot be disabled.");
