using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.App.Navigation;

/// <summary>Routes group and game selections through the owning module so shared pages need no game-specific route names.</summary>
public interface IGameSessionNavigationHandler {
    bool CanHandle(string gameKey);
    Task OpenGameSessionAsync(Guid gameSessionId);
    Task OpenGroupAsync(string gameKey, Guid groupId, Guid? openGameSessionId, GameSessionStatus? openGameSessionStatus);
}
