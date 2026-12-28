namespace BoardgameTracker.App.Presentation.GameSessions;

public sealed record SessionTimeSection(string Label, TimeSpan Duration, string? ColorResource = null);

/// <summary>Presentation data supplied by a game module, in display order.</summary>
public sealed record SessionTimeBreakdown(string Heading, IReadOnlyList<SessionTimeSection> Sections) {
    internal double[] CalculateBarFractions() {
        long longest = Sections.Count == 0 ? 0 : Sections.Max(section => section.Duration.Ticks);
        return Sections.Select(section => longest == 0 ? 0 : (double)section.Duration.Ticks / longest).ToArray();
    }
}
