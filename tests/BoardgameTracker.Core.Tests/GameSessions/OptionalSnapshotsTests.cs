using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;

namespace BoardgameTracker.Core.Tests.GameSessions;

public sealed class OptionalSnapshotsTests {
    [Theory(DisplayName = "Starting order leaves group default unchanged")]
    [InlineData(true)]
    [InlineData(false)]
    public void StartingOrderLeavesGroupDefaultUnchanged(bool recordStartingOrder) {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Group group = new("Group", [first, second]);
        GameSession gameSession = new(Guid.NewGuid(), group.Id, DateTimeOffset.UtcNow,
            [second, first], recordStartingOrder: recordStartingOrder);
        GameSession.ValidateStartingOrder(gameSession.Players.Select(sessionPlayer => sessionPlayer.Order).ToArray());
        Assert.Equal(recordStartingOrder, gameSession.HasStartingOrder);
        Assert.Equal(new[] { first, second },
            group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId));
        Assert.Equal(recordStartingOrder ? new int?[] { 1, 2 } : new int?[] { null, null },
            gameSession.Players.Select(sessionPlayer => sessionPlayer.Order));
    }

    [Fact(DisplayName = "Starting order rejects mixed, duplicate, gapped and nonpositive positions")]
    public void StartingOrderRejectsMixedDuplicateGappedNonpositivePositions() {
        int?[][] invalid = [[], [null, 1], [1, 1], [1, 3], [0, 1], [-1, 2]];
        foreach (int?[] orders in invalid)
            Assert.Throws<ArgumentException>(() => GameSession.ValidateStartingOrder(orders));
        GameSession.ValidateStartingOrder([null, null]);
        GameSession.ValidateStartingOrder([2, 1]);
    }

    [Fact(DisplayName = "Color assignments reject nonmembers, duplicates and unknown colors")]
    public void ColorAssignmentsRejectNonmembersDuplicatesUnknownColors() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Group group = new("Group", [first, second]);
        Guid gameId = Guid.NewGuid();
        GameSession gameSession = new(gameId, group.Id, DateTimeOffset.UtcNow, [first, second]);
        Assert.Throws<ArgumentException>(() => GroupGamePlayerDefaults.Create(group, gameId,
            new Dictionary<Guid, PlayerColor> { [Guid.NewGuid()] = PlayerColor.Blue }));
        Assert.Throws<ArgumentException>(() => gameSession.CaptureColors(new Dictionary<Guid, PlayerColor> { [Guid.NewGuid()] = PlayerColor.Blue }));
        Dictionary<Guid, PlayerColor> duplicate = new() { [first] = PlayerColor.Blue, [second] = PlayerColor.Blue };
        Assert.Throws<ArgumentException>(() => GroupGamePlayerDefaults.Create(group, gameId, duplicate));
        Assert.Throws<ArgumentException>(() => gameSession.CaptureColors(duplicate));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GroupGamePlayerDefaults(group.Id, gameId, first, (PlayerColor)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => gameSession.Players.First().CaptureColor((PlayerColor)13));
        Assert.Empty(GroupGamePlayerDefaults.Create(group, gameId, new Dictionary<Guid, PlayerColor>()));
        gameSession.CaptureColors(new Dictionary<Guid, PlayerColor>());
        Assert.All(gameSession.Players, player => Assert.Null(player.Color));
        Assert.Throws<ArgumentException>(() => GroupGamePlayerDefaults.Create(group, gameId,
            new Dictionary<Guid, PlayerColor>(), new Dictionary<Guid, int> { [first] = 1 }));
    }

    [Fact(DisplayName = "Colors keep all twelve numeric identities and historical values")]
    public void ColorsKeepAllTwelveNumericIdentitiesAndHistoricalValues() {
        PlayerColor[] colors = [PlayerColor.Blue, PlayerColor.Yellow, PlayerColor.Red, PlayerColor.Black,
            PlayerColor.Green, PlayerColor.White, PlayerColor.Orange, PlayerColor.Brown,
            PlayerColor.Purple, PlayerColor.Pink, PlayerColor.Turquoise, PlayerColor.Gray];
        Assert.Equal(Enumerable.Range(1, 12), colors.Select(color => (int)color));
        foreach (PlayerColor color in colors) {
            Guid playerId = Guid.NewGuid();
            GroupGamePlayerDefaults defaults = new(Guid.NewGuid(), Guid.NewGuid(), playerId, color);
            GameSessionPlayer historical = new(Guid.NewGuid(), playerId, null);
            historical.CaptureColor(color);
            defaults.Color = color == PlayerColor.Blue ? PlayerColor.Red : PlayerColor.Blue;
            Assert.Equal(color, historical.Color);
        }
    }
}
