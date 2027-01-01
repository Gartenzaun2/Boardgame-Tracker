using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class SessionTimeBreakdownTests {
    [Theory(DisplayName = "The section count determines visibility and layout")]
    [InlineData(0, "Hidden")]
    [InlineData(1, "Hidden")]
    [InlineData(2, "FullWidthBars")]
    [InlineData(3, "FullWidthBars")]
    [InlineData(4, "CompactRows")]
    [InlineData(11, "CompactRows")]
    public void SelectsLayoutBySectionCount(int count, string expectedLayout) {
        SessionTimeBreakdown breakdown = new("Dauer: 2 Stunden", Enumerable.Repeat(
            new SessionTimeSection("Abschnitt", TimeSpan.FromMinutes(10)), count).ToArray());

        Assert.Equal(expectedLayout, breakdown.Layout.ToString());
    }

    [Theory(DisplayName = "Compact and expanded durations truncate to whole minutes")]
    [InlineData(0, "0:00 h", "0 Minuten")]
    [InlineData(60, "0:01 h", "1 Minute")]
    [InlineData(3599, "0:59 h", "59 Minuten")]
    [InlineData(3600, "1:00 h", "1 Stunde")]
    [InlineData(3660, "1:01 h", "1 Stunde 1 Minute")]
    [InlineData(7275, "2:01 h", "2 Stunden 1 Minute")]
    [InlineData(7320, "2:02 h", "2 Stunden 2 Minuten")]
    public void FormatsWholeMinutes(int seconds, string compact, string expanded) {
        TimeSpan duration = TimeSpan.FromSeconds(seconds);
        Assert.Equal(compact, GameSessionDurationText.Format(duration));
        Assert.Equal(expanded, GameSessionDurationText.FormatExpanded(duration));
    }

    [Fact(DisplayName = "The result breakdown subtracts administration from already net play time")]
    public void BreakdownSubtractsAdministration() {
        DateTimeOffset start = new(2026, 12, 21, 14, 30, 0, TimeSpan.Zero);
        GameSessionTiming timing = new(start, start.AddMinutes(100), null, TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(10));

        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(
            SessionTimeBreakdown.ForAdministrationAndPlay(timing.GetNetDuration(start), timing.AdministrationDuration));

        Assert.Equal("Dauer: 1 Stunde 20 Minuten", result.Heading);
        Assert.Equal(SessionTimeBreakdownLayout.FullWidthBars, result.Layout);
        Assert.Equal([1d / 7, 1d], result.CalculateBarFractions());
        Assert.Collection(result.Sections,
            section => Assert.Equal(("Verwaltungszeit", TimeSpan.FromMinutes(10)), (section.Label, section.Duration)),
            section => Assert.Equal(("Spielzeit", TimeSpan.FromMinutes(70)), (section.Label, section.Duration)));
    }

    [Fact(DisplayName = "The result breakdown distinguishes unknown administration from zero")]
    public void BreakdownDistinguishesMissingAdministration() {
        TimeSpan duration = TimeSpan.FromMinutes(8);
        Assert.Null(SessionTimeBreakdown.ForAdministrationAndPlay(duration, null));
        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(
            SessionTimeBreakdown.ForAdministrationAndPlay(duration, TimeSpan.Zero));
        Assert.Equal(new SessionTimeSection("Spielzeit", duration), Assert.Single(result.Sections));
        Assert.Equal(SessionTimeBreakdownLayout.Hidden, result.Layout);
    }

    [Fact(DisplayName = "Mars preserves chronological generations including zero duration")]
    public void MarsOrdersKnownGenerations() {
        TerraformingMarsGameSession terraformingMarsSession = TerraformingMarsGameSession.CreateHistorical(Guid.NewGuid(), null, false, true, true,
            [0, TimeSpan.FromSeconds(30).Ticks, TimeSpan.FromSeconds(60).Ticks]);
        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(TerraformingMarsResultViewModel.CreateTimeBreakdown(
            TimeSpan.FromSeconds(105), TimeSpan.FromSeconds(15), terraformingMarsSession.Generations.Reverse().ToArray()));

        Assert.Equal("Dauer: 1 Minute", result.Heading);
        Assert.Equal(new[] { "Verwaltungszeit", "Generation 1", "Generation 2", "Generation 3" },
            result.Sections.Select(section => section.Label));
        Assert.Equal(new string?[] { null, "G1", "G2", "G3" }, result.Sections.Select(section => section.ShortLabel));
        Assert.Equal("icon_clipboard.png", result.Sections[0].Icon);
        Assert.Equal(new[] { 0d, 0d, 0d, 1d }, result.CalculateBarFractions());
    }

    [Fact(DisplayName = "Mars hides the breakdown when only administration is known")]
    public void MarsHidesAdministrationWithoutGenerations() {
        TimeSpan duration = TimeSpan.FromMinutes(20);
        Assert.Null(TerraformingMarsResultViewModel.CreateTimeBreakdown(duration, null, []));
        Assert.Null(TerraformingMarsResultViewModel.CreateTimeBreakdown(duration, TimeSpan.Zero, []));
        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(
            TerraformingMarsResultViewModel.CreateTimeBreakdown(duration, TimeSpan.FromMinutes(2), []));
        Assert.Equal("Verwaltungszeit", Assert.Single(result.Sections).Label);
        Assert.Equal(SessionTimeBreakdownLayout.Hidden, result.Layout);
        Assert.Empty(result.GetCompactExplanation());
    }

    [Theory(DisplayName = "A single generation alone is hidden regardless of unknown or zero administration")]
    [InlineData(null)]
    [InlineData(0)]
    public void MarsHidesSingleGeneration(int? administrationMinutes) {
        TerraformingMarsGameSession terraformingMarsSession = TerraformingMarsGameSession.CreateHistorical(Guid.NewGuid(), null, false, true, true, [0]);
        TimeSpan? administration = administrationMinutes is int minutes ? TimeSpan.FromMinutes(minutes) : null;

        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(
            TerraformingMarsResultViewModel.CreateTimeBreakdown(TimeSpan.Zero, administration, terraformingMarsSession.Generations));

        Assert.Equal("Generation 1", Assert.Single(result.Sections).Label);
        Assert.Equal(SessionTimeBreakdownLayout.Hidden, result.Layout);
    }

    [Fact(DisplayName = "Ten generations retain both labels and distinct compact explanations")]
    public void MarsRetainsTenGenerations() {
        int[] generationMinutes = [8, 12, 15, 18, 22, 25, 20, 14, 10, 6];
        TerraformingMarsGameSession terraformingMarsSession = TerraformingMarsGameSession.CreateHistorical(Guid.NewGuid(), null, false, true, true,
            generationMinutes.Select(minutes => TimeSpan.FromMinutes(minutes).Ticks));

        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(TerraformingMarsResultViewModel.CreateTimeBreakdown(
            TimeSpan.FromMinutes(160), TimeSpan.FromMinutes(10), terraformingMarsSession.Generations));

        Assert.Equal(SessionTimeBreakdownLayout.CompactRows, result.Layout);
        Assert.Equal(new string?[] { null, "G1", "G2", "G3", "G4", "G5", "G6", "G7", "G8", "G9", "G10" },
            result.Sections.Select(section => section.ShortLabel));
        Assert.Equal("Generation 10", result.Sections[^1].Label);
        Assert.Equal(new[] { 0.4, 0.32, 0.48, 0.6, 0.72, 0.88, 1, 0.8, 0.56, 0.4, 0.24 },
            result.CalculateBarFractions());
        Assert.Collection(result.GetCompactExplanation().Split("\n\n"),
            administration => Assert.Contains("Teil der Gesamtdauer", administration),
            generation => Assert.StartsWith("G steht für Generation.", generation));
    }

    [Fact(DisplayName = "Bars use raw proportions but omit fill below one displayed minute")]
    public void BarsUseRawProportions() {
        SessionTimeBreakdown breakdown = new("Dauer: 5 Minuten", [
            new("A", TimeSpan.FromSeconds(59)),
            new("B", TimeSpan.FromSeconds(75)),
            new("C", TimeSpan.FromSeconds(150))
        ]);

        Assert.Equal(new[] { 0d, 0.5, 1d }, breakdown.CalculateBarFractions());
    }

    [Fact(DisplayName = "Only visible compact symbols and short labels contribute explanations")]
    public void ExplainsDisplayedShortLabels() {
        SessionTimeSection symbol = new("Abschnitt", TimeSpan.FromMinutes(1), Icon: "icon_clipboard.png", Explanation: "Symbol");
        SessionTimeSection full = new("Ausgeschrieben", TimeSpan.FromMinutes(2), Explanation: "Volltext");
        SessionTimeBreakdown fullWidth = new("Dauer", [symbol, full]);
        SessionTimeBreakdown compact = new("Dauer", [symbol, full, full, full]);

        Assert.Empty(fullWidth.GetCompactExplanation());
        Assert.Equal("Symbol", compact.GetCompactExplanation());
    }

    [Fact(DisplayName = "A breakdown with only known zero values has no filled bars")]
    public void ZeroDurationsHaveNoFill() {
        SessionTimeBreakdown breakdown = new("Dauer: 0 Minuten", [new("G1", TimeSpan.Zero), new("G2", TimeSpan.Zero)]);
        Assert.Equal(new[] { 0d, 0d }, breakdown.CalculateBarFractions());
    }
}
