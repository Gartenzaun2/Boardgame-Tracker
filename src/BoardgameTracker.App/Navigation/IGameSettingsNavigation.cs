namespace BoardgameTracker.App.Navigation;

/// <summary>A module resolves settings for its fixed identity or dynamic key namespace.</summary>
public interface IGameSettingsNavigation {
    bool CanHandle(string gameKey);

    /// <summary>Optional localized game type label. Null leaves the settings row without a secondary label.</summary>
    string? KindText => null;
    Task OpenAsync(string gameKey);
}

/// <summary>Both settings entry points resolve the registered editor from the current game key.</summary>
public static class GameSettingsNavigation {
    public static async Task<bool> TryOpenAsync(this IEnumerable<IGameSettingsNavigation> handlers, string gameKey) {
        IGameSettingsNavigation? handler = handlers.SingleOrDefault(entry => entry.CanHandle(gameKey));
        if (handler == null)
            return false;

        await handler.OpenAsync(gameKey);
        return true;
    }
}
