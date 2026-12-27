using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Games.ManualGames;

/// <summary>Loads the editor configuration with deletion, player limit and activation constraints.</summary>
public sealed class ManualGameQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;
    private readonly IGameEnabledStore _enabledStore;

    public ManualGameQuery(IDbContextFactory<BoardgameTrackerDbContext> factory, IGameEnabledStore enabledStore) {
        _contextFactory = factory;
        _enabledStore = enabledStore;
    }

    public async Task<ManualGameDetails?> GetAsync(string gameKey, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var row = await db.ManualGames.Where(manual => manual.Game.Key == gameKey)
            .Select(manual => new {
                Configuration = manual,
                HasSessions = db.GameSessions.Any(session => session.GameId == manual.GameId),
                HasOpenSessions = db.GameSessions.Any(session => session.GameId == manual.GameId
                    && GameSessionStatusSets.Open.Contains(session.Status))
            }).SingleOrDefaultAsync(cancellationToken);
        return row is null ? null : new(row.Configuration, row.HasSessions, row.HasOpenSessions,
            row.HasOpenSessions || _enabledStore.IsEnabled(gameKey));
    }
}

public sealed record ManualGameDetails(ManualGame Configuration, bool HasSessions, bool HasOpenSessions, bool IsEnabled);
