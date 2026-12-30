using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.App.LiveGames;

/// <summary>Call on the UI thread after database initialization and Shell creation.</summary>
public sealed class LiveGameNavigation(GameSessionsQuery query, IEnumerable<IGameSessionResumeHandler> handlers,
    LiveGameCoordinator coordinator) {
    public async Task<bool> OpenAsync(AppShell shell, Guid gameSessionId) {
        if (gameSessionId == Guid.Empty)
            return false;

        OpenGameSession? session = await query.GetOpenAsync(gameSessionId);
        if (session is not { Status: GameSessionStatus.Running })
            return false;
        IGameSessionResumeHandler? handler = handlers.FirstOrDefault(candidate => candidate.CanHandle(session.GameKey));
        if (handler == null)
            return false;
        await handler.ResumeAsync(shell, session);
        await coordinator.SelectAsync(gameSessionId);
        return true;
    }
}
