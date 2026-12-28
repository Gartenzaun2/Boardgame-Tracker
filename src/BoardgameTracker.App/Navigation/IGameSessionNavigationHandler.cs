using BoardgameTracker.Application.GameSessions;

namespace BoardgameTracker.App.Navigation;

/// <summary>Routes group and game selections through the owning module so shared pages need no game-specific route names.</summary>
public interface IGameSessionNavigationHandler {
    bool CanHandle(string gameKey);
    Task OpenGameSessionAsync(Guid gameSessionId, bool fromPreparation = false);
    /// <summary>A null target requests preparation. Otherwise route the supplied game session to its current stage.</summary>
    Task OpenGroupAsync(string gameKey, Guid groupId, OpenGameSession? openGameSession);
}
