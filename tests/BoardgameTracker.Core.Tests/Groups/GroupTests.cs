using BoardgameTracker.Core.Groups;

namespace BoardgameTracker.Core.Tests.Groups;

public sealed class GroupTests {
    [Fact(DisplayName = "Group retains identity and membership when renamed and archived")]
    public void GroupRetainsIdentityAndMembershipWhenRenamedAndArchived() {
        Guid playerId = Guid.NewGuid();
        Group group = new("Original", [playerId]);
        Guid id = group.Id;
        Assert.False(group.IsArchived);

        group.Name = " Renamed ";
        group.IsArchived = true;

        Assert.Equal(id, group.Id);
        Assert.Equal("Renamed", group.Name);
        Assert.True(group.IsArchived);
        Assert.Equal(playerId, Assert.Single(group.Players).PlayerId);
    }

    [Fact(DisplayName = "Constructor creates players in given order")]
    public void ConstructorCreatesPlayersInGivenOrder() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();

        Group group = new("Freitagabend", [first, second]);

        Assert.Collection(
            group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder),
            player => {
                Assert.Equal(first, player.PlayerId);
                Assert.Equal(1, player.DefaultOrder);
            },
            player => {
                Assert.Equal(second, player.PlayerId);
                Assert.Equal(2, player.DefaultOrder);
            });
    }

    [Fact(DisplayName = "Constructor rejects duplicate players")]
    public void ConstructorRejectsDuplicatePlayers() {
        Guid playerId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() =>
            new Group("Freitagabend", [playerId, playerId]));
    }

    [Fact(DisplayName = "Set default order requires exactly the existing players")]
    public void SetDefaultOrderRequiresExactlyTheExistingPlayers() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Group group = new("Freitagabend", [first, second]);

        group.SetDefaultOrder([second, first]);

        Assert.Equal(1, group.Players.Single(groupPlayer => groupPlayer.PlayerId == second).DefaultOrder);
        Assert.Equal(2, group.Players.Single(groupPlayer => groupPlayer.PlayerId == first).DefaultOrder);
    }

    [Fact(DisplayName = "Rejects groups without players")]
    public void RejectsGroupsWithoutPlayers() {
        Assert.Throws<ArgumentException>(() =>
            new Group("Freitagabend", Array.Empty<Guid>()));
    }

    [Theory(DisplayName = "Invalid player orders preserve the entire previous order")]
    [InlineData(2)]
    [InlineData(2, 2)]
    [InlineData(2, 3)]
    public void RejectInvalidOrder(params int[] positions) {
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Group group = new("Freitagabend", [ids[0], ids[1]]);
        Guid[] proposed = positions.Select(position => ids[position - 1]).ToArray();

        Assert.Throws<ArgumentException>(() => group.SetDefaultOrder(proposed));

        Assert.Equal(ids[..2], group.Players.OrderBy(groupPlayer => groupPlayer.DefaultOrder).Select(groupPlayer => groupPlayer.PlayerId));
        Assert.Equal(new[] { 1, 2 }, group.Players.Select(groupPlayer => groupPlayer.DefaultOrder));
    }
}
