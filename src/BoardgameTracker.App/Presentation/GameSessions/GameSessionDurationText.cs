using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.App.Presentation.GameSessions;

internal static class GameSessionDurationText {
    public static string Scoring(GameSessionTiming timing)
        => timing.EndedAt is DateTimeOffset end
            ? string.Format(AppResources.HeaderDurationFormat, Format(timing.GetNetDuration(end)))
            : string.Empty;

    public static string Format(TimeSpan duration) {
        long minutes = WholeMinutes(duration);
        return string.Format(AppResources.CompactDurationFormat, minutes / 60, minutes % 60);
    }

    public static string FormatExpanded(TimeSpan duration) {
        long totalMinutes = WholeMinutes(duration);
        long hours = totalMinutes / 60;
        long minutes = totalMinutes % 60;
        string minuteText = string.Format(minutes == 1 ? AppResources.DurationMinuteFormat : AppResources.DurationMinutesFormat, minutes);
        if (hours == 0)
            return minuteText;

        string hourText = string.Format(hours == 1 ? AppResources.DurationHourFormat : AppResources.DurationHoursFormat, hours);
        return minutes == 0 ? hourText : string.Format(AppResources.ExpandedDurationFormat, hourText, minuteText);
    }

    public static string Administration(TimeSpan? duration)
        => duration is TimeSpan value && value > TimeSpan.Zero
            ? string.Format(AppResources.AdministrationFormat, Format(value)) : string.Empty;

    internal static long WholeMinutes(TimeSpan duration)
        => duration.Ticks / TimeSpan.TicksPerMinute;
}
