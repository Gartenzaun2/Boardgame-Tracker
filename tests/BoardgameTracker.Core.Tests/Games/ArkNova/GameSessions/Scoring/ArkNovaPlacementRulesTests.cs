using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions.Scoring;

namespace BoardgameTracker.Core.Tests.Games.ArkNova.GameSessions.Scoring;

public sealed class ArkNovaPlacementRulesTests {
    [Fact(DisplayName = "Tied players can share the higher numbered place without compacting ranks")]
    public void TiedPlayersCanShareHigherNumberedPlaceWithoutCompactingRanks() {
        Guid a = Guid.NewGuid();
        Guid b = Guid.NewGuid();
        Guid c = Guid.NewGuid();
        Guid d = Guid.NewGuid();
        Dictionary<Guid, int> scores = new() { [a] = 102, [b] = 96, [c] = 96, [d] = 80 };
        ArkNovaPlacementRules.ValidateResolution(scores, new Dictionary<Guid, int> { [a] = 1, [b] = 3, [c] = 3, [d] = 4 });
        Assert.Throws<ArgumentException>(() => ArkNovaPlacementRules.ValidateResolution(scores,
            new Dictionary<Guid, int> { [a] = 1, [b] = 4, [c] = 3, [d] = 4 }));
    }

    [Fact(DisplayName = "Equal scores share a place and skip the following rank")]
    public void EqualScoresSharePlaceSkipFollowingRank() {
        Guid anna = Guid.NewGuid();
        Guid paul = Guid.NewGuid();
        Guid joseph = Guid.NewGuid();
        Guid maria = Guid.NewGuid();
        Dictionary<Guid, int> scores = new() {
            [anna] = 108,
            [paul] = 99,
            [joseph] = 99,
            [maria] = 82
        };

        IReadOnlyDictionary<Guid, int> result = ArkNovaPlacementRules.CreateDefaultPlacements(scores);

        Assert.Equal(1, result[anna]);
        Assert.Equal(2, result[paul]);
        Assert.Equal(2, result[joseph]);
        Assert.Equal(4, result[maria]);
    }

    [Fact(DisplayName = "Ties may remain shared or be resolved")]
    public void TiesMayRemainSharedOrBeResolved() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        Dictionary<Guid, int> scores = new() { [first] = 10, [second] = 5, [third] = 5 };

        ArkNovaPlacementRules.ValidateResolution(scores, new Dictionary<Guid, int> {
            [first] = 1, [second] = 2, [third] = 2
        });
        ArkNovaPlacementRules.ValidateResolution(scores, new Dictionary<Guid, int> {
            [first] = 1, [second] = 2, [third] = 3
        });
    }

    [Fact(DisplayName = "Resolving ties cannot move an untied player")]
    public void ResolvingTiesCannotMoveUntiedPlayer() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Dictionary<Guid, int> scores = new() { [first] = 10, [second] = 5 };

        Assert.Throws<ArgumentException>(() => ArkNovaPlacementRules.ValidateResolution(
            scores,
            new Dictionary<Guid, int> { [first] = 2, [second] = 1 }));
    }

    [Fact(DisplayName = "Three tied players can split into valid subgroups")]
    public void ThreeTiedPlayersCanSplitIntoValidSubgroups() {
        Guid a = Guid.NewGuid();
        Guid b = Guid.NewGuid();
        Guid c = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        Dictionary<Guid, int> scores = new() { [winner] = 10, [a] = 5, [b] = 5, [c] = 5 };

        ArkNovaPlacementRules.ValidateResolution(scores, new Dictionary<Guid, int> {
            [winner] = 1, [a] = 2, [b] = 2, [c] = 4
        });
        ArkNovaPlacementRules.ValidateResolution(scores, new Dictionary<Guid, int> {
            [winner] = 1, [a] = 2, [b] = 3, [c] = 3
        });
    }
}
