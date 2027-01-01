using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Presentation.GameSessions;

public sealed record SessionTimeSection(string Label, TimeSpan Duration, string? ColorResource = null,
    string? ShortLabel = null, string? Icon = null, string? Explanation = null);

internal enum SessionTimeBreakdownLayout {
    Hidden,
    FullWidthBars,
    CompactRows
}

/// <summary>Presentation data supplied by a game module, in display order.</summary>
public sealed record SessionTimeBreakdown(string Heading, IReadOnlyList<SessionTimeSection> Sections) {
    internal SessionTimeBreakdownLayout Layout => Sections.Count switch {
        < 2 => SessionTimeBreakdownLayout.Hidden,
        < 4 => SessionTimeBreakdownLayout.FullWidthBars,
        _ => SessionTimeBreakdownLayout.CompactRows
    };

    /// <summary>Splits the completed session into administration and play without subtracting pauses twice.</summary>
    /// <remarks>
    /// Net duration already includes administration. For example, 80 net minutes with
    /// 10 minutes of administration leave 70 minutes of play. A missing measurement
    /// cannot establish play time. A measured zero leaves only the play section,
    /// so the common layout keeps the total in the header alone.
    /// </remarks>
    internal static SessionTimeBreakdown? ForAdministrationAndPlay(
        TimeSpan duration, TimeSpan? administrationDuration) {
        if (administrationDuration is not TimeSpan administration)
            return null;

        List<SessionTimeSection> sections = [];
        if (administration > TimeSpan.Zero)
            sections.Add(new(AppResources.AdministrationTime, administration, "TextSecondary"));
        sections.Add(new(AppResources.PlayTime, duration - administration));
        string heading = string.Format(AppResources.HeaderDurationFormat, GameSessionDurationText.FormatExpanded(duration));
        return new(heading, sections);
    }

    internal double[] CalculateBarFractions() {
        long longest = Sections.Count == 0 ? 0 : Sections.Max(section => section.Duration.Ticks);
        return Sections.Select(section => GameSessionDurationText.WholeMinutes(section.Duration) > 0
            ? (double)section.Duration.Ticks / longest : 0).ToArray();
    }

    internal string GetCompactExplanation() {
        if (Layout != SessionTimeBreakdownLayout.CompactRows)
            return string.Empty;

        return string.Join("\n\n", Sections
            .Where(section => section.Icon != null || section.ShortLabel != null)
            .Select(section => section.Explanation)
            .Where(explanation => !string.IsNullOrWhiteSpace(explanation))
            .Distinct());
    }
}
