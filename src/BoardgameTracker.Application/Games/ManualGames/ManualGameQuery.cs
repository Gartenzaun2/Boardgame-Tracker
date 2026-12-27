using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames;

/// <summary>Loads the editor configuration with deletion, player limit and enablement constraints.</summary>
public sealed class ManualGameQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly IGameEnabledStore _enabledStore;

    public ManualGameQuery(IDbContextFactory<BoardgameTrackerDbContext> factory, IGameEnabledStore enabledStore) {
        _contextFactory = factory;
        _enabledStore = enabledStore;
    }

    public async Task<ManualGameDetails?> GetEditDetailsAsync(string gameKey, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.ManualGames.Where(manual => manual.Game.Key == gameKey)
            .Select(manual => new {
                Configuration = manual,
                HasGameSessions = db.GameSessions.Any(gameSession => gameSession.GameId == manual.GameId),
                HasOpenGameSessions = db.GameSessions.Any(gameSession => gameSession.GameId == manual.GameId
                    && GameSessionStatusSets.Open.Contains(gameSession.Status))
            }).SingleOrDefaultAsync(cancellationToken);
        if (row == null)
            return null;

        bool isEnabled = row.HasOpenGameSessions || _enabledStore.IsEnabled(gameKey);
        return new(row.Configuration, row.HasGameSessions, row.HasOpenGameSessions, isEnabled);
    }
}

public sealed record ManualGameDetails(ManualGame Configuration, bool HasGameSessions, bool HasOpenGameSessions, bool IsEnabled);
