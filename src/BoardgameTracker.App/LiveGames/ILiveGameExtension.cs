using BoardgameTracker.Application.GameSessions;

namespace BoardgameTracker.App.LiveGames;

/// <summary>
/// Supplies optional public lock-screen content for a registered game. The host routes the single
/// module button back to the same module without requiring a running page or a native game widget.
/// </summary>
public interface ILiveGameExtension {
    bool CanHandle(string gameKey);

    /// <returns>Null for the standard display, including when the session snapshot is obsolete.</returns>
    Task<LiveGameContent?> GetContentAsync(RunningGameSession gameSession);

    /// <summary>Revalidates the persisted state and returns true only for an accepted change.</summary>
    Task<bool> HandleActionAsync(LiveGameReference reference);
}
