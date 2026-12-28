using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.Core.Tests.Games.ArkNova.GameSessions.Scoring;

public sealed class ArkNovaTieBlockTests {
    [Fact(DisplayName = "Independent tie blocks expose only their own ranks")]
    public void IndependentTieBlocksExposeOnlyTheirOwnRanks() {
        Guid[] ids = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();
        int[] values = [120, 120, 110, 100, 100, 90];
        Dictionary<Guid, int> scoresByPlayerId = ids.Select((id, index) => (id, score: values[index])).ToDictionary(player => player.id, player => player.score);
        IReadOnlyDictionary<Guid, int> defaultPlacementsByPlayerId = PlacementRules.CreateDefaultPlacements(scoresByPlayerId);
        IReadOnlyList<TieBlock> blocks = TieBlock.Create(scoresByPlayerId, defaultPlacementsByPlayerId);

        Assert.Equal(2, blocks.Count);
        Assert.Equal([ids[0], ids[1]], blocks[0].PlayerIds);
        Assert.Equal([1, 2], blocks[0].AvailablePlacements);
        Assert.Equal([ids[3], ids[4]], blocks[1].PlayerIds);
        Assert.Equal([4, 5], blocks[1].AvailablePlacements);
        Assert.DoesNotContain(blocks, block => block.PlayerIds.Contains(ids[2]) || block.PlayerIds.Contains(ids[5]));
        Assert.Empty(blocks[0].AvailablePlacements.Intersect(blocks[1].AvailablePlacements));

        Assert.Equal(1, blocks[0].PlacementsByPlayerId[ids[0]]);
        Assert.Equal(1, blocks[0].PlacementsByPlayerId[ids[1]]);
        blocks[0].SelectPlacement(ids[0], 2);
        Assert.Equal(1, blocks[0].PlacementsByPlayerId[ids[1]]);
        Assert.Equal(2, blocks[0].PlacementsByPlayerId[ids[0]]);
        Assert.Equal(4, blocks[1].PlacementsByPlayerId[ids[3]]);
        Assert.Equal(4, blocks[1].PlacementsByPlayerId[ids[4]]);

        blocks[1].SelectPlacement(ids[3], 5);
        Assert.Equal(4, blocks[1].PlacementsByPlayerId[ids[4]]);
        Assert.Equal(5, blocks[1].PlacementsByPlayerId[ids[3]]);
        Assert.Equal(1, blocks[0].PlacementsByPlayerId[ids[1]]);
        Assert.Equal(2, blocks[0].PlacementsByPlayerId[ids[0]]);

        Assert.Throws<ArgumentOutOfRangeException>(() => blocks[0].SelectPlacement(ids[0], 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => blocks[1].SelectPlacement(ids[4], 2));
        Assert.Throws<ArgumentException>(() => blocks[0].SelectPlacement(ids[4], 1));

        Dictionary<Guid, int> resolvedPlacementsByPlayerId = defaultPlacementsByPlayerId.ToDictionary(player => player.Key, player => player.Value);
        foreach (TieBlock block in blocks) {
            foreach (KeyValuePair<Guid, int> placement in block.PlacementsByPlayerId)
                resolvedPlacementsByPlayerId[placement.Key] = placement.Value;
        }
        Assert.Equal([2, 1, 3, 5, 4, 6], ids.Select(playerId => resolvedPlacementsByPlayerId[playerId]));
        PlacementRules.ValidateResolution(scoresByPlayerId, resolvedPlacementsByPlayerId);
    }

    [Theory(DisplayName = "Three player block can resolve every order")]
    [InlineData(0, 1, 2)]
    [InlineData(0, 2, 1)]
    [InlineData(1, 0, 2)]
    [InlineData(1, 2, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(2, 1, 0)]
    public void ThreePlayerBlockCanResolveEveryOrder(int first, int second, int third) {
        Guid leader = Guid.NewGuid();
        Guid[] tiedPlayers = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Dictionary<Guid, int> scoresByPlayerId = new() { [leader] = 130 };
        foreach (Guid id in tiedPlayers)
            scoresByPlayerId[id] = 120;
        TieBlock block = Assert.Single(TieBlock.Create(scoresByPlayerId, PlacementRules.CreateDefaultPlacements(scoresByPlayerId)));
        Assert.Equal([2, 3, 4], block.AvailablePlacements);

        int[] order = [first, second, third];
        for (int index = 0; index < order.Length; index++) {
            block.SelectPlacement(tiedPlayers[order[index]], index + 2);
            Assert.Equal(index + 2, block.PlacementsByPlayerId[tiedPlayers[order[index]]]);
        }
        Assert.Equal(2, block.PlacementsByPlayerId[tiedPlayers[first]]);
        Assert.Equal(3, block.PlacementsByPlayerId[tiedPlayers[second]]);
        Assert.Equal(4, block.PlacementsByPlayerId[tiedPlayers[third]]);
        Assert.Equal([2, 3, 4], block.PlacementsByPlayerId.Values.Order());
    }

    [Theory(DisplayName = "Shared competition ranking remains allowed")]
    [InlineData(2, 2, 2)]
    [InlineData(2, 2, 4)]
    [InlineData(2, 3, 3)]
    [InlineData(2, 3, 4)]
    public void SharedCompetitionRankingRemainsAllowed(int a, int b, int c) {
        Guid leader = Guid.NewGuid();
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Dictionary<Guid, int> scoresByPlayerId = new() { [leader] = 130, [ids[0]] = 120, [ids[1]] = 120, [ids[2]] = 120 };
        IReadOnlyDictionary<Guid, int> defaultPlacementsByPlayerId = PlacementRules.CreateDefaultPlacements(scoresByPlayerId);
        TieBlock block = Assert.Single(TieBlock.Create(scoresByPlayerId, defaultPlacementsByPlayerId));
        Assert.All(block.PlacementsByPlayerId.Values, placement => Assert.Equal(2, placement));
        int[] selected = [a, b, c];
        for (int index = 0; index < ids.Length; index++)
            block.SelectPlacement(ids[index], selected[index]);

        Dictionary<Guid, int> resolvedPlacementsByPlayerId = new() { [leader] = 1 };
        foreach ((Guid playerId, int placement) in block.PlacementsByPlayerId)
            resolvedPlacementsByPlayerId[playerId] = placement;
        Assert.Equal(selected, ids.Select(playerId => resolvedPlacementsByPlayerId[playerId]));
        PlacementRules.ValidateResolution(scoresByPlayerId, resolvedPlacementsByPlayerId);

        block.SelectPlacement(ids[1], 2);
        block.SelectPlacement(ids[2], 2);
        Assert.All(block.PlacementsByPlayerId.Values, placement => Assert.Equal(2, placement));
    }

    [Fact(DisplayName = "Selecting the current unique assignment leaves it unchanged")]
    public void SelectingCurrentUniqueAssignmentLeavesItUnchanged() {
        Guid a = Guid.NewGuid();
        Guid b = Guid.NewGuid();
        Dictionary<Guid, int> scoresByPlayerId = new() { [a] = 100, [b] = 100 };
        TieBlock block = Assert.Single(TieBlock.Create(scoresByPlayerId, new Dictionary<Guid, int> { [a] = 2, [b] = 1 }));
        block.SelectPlacement(b, 1);
        Assert.Equal(1, block.PlacementsByPlayerId[b]);
        Assert.Equal(2, block.PlacementsByPlayerId[a]);
    }
}
