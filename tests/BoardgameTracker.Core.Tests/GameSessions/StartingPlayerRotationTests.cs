using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Tests.GameSessions;

public sealed class StartingPlayerRotationTests {
    [Theory(DisplayName = "Move player changes only session order")]
    [InlineData(1, 0, "Ben,Anna,Chris")]
    [InlineData(1, 2, "Anna,Chris,Ben")]
    public void MovePlayerChangesOnlySessionOrder(int source, int target, string expected) {
        string[] groupOrder = ["Anna", "Ben", "Chris"];
        IReadOnlyList<string> sessionOrder = StartingPlayerRotation.MovePlayer(groupOrder, source, target);
        Assert.Equal(expected.Split(','), sessionOrder);
        Assert.Equal(["Anna", "Ben", "Chris"], groupOrder);
        Assert.Equal(["Anna", "Ben", "Chris"], StartingPlayerRotation.MovePlayer(sessionOrder, target, source));
    }

    [Theory(DisplayName = "Move player rejects outside positions")]
    [InlineData(0, -1)]
    [InlineData(2, 3)]
    public void MovePlayerRejectsOutsidePositions(int source, int target)
        => Assert.Throws<ArgumentOutOfRangeException>(() => StartingPlayerRotation.MovePlayer([1, 2, 3], source, target));

    [Fact(DisplayName = "Rotate to start preserves cyclic order")]
    public void RotateToStartPreservesCyclicOrder() {
        string[] players = ["Anna", "Ben", "Chris", "David"];

        IReadOnlyList<string> result =
            StartingPlayerRotation.RotateToStart(players, 2);

        Assert.Equal(["Chris", "David", "Anna", "Ben"], result);
    }

    [Fact(DisplayName = "Rotating to the first player preserves order")]
    public void RotatingFirstPlayerPreservesOrder() {
        string[] players = ["Anna", "Ben", "Chris", "David"];

        IReadOnlyList<string> result =
            StartingPlayerRotation.RotateToStart(players, 0);

        Assert.Equal(players, result);
    }
}
