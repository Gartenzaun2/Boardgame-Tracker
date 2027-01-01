using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.Core.Tests.Games.ManualGames;

public sealed class ManualGameTests {
    private static Game Game(int min = 1, int max = 12)
        => new(ManualGame.CreateKey(), " Name ", " Tag ", min, max);

    [Fact(DisplayName = "Defaults allow negative points and ties with highest score first")]
    public void DefaultsAllowNegativePointsTiesWithHighestScoreFirst() {
        ManualGame manual = new(Game(), new());
        Assert.Equal(ManualResultMode.Placements, manual.ResultMode);
        Assert.Equal(ManualPointsMode.PerPlayer, manual.PointsMode);
        Assert.True(manual.AllowNegativePoints);
        Assert.True(manual.AllowTies);
        Assert.Equal(ManualPointsResultMode.Highest, manual.PointsResultMode);
        Assert.False(manual.CapturePlayerOrder);
        Assert.False(manual.CapturePlayerColors);
        Assert.Equal(Enum.GetValues<PlayerColor>(), manual.AllowedColors);
    }

    [Fact(DisplayName = "A manual palette rejects duplicate and unknown colors even when disabled")]
    public void ValidatePalette() {
        ManualGame manual = new(Game(max: 2), new(AllowedColors: [PlayerColor.Gray, PlayerColor.Blue]));
        Assert.Throws<ArgumentException>(() => manual.SetConfiguration(new(AllowedColors: [PlayerColor.Red, PlayerColor.Red])));
        Assert.Throws<ArgumentException>(() => manual.SetConfiguration(new(AllowedColors: [PlayerColor.Red, (PlayerColor)13])));
        Assert.Equal([PlayerColor.Blue, PlayerColor.Gray], manual.AllowedColors);
    }

    [Fact(DisplayName = "Only disabled capture fills missing seats and retains selected colors in the persisted mask")]
    public void CompleteDisabledPalette() {
        ManualGameOptions options = new(CapturePlayerColors: true, AllowedColors: [PlayerColor.Red]);
        Assert.Throws<ArgumentException>(() => new ManualGame(Game(max: 2), options));

        ManualGame game = new(Game(max: 2), options with { CapturePlayerColors = false });
        Assert.Equal(5, game.AllowedColorMask);
        Assert.Equal([PlayerColor.Blue, PlayerColor.Red], game.AllowedColors);
        game.SetConfiguration(new(AllowedColors: [PlayerColor.Green, PlayerColor.Pink, PlayerColor.Gray]));
        Assert.Equal([PlayerColor.Green, PlayerColor.Pink, PlayerColor.Gray], game.AllowedColors);
        game.SetConfiguration(new());
        Assert.Equal(4095, game.AllowedColorMask);
    }

    public static IEnumerable<object[]> Modes() {
        foreach (ManualResultMode result in Enum.GetValues<ManualResultMode>())
            foreach (ManualPointsMode points in Enum.GetValues<ManualPointsMode>())
                foreach (ManualPointsResultMode derivation in Enum.GetValues<ManualPointsResultMode>())
                    yield return [result, points, derivation];
    }

    [Theory(DisplayName = "Shared points require cooperation and dependent settings normalize")]
    [MemberData(nameof(Modes))]
    public void SharedPointsRequireCooperationDependentSettingsNormalize(ManualResultMode result, ManualPointsMode points, ManualPointsResultMode derivation) {
        ManualGameOptions options = new(result, points, true, true, derivation, true, true);
        if (points == ManualPointsMode.Shared && result != ManualResultMode.Cooperative) {
            Assert.Throws<ArgumentException>(() => new ManualGame(Game(), options));
            return;
        }
        ManualGame manual = new(Game(), options);
        bool competitive = result is ManualResultMode.Winner or ManualResultMode.Placements;
        Assert.Equal(result, manual.ResultMode);
        Assert.Equal(points, manual.PointsMode);
        Assert.Equal(points != ManualPointsMode.None, manual.AllowNegativePoints);
        Assert.Equal(competitive, manual.AllowTies);
        Assert.Equal(competitive && points == ManualPointsMode.PerPlayer ? derivation : ManualPointsResultMode.Manual, manual.PointsResultMode);
        Assert.True(manual.CapturePlayerOrder);
        Assert.True(manual.CapturePlayerColors);
    }

    [Fact(DisplayName = "Invalid configuration does not change previous values")]
    public void InvalidConfigurationDoesNotChangePreviousValues() {
        ManualGame manual = new(Game(), new());
        Assert.Throws<ArgumentException>(() => manual.SetConfiguration(new((ManualResultMode)99)));
        Assert.Throws<ArgumentException>(() => manual.SetConfiguration(new(PointsMode: (ManualPointsMode)99)));
        Assert.Throws<ArgumentException>(() => manual.SetConfiguration(new(PointsResultMode: (ManualPointsResultMode)99)));
        Assert.Throws<ArgumentException>(() => manual.SetConfiguration(new(PointsMode: ManualPointsMode.Shared)));
        Assert.Equal(ManualResultMode.Placements, manual.ResultMode);
        Assert.Equal(ManualPointsMode.PerPlayer, manual.PointsMode);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ManualGame(Game(max: 13), new()));
        Assert.Throws<ArgumentException>(() => new ManualGame(new("integrated", "Name", "N", 1, 4), new()));
    }

    [Fact(DisplayName = "Metadata keeps identity key and maximum")]
    public void MetadataKeepsIdentityKeyAndMaximum() {
        Game game = Game();
        Guid id = game.Id;
        string key = game.Key;
        ManualGame manual = new(game, new());
        manual.UpdateMetadata(" Changed ", " C ", 2, 12);
        Assert.Equal(id, manual.GameId);
        Assert.Equal(id, game.Id);
        Assert.Equal(key, game.Key);
        Assert.NotEqual(key, ManualGame.CreateKey());
        Assert.Equal("Changed", game.Name);
        Assert.Equal("C", game.BadgeText);
        Assert.Equal(2, game.MinPlayers);
        Assert.Throws<InvalidOperationException>(() => manual.UpdateMetadata("Other", "O", 1, 11));
        Assert.Equal(12, game.MaxPlayers);
    }

    [Theory(DisplayName = "Key namespace rejects invalid keys")]
    [InlineData("manual:")]
    [InlineData("manual:00000000-0000-0000-0000-000000000000")]
    [InlineData("manual:invalid")]
    [InlineData("ark-nova")]
    public void KeyNamespaceRejectsInvalidKeys(string key)
        => Assert.False(ManualGame.MatchesKey(key));
}
