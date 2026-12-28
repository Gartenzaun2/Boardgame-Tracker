using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Tests.Games.ArkNova.GameSessions.Scoring;

public sealed class ArkNovaPlacementRulesTests {
    [Fact(DisplayName = "Tied players can share the higher numbered place without compacting ranks")]
    public void TiedPlayersCanShareHigherNumberedPlaceWithoutCompactingRanks() {
        Guid a = Guid.NewGuid();
        Guid b = Guid.NewGuid();
        Guid c = Guid.NewGuid();
        Guid d = Guid.NewGuid();
        Dictionary<Guid, int> scoresByPlayerId = new() { [a] = 102, [b] = 96, [c] = 96, [d] = 80 };
        PlacementRules.ValidateResolution(scoresByPlayerId, new Dictionary<Guid, int> { [a] = 1, [b] = 3, [c] = 3, [d] = 4 });
        Assert.Throws<ArgumentException>(() => PlacementRules.ValidateResolution(scoresByPlayerId,
            new Dictionary<Guid, int> { [a] = 1, [b] = 4, [c] = 3, [d] = 4 }));
    }

    [Fact(DisplayName = "Equal scores share a place and skip the following rank")]
    public void EqualScoresSharePlaceSkipFollowingRank() {
        Guid anna = Guid.NewGuid();
        Guid paul = Guid.NewGuid();
        Guid joseph = Guid.NewGuid();
        Guid maria = Guid.NewGuid();
        Dictionary<Guid, int> scoresByPlayerId = new() {
            [anna] = 108,
            [paul] = 99,
            [joseph] = 99,
            [maria] = 82
        };

        IReadOnlyDictionary<Guid, int> placementsByPlayerId = PlacementRules.CreateDefaultPlacements(scoresByPlayerId);

        Assert.Equal(1, placementsByPlayerId[anna]);
        Assert.Equal(2, placementsByPlayerId[paul]);
        Assert.Equal(2, placementsByPlayerId[joseph]);
        Assert.Equal(4, placementsByPlayerId[maria]);
    }

    [Fact(DisplayName = "Ties may remain shared or be resolved")]
    public void TiesMayRemainSharedOrBeResolved() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        Dictionary<Guid, int> scoresByPlayerId = new() { [first] = 10, [second] = 5, [third] = 5 };

        PlacementRules.ValidateResolution(scoresByPlayerId, new Dictionary<Guid, int> {
            [first] = 1, [second] = 2, [third] = 2
        });
        PlacementRules.ValidateResolution(scoresByPlayerId, new Dictionary<Guid, int> {
            [first] = 1, [second] = 2, [third] = 3
        });
    }

    [Fact(DisplayName = "Resolving ties cannot move an untied player")]
    public void ResolvingTiesCannotMoveUntiedPlayer() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Dictionary<Guid, int> scoresByPlayerId = new() { [first] = 10, [second] = 5 };

        Assert.Throws<ArgumentException>(() => PlacementRules.ValidateResolution(scoresByPlayerId,
            new Dictionary<Guid, int> { [first] = 2, [second] = 1 }));
    }

    [Fact(DisplayName = "Three tied players can split into valid subgroups")]
    public void ThreeTiedPlayersCanSplitIntoValidSubgroups() {
        Guid a = Guid.NewGuid();
        Guid b = Guid.NewGuid();
        Guid c = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        Dictionary<Guid, int> scoresByPlayerId = new() { [winner] = 10, [a] = 5, [b] = 5, [c] = 5 };

        PlacementRules.ValidateResolution(scoresByPlayerId, new Dictionary<Guid, int> {
            [winner] = 1, [a] = 2, [b] = 2, [c] = 4
        });
        PlacementRules.ValidateResolution(scoresByPlayerId, new Dictionary<Guid, int> {
            [winner] = 1, [a] = 2, [b] = 3, [c] = 3
        });
    }
}
