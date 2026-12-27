using BoardgameTracker.Core.Games.ArkNova.GameSessions.Setup;

namespace BoardgameTracker.Core.Tests.Games.ArkNova.GameSessions.Setup;

public sealed class ArkNovaStartingPlayerRuleTests {
    [Fact(DisplayName = "The last ranked player starts next")]
    public void TheLastRankedPlayerStartsNext() {
        Guid anna = Guid.NewGuid();
        Guid ben = Guid.NewGuid();

        Guid? result = ArkNovaStartingPlayerRule.SelectFromPreviousPlacements(
        [
            new(anna, "Anna", 1),
            new(ben, "Ben", 3)
        ]);

        Assert.Equal(ben, result);
    }

    [Fact(DisplayName = "Names break ties for last place alphabetically")]
    public void NamesBreakTiesLastPlaceAlphabetically() {
        Guid zoe = Guid.NewGuid();
        Guid anna = Guid.NewGuid();
        Guid ben = Guid.NewGuid();

        Guid? result = ArkNovaStartingPlayerRule.SelectFromPreviousPlacements(
        [
            new(zoe, "Zoe", 1),
            new(ben, "Ben", 3),
            new(anna, "Anna", 3)
        ]);

        Assert.Equal(anna, result);
    }

    [Fact(DisplayName = "No previous placements yield no starting player")]
    public void NoPreviousPlacementsYieldNoStartingPlayer() {
        Assert.Null(ArkNovaStartingPlayerRule.SelectFromPreviousPlacements([]));
    }
}
