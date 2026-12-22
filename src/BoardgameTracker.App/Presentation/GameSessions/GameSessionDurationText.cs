using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Presentation.GameSessions;

internal static class GameSessionDurationText {
    public static string Format(TimeSpan duration) {
        int minutes = (int)duration.TotalMinutes;
        return minutes >= 60
            ? string.Format(AppResources.DurationHoursFormat, minutes / 60, minutes % 60)
            : string.Format(AppResources.DurationMinutesFormat, minutes);
    }
}
