using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Setup;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Tests.Games.ArkNova.GameSessions.Setup;

public sealed class ArkNovaGameSessionSetupTests {
    [Theory(DisplayName = "Accepts a supported player count")]
    [InlineData(1)]
    [InlineData(4)]
    public void AcceptsSupportedPlayerCount(int playerCount) {
        PlayerColor[] colors = [PlayerColor.Blue, PlayerColor.Red, PlayerColor.Yellow, PlayerColor.Black];
        ArkNovaGameSessionSetupPlayer[] players = [.. Enumerable.Range(0, playerCount)
            .Select(index => new ArkNovaGameSessionSetupPlayer(
                Guid.NewGuid(), colors[index], index * 2 + 1))];

        ArkNovaGameSessionSetup.Validate(players);
    }

    [Theory(DisplayName = "Rejects an unsupported player count")]
    [InlineData(0)]
    [InlineData(5)]
    public void RejectsUnsupportedPlayerCount(int playerCount) {
        ArkNovaGameSessionSetupPlayer[] players = [.. Enumerable.Range(0, playerCount)
            .Select(index => new ArkNovaGameSessionSetupPlayer(
                Guid.NewGuid(), PlayerColor.Blue, index * 2 + 1))];

        ArgumentException exception = Assert.Throws<ArgumentException>(() => ArkNovaGameSessionSetup.Validate(players));

        Assert.Equal("players", exception.ParamName);
    }

    [Fact(DisplayName = "Accepts a complete Ark Nova setup")]
    public void AcceptsCompleteArkNovaSetup() {
        ArkNovaGameSessionSetup.Validate(
        [
            new(Guid.NewGuid(), PlayerColor.Blue, 1),
            new(Guid.NewGuid(), PlayerColor.Red, 4)
        ]);
    }

    [Fact(DisplayName = "Rejects duplicate setup colors")]
    public void RejectsDuplicateSetupColors() {
        Assert.Throws<InvalidOperationException>(() => ArkNovaGameSessionSetup.Validate(
        [
            new(Guid.NewGuid(), PlayerColor.Blue, 1),
            new(Guid.NewGuid(), PlayerColor.Blue, 3)
        ]));
    }

    [Theory(DisplayName = "Accepts repeated zoo plans")]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    public void AcceptsRepeatedZooPlans(int number) {
        ArkNovaGameSessionSetup.Validate(
        [
            new(Guid.NewGuid(), PlayerColor.Blue, number),
            new(Guid.NewGuid(), PlayerColor.Red, number)
        ]);
    }

    [Theory(DisplayName = "Rejects an unknown zoo plan")]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(18)]
    public void RejectsUnknownZooPlan(int number) {
        Assert.Throws<ArgumentOutOfRangeException>(() => ArkNovaGameSessionSetup.Validate(
            [new(Guid.NewGuid(), PlayerColor.Blue, number)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ArkNovaZooPlan(number));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BoardgameTracker.Core.Games.ArkNova.GameSessions.ArkNovaGameSessionPlayer(
            Guid.NewGuid(), Guid.NewGuid(), number));
    }

    [Fact(DisplayName = "Requires a selected zoo plan")]
    public void RequiresSelectedZooPlan() {
        Assert.Throws<InvalidOperationException>(() => ArkNovaGameSessionSetup.Validate(
        [
            new(Guid.NewGuid(), PlayerColor.Blue, null)
        ]));
    }

    [Fact(DisplayName = "Rejects undefined player colors")]
    public void RejectsUndefinedPlayerColors() {
        Assert.Throws<ArgumentOutOfRangeException>(() => ArkNovaGameSessionSetup.Validate(
        [
            new(Guid.NewGuid(), (PlayerColor)999, 1)
        ]));
    }

    [Theory(DisplayName = "Rejects colors outside the Ark Nova palette")]
    [InlineData(PlayerColor.Green)]
    [InlineData(PlayerColor.White)]
    [InlineData(PlayerColor.Orange)]
    public void RejectsColorsOutsideArkNovaPalette(PlayerColor color) {
        Assert.Throws<ArgumentOutOfRangeException>(() => ArkNovaGameSessionSetup.Validate(
            [new(Guid.NewGuid(), color, 1)]));
    }
}
