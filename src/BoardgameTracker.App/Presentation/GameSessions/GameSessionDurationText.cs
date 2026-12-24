using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Presentation.GameSessions;

internal static class GameSessionDurationText {
    public static string Format(TimeSpan duration) {
        long minutes = duration.Ticks / TimeSpan.TicksPerMinute;
        return $"{minutes / 60}:{minutes % 60:00}";
    }

    public static string Administration(TimeSpan? duration)
        => duration is TimeSpan value && value > TimeSpan.Zero
            ? string.Format(AppResources.AdministrationFormat, Format(value)) : string.Empty;
}
