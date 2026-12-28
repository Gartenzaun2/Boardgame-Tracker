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

    internal double[] CalculateBarFractions() {
        long longest = Sections.Count == 0 ? 0 : Sections.Max(section => section.Duration.Ticks);
        return Sections.Select(section => GameSessionDurationText.WholeMinutes(section.Duration) > 0
            ? (double)section.Duration.Ticks / longest : 0).ToArray();
    }

    internal string GetCompactExplanation() {
        if (Layout != SessionTimeBreakdownLayout.CompactRows)
            return string.Empty;

        return string.Join("\n\n", Sections
            .Where(section => section.Icon is not null || section.ShortLabel is not null)
            .Select(section => section.Explanation)
            .Where(explanation => !string.IsNullOrWhiteSpace(explanation))
            .Distinct());
    }
}
