namespace BoardgameTracker.Application.Settings.Navigation;

/// <summary>Identifies a main section in persisted preferences. The numeric values are independent of tab order.</summary>
public enum AppMainSection {
    Play = 1,
    History = 3,
    Settings = 4,
    Participants = 5
}

public static class AppMainSections {
    public static AppMainSection? FromStoredValue(int? value)
        => value switch {
        1 => AppMainSection.Play,
        3 => AppMainSection.History,
        4 => AppMainSection.Settings,
        5 => AppMainSection.Participants,
        _ => null
    };
}

public sealed record AppNavigationSettings(string? SelectedGameKey, AppMainSection? LastMainSection,
    Guid? LastGameSessionId, AppTheme Theme = AppTheme.Dark) {
    public static AppNavigationSettings Default { get; } = new(null, null, null);
}

/// <summary>
/// Stores the theme and navigation targets used at startup. The MAUI host maps the complete
/// snapshot to individual preference keys so Application can resolve a destination without Shell
/// or platform storage access.
/// </summary>
/// <remarks>Save a copy of the current settings when changing one target. Null targets clear their stored values.</remarks>
public interface IAppNavigationSettingsStore {
    AppNavigationSettings Get();
    void Save(AppNavigationSettings settings);
}
