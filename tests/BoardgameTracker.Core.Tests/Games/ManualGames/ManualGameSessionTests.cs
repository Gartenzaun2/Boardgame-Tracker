using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.Core.Tests.Games.ManualGames;

public sealed class ManualGameSessionTests {
    [Fact(DisplayName = "Later configuration changes leave the scoring snapshot intact")]
    public void LaterConfigurationChangesLeaveScoringSnapshotIntact() {
        Game game = new(ManualGame.CreateKey(), "Manual", "M", 1, 12);
        ManualGame config = new(game, new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, true, ManualPointsResultMode.Lowest, true, true));
        Player player = new("One");
        Group group = new("Group", [player]);
        GameSession source = new(game, group, DateTimeOffset.UtcNow, [player.Id]);
        ManualGameSession manualSession = new(source, config);
        Assert.Same(source, manualSession.GameSession);
        Assert.Same(player, Assert.Single(group.Players).Player);
        Assert.Same(player, Assert.Single(source.Players).Player);
        config.SetConfiguration(new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual));
        Assert.Equal(source.Id, manualSession.GameSessionId);
        Assert.Equal(new ScoringRulesSnapshot(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, true, ManualPointsResultMode.Lowest), manualSession.ScoringRulesSnapshot);
        Assert.DoesNotContain(typeof(ScoringRulesSnapshot).GetProperties(), property => property.Name.Contains("Color") || property.Name.Contains("Order"));
        Assert.Throws<ArgumentOutOfRangeException>(() => ManualGameSession.CreateFromImportedResult(Guid.Empty, manualSession.ScoringRulesSnapshot));
    }

    [Theory(DisplayName = "Historical points remain nullable integers under changed rules")]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-2)]
    [InlineData(100)]
    public void HistoricalPointsRemainNullableIntegersUnderChangedRules(int? points) {
        GameSessionPlayer sessionPlayer = new(Guid.NewGuid(), Guid.NewGuid(), null) { Points = points };
        Assert.Equal(points, sessionPlayer.Points);
    }
}
