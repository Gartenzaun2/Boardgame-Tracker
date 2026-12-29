using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Setup;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Tests.Games.ArkNova.GameSessions.Setup;

public sealed class ArkNovaPlayerColorsTests {
    [Theory(DisplayName = "All Ark Nova domain boundaries enforce the game palette")]
    [InlineData(PlayerColor.Green)]
    [InlineData(PlayerColor.White)]
    [InlineData(PlayerColor.Orange)]
    [InlineData(PlayerColor.Brown)]
    [InlineData(PlayerColor.Purple)]
    [InlineData(PlayerColor.Pink)]
    [InlineData(PlayerColor.Turquoise)]
    [InlineData(PlayerColor.Gray)]
    public void AllArkNovaDomainBoundariesEnforceGamePalette(PlayerColor color) {
        Guid playerId = Guid.NewGuid();
        Assert.Throws<ArgumentOutOfRangeException>(() => ArkNovaPlayerColors.Rules.Validate([color]));
        Assert.Throws<ArgumentOutOfRangeException>(() => ArkNovaGameSessionSetup.Validate(
            [new ArkNovaGameSessionSetupPlayer(playerId, color, 1)]));
    }

    [Theory(DisplayName = "Ark Nova colors keep persisted numeric meaning")]
    [InlineData(PlayerColor.Blue, 1)]
    [InlineData(PlayerColor.Yellow, 2)]
    [InlineData(PlayerColor.Red, 3)]
    [InlineData(PlayerColor.Black, 4)]
    public void ArkNovaColorsKeepPersistedNumericMeaning(PlayerColor color, int stored) {
        Assert.Equal(stored, (int)color);
        Assert.True(ArkNovaPlayerColors.Rules.Allows(color));
        GroupGamePlayerColor group = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), color);
        Assert.Equal(color, group.DefaultColor);
    }
}
