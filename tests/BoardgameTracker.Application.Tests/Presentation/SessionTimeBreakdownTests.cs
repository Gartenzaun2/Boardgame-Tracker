using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Result;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class SessionTimeBreakdownTests {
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

    [Fact(DisplayName = "Ark Nova subtracts administration from already net play time")]
    public void ArkNovaSubtractsAdministration() {
        DateTimeOffset start = new(2026, 12, 21, 14, 30, 0, TimeSpan.Zero);
        GameSessionTiming timing = new(start, start.AddMinutes(100), null, TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(10));

        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(
            ArkNovaResultViewModel.CreateTimeBreakdown(timing.GetNetDuration(start), timing.AdministrationDuration));

        Assert.Equal("Dauer: 1 Stunde 20 Minuten", result.Heading);
        Assert.Collection(result.Sections,
            section => Assert.Equal(("Verwaltungszeit", TimeSpan.FromMinutes(10)), (section.Label, section.Duration)),
            section => Assert.Equal(("Spielzeit", TimeSpan.FromMinutes(70)), (section.Label, section.Duration)));
    }

    [Fact(DisplayName = "Ark Nova distinguishes unknown administration from zero")]
    public void ArkNovaDistinguishesMissingAdministration() {
        TimeSpan duration = TimeSpan.FromMinutes(8);
        Assert.Null(ArkNovaResultViewModel.CreateTimeBreakdown(duration, null));
        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(
            ArkNovaResultViewModel.CreateTimeBreakdown(duration, TimeSpan.Zero));
        Assert.Equal(new SessionTimeSection("Spielzeit", duration), Assert.Single(result.Sections));
    }

    [Fact(DisplayName = "Mars preserves chronological generations including zero duration")]
    public void MarsOrdersKnownGenerations() {
        TerraformingMarsGameSession session = new(Guid.NewGuid(), null, false, true, true,
            [0, TimeSpan.FromSeconds(30).Ticks, TimeSpan.FromSeconds(60).Ticks]);
        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(TerraformingMarsResultViewModel.CreateTimeBreakdown(
            TimeSpan.FromSeconds(105), TimeSpan.FromSeconds(15), session.Generations.Reverse().ToArray()));

        Assert.Equal("Dauer: 1 Minute", result.Heading);
        Assert.Equal(new[] { "Verwaltungszeit", "G1", "G2", "G3" }, result.Sections.Select(section => section.Label));
        Assert.Equal(new[] { 0.25, 0, 0.5, 1 }, result.CalculateBarFractions());
    }

    [Fact(DisplayName = "Mars shows administration alone when only that duration is known")]
    public void MarsShowsAdministrationWithoutGenerations() {
        TimeSpan duration = TimeSpan.FromMinutes(20);
        Assert.Null(TerraformingMarsResultViewModel.CreateTimeBreakdown(duration, null, []));
        Assert.Null(TerraformingMarsResultViewModel.CreateTimeBreakdown(duration, TimeSpan.Zero, []));
        SessionTimeBreakdown result = Assert.IsType<SessionTimeBreakdown>(
            TerraformingMarsResultViewModel.CreateTimeBreakdown(duration, TimeSpan.FromMinutes(2), []));
        Assert.Equal("Verwaltungszeit", Assert.Single(result.Sections).Label);
        Assert.Equal(1d, Assert.Single(result.CalculateBarFractions()));
    }

    [Fact(DisplayName = "A breakdown with only known zero values has no filled bars")]
    public void ZeroDurationsHaveNoFill() {
        SessionTimeBreakdown breakdown = new("Dauer: 0 Minuten", [new("G1", TimeSpan.Zero), new("G2", TimeSpan.Zero)]);
        Assert.Equal(new[] { 0d, 0d }, breakdown.CalculateBarFractions());
    }
}
