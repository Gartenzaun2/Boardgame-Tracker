using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;

namespace BoardgameTracker.Core.Tests.Groups;

public sealed class GroupGameTests {
    [Theory(DisplayName = "Create preserves both identities at either limit")]
    [InlineData(2)]
    [InlineData(4)]
    public void CreatePreservesBothIdentitiesAtEitherLimit(int count) {
        Group group = new("Group", Enumerable.Range(1, count).Select(_ => Guid.NewGuid()).ToArray());
        Game game = new("test", "Test", "T", 2, 4);
        GroupGame assignment = GroupGame.Create(group, game);
        Assert.Equal(group.Id, assignment.GroupId);
        Assert.Equal(game.Id, assignment.GameId);
    }

    [Fact(DisplayName = "Create rejects oversized group with error details")]
    public void CreateRejectsOversizedGroupWithErrorDetails() {
        Group group = new("Group", Enumerable.Range(1, 5).Select(_ => Guid.NewGuid()).ToArray());
        Game game = new("test", "Test", "T", 2, 4);
        GroupPlayerLimitExceededException exception = Assert.Throws<GroupPlayerLimitExceededException>(() => GroupGame.Create(group, game));
        Assert.Equal(game.Key, exception.GameKey);
        Assert.Equal(4, exception.MaximumPlayers);
    }

    [Fact(DisplayName = "Create rejects undersized group with error details")]
    public void CreateRejectsUndersizedGroupWithErrorDetails() {
        Group group = new("Group", [Guid.NewGuid()]);
        Game game = new("test", "Test", "T", 2, 4);
        GroupPlayerMinimumNotMetException exception = Assert.Throws<GroupPlayerMinimumNotMetException>(() => GroupGame.Create(group, game));
        Assert.Equal(game.Key, exception.GameKey);
        Assert.Equal(2, exception.MinimumPlayers);
    }

    [Fact(DisplayName = "Create rejects null arguments")]
    public void CreateRejectsNullArguments() {
        Group group = new("Group", [Guid.NewGuid()]);
        Game game = new("test", "Test", "T", 1, 4);
        Assert.Throws<ArgumentNullException>(() => GroupGame.Create(null!, game));
        Assert.Throws<ArgumentNullException>(() => GroupGame.Create(group, null!));
    }

    [Fact(DisplayName = "Create rejects empty membership")]
    public void CreateRejectsEmptyMembership() {
        // Represents an entity materialized without its membership navigation.
        Group group = (Group)Activator.CreateInstance(typeof(Group), nonPublic: true)!;
        Assert.Throws<ArgumentException>(() => GroupGame.Create(group, new("test", "Test", "T", 1, 4)));
    }

    [Fact(DisplayName = "Construction requires factory")]
    public void ConstructionRequiresFactory()
        => Assert.Empty(typeof(GroupGame).GetConstructors());
}
