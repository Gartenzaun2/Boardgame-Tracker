using BoardgameTracker.Application.GameSessions;

namespace BoardgameTracker.App.Navigation;

/// <summary>Restores an open game and its return destination on the supplied Shell during startup.</summary>
public interface IGameSessionResumeHandler {
    bool CanHandle(string gameKey);

    Task ResumeAsync(AppShell shell, OpenGameSession gameSession);
}
