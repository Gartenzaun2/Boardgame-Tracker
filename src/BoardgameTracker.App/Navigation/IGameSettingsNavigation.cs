namespace BoardgameTracker.App.Navigation;

/// <summary>A module resolves settings for its fixed identity or dynamic key namespace.</summary>
public interface IGameSettingsNavigation {
    bool CanHandle(string gameKey);

    /// <summary>Optional localized game type label. Null leaves the settings row without a secondary label.</summary>
    string? KindText => null;
    Task OpenAsync(string gameKey);
}
