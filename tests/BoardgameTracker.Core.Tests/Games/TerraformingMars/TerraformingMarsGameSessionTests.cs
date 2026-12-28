using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.Core.Tests.Games.TerraformingMars;

public sealed class TerraformingMarsGameSessionTests {
    [Theory(DisplayName = "The draft lists each seat once from the rotating starter")]
    [InlineData(0, true, "A")]
    [InlineData(1, true, "BCA")]
    [InlineData(2, true, "CBA")]
    [InlineData(3, true, "ABC")]
    [InlineData(4, false, "B")]
    public void RotatesDraft(int count, bool drafting, string expected) {
        TerraformingMarsGameSession session = new(Guid.NewGuid(), "hellas", false, true, drafting, new long[count]);
        Assert.Equal(expected, string.Concat(session.GetRoute(["A", "B", "C"])));
    }

    [Fact(DisplayName = "A counterclockwise draft preserves all five full names")]
    public void KeepsFiveFullNames() {
        TerraformingMarsGameSession session = new(Guid.NewGuid(), null, false, true, true, [0, 0]);
        string[] names = ["Anna Maria Bergmann", "Benjamin Alexander Wolf", "Clara Katharina Engel",
            "Daniel Franz Hofmann", "Elisabeth Johanna Roth"];

        Assert.Equal(new[] { "Clara Katharina Engel", "Benjamin Alexander Wolf", "Anna Maria Bergmann",
            "Elisabeth Johanna Roth", "Daniel Franz Hofmann" }, session.GetRoute(names));
    }

    [Fact(DisplayName = "User names are trimmed and immutable keys distinguish material types")]
    public void KeepsTypedIdentity() {
        Guid id = Guid.NewGuid();
        TerraformingMarsMaterial plan = new(TerraformingMarsMaterialKind.Plan, id, " My plan ");
        Assert.Equal("My plan", plan.UserName);
        plan.Edit("Renamed", true);
        Assert.Equal("Renamed", plan.UserName);
        Assert.True(plan.IsArchived);
        Assert.Equal(new TerraformingMarsMaterial(TerraformingMarsMaterialKind.Plan, id, "Other"), plan);
        Assert.NotEqual(new TerraformingMarsMaterial(TerraformingMarsMaterialKind.Corporation, id, "Other"), plan);
        Assert.Throws<ArgumentOutOfRangeException>(() => plan.Edit(new string('a', 121), false));
        Assert.Equal("Renamed", plan.UserName);
        Assert.True(plan.IsArchived);
        Assert.Throws<InvalidOperationException>(() => new TerraformingMarsMaterial(TerraformingMarsMaterialKind.Plan, "hellas").Edit("New", false));
    }
}
