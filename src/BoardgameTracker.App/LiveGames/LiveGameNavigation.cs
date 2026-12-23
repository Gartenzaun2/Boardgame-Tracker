using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.App.LiveGames;

/// <summary>Call on the UI thread after database initialization and Shell creation.</summary>
public sealed class LiveGameNavigation(OpenGameSessionQuery query, IEnumerable<IGameSessionResumeHandler> handlers,
    LiveGameCoordinator coordinator) {
    public async Task<bool> OpenAsync(AppShell shell, Guid id) {
        if (id == Guid.Empty || await query.GetAsync(id) is not { Status: GameSessionStatus.Running } session)
            return false;
        IGameSessionResumeHandler? handler = handlers.FirstOrDefault(candidate => candidate.CanHandle(session.GameKey));
        if (handler is null)
            return false;
        await handler.ResumeAsync(shell, session);
        await coordinator.SelectAsync(id);
        return true;
    }
}
