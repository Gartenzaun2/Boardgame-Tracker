using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.GameSessions;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Settings.Navigation;

/// <summary>Routes an empty installation to player creation and checks that a remembered game can still be resumed.</summary>
public sealed class StartupNavigationQuery {
    private readonly IDbContextFactory<BoardgameTrackerDbContext> _contextFactory;

    public StartupNavigationQuery(IDbContextFactory<BoardgameTrackerDbContext> factory) {
        _contextFactory = factory;
    }

    public async Task<StartupNavigation> ResolveAsync(AppNavigationSettings settings, CancellationToken cancellationToken = default) {
        await using BoardgameTrackerDbContext db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        if (!await db.Players.AnyAsync(cancellationToken))
            return new(AppMainSection.Participants, null);
        OpenGameSession? resume = null;
        if (settings.LastGameSessionId is Guid gameSessionId)
            resume = await GameSessionsQuery.GetOpenAsync(db, gameSessionId, cancellationToken);

        return new(AppMainSections.FromStoredValue((int?)settings.LastMainSection) ?? AppMainSection.Play, resume);
    }
}

public sealed record StartupNavigation(AppMainSection Section, OpenGameSession? Resume);
