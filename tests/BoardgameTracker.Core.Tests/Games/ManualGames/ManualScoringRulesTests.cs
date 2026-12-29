using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.Core.Tests.Games.ManualGames;

public sealed class ManualScoringRulesTests {
    public static IEnumerable<object[]> CooperativeCases() {
        foreach (ManualPointsMode mode in Enum.GetValues<ManualPointsMode>())
            foreach (bool won in new[] { false, true })
                foreach (int points in new[] { int.MinValue, -1, 0, 1, int.MaxValue })
                    yield return [mode, won, points];
    }

    [Theory(DisplayName = "Cooperative results require matching points without individual winners")]
    [MemberData(nameof(CooperativeCases))]
    public void CooperativeResultsRequireMatchingPointsWithoutIndividualWinners(ManualPointsMode mode, bool won, int points) {
        ScoringRulesSnapshot rules = Rules(new(ManualResultMode.Cooperative, mode));
        ManualScoreInput[] values = Values(mode == ManualPointsMode.PerPlayer ? [points, 0] : [null, null], [null, null]);
        int? shared = mode == ManualPointsMode.Shared ? points : null;
        Assert.Equal(ManualDecisionKind.None, ManualScoringRules.GetDecision(rules, values).Kind);
        Assert.All(ManualScoringRules.ResolveFinal(rules, values, won, shared).Values, Assert.Null);
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, values, null, shared));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, [values[0] with { Placement = 1 }, values[1]], won, shared));
        if (mode == ManualPointsMode.Shared)
            Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, values, won));
        if (mode == ManualPointsMode.PerPlayer)
            Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, [values[0] with { Points = null }, values[1]], won));
        if (mode != ManualPointsMode.PerPlayer)
            Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, [values[0] with { Points = 0 }, values[1]], won, shared));
        if (mode != ManualPointsMode.Shared)
            Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, values, won, 0));
        if (mode != ManualPointsMode.None && points < 0)
            Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules with { AllowNegativePoints = false }, values, won, shared));
    }

    [Fact(DisplayName = "Automatic ranking keeps first place while allowing gaps")]
    public void AutomaticRankingKeepsFirstPlaceWhileAllowingGaps() {
        ScoringRulesSnapshot rules = Rules(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, true, ManualPointsResultMode.Highest, false, false));
        ManualScoreInput[] values = Values([100, 100, 100, 60], [1, 3, 3, null]);
        IReadOnlyDictionary<Guid, int?> result = ManualScoringRules.ResolveFinal(rules, values);
        Assert.Equal(new int?[] { 1, 3, 3, 4 }, values.Select(player => result[player.PlayerId]));
        ManualScoreInput[] withoutWinner = [values[0] with { Placement = 3 }, .. values.Skip(1)];
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, withoutWinner));
    }

    [Theory(DisplayName = "Automatic placements allow shared ranks and gaps inside point block")]
    [InlineData(2, 2)]
    [InlineData(2, 3)]
    [InlineData(3, 3)]
    public void AutomaticPlacementsAllowSharedRanksAndGapsInsidePointBlock(int second, int third) {
        ScoringRulesSnapshot rules = Rules(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, true, ManualPointsResultMode.Highest, false, false));
        ManualScoreInput[] values = Values([100, 80, 80, 60], [null, second, third, null]);
        IReadOnlyDictionary<Guid, int?> result = ManualScoringRules.ResolveFinal(rules, values);
        Assert.Equal(new int?[] { 1, second, third, 4 }, values.Select(player => result[player.PlayerId]));
    }

    [Fact(DisplayName = "Automatic rankings protect independent blocks from invalid decisions")]
    public void AutomaticRankingsProtectIndependentBlocksFromInvalidDecisions() {
        ScoringRulesSnapshot rules = Rules(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, true, ManualPointsResultMode.Highest, false, false));
        ManualScoreInput[] values = Values([100, 80, 80, 60, 60, 20], [null, 3, 3, 5, 5, null]);
        IReadOnlyDictionary<Guid, int?> result = ManualScoringRules.ResolveFinal(rules, values);
        Assert.Equal(new int?[] { 1, 3, 3, 5, 5, 6 }, values.Select(player => result[player.PlayerId]));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules with { AllowTies = false }, values));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, [values[0], values[1] with { Placement = 4 }, .. values.Skip(2)]));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, [values[0], values[1] with { Placement = null }, .. values.Skip(2)]));
    }

    private static ScoringRulesSnapshot Rules(ManualGameOptions options)
        => new ManualGame(new Game(ManualGame.CreateKey(), "Game", "G", 1, 12), options).CaptureScoringRules();

    private static ManualScoreInput[] Values(int?[] points, int?[] ranks)
        => points.Select((value, index) => new ManualScoreInput(Guid.NewGuid(), value, ranks[index])).ToArray();

    public static IEnumerable<object[]> Combinations() {
        yield return [new ManualGameOptions(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual, false, false), new int?[] { null, null }, new int?[] { null, null }, new int?[] { null, null }];
        yield return [new ManualGameOptions(ManualResultMode.None, ManualPointsMode.PerPlayer, true, false, ManualPointsResultMode.Manual, false, false), new int?[] { 0, -2 }, new int?[] { null, null }, new int?[] { null, null }];
        yield return [new ManualGameOptions(ManualResultMode.Winner, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual, false, false), new int?[] { null, null }, new int?[] { null, 1 }, new int?[] { null, 1 }];
        yield return [new ManualGameOptions(ManualResultMode.Placements, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual, false, false), new int?[] { null, null }, new int?[] { 2, 1 }, new int?[] { 2, 1 }];
        yield return [new ManualGameOptions(ManualResultMode.Winner, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Manual, false, false), new int?[] { 2, 1 }, new int?[] { null, 1 }, new int?[] { null, 1 }];
        yield return [new ManualGameOptions(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Manual, false, false), new int?[] { 2, 1 }, new int?[] { 2, 1 }, new int?[] { 2, 1 }];
        foreach (ManualPointsResultMode direction in new[] { ManualPointsResultMode.Highest, ManualPointsResultMode.Lowest }) {
            yield return [new ManualGameOptions(ManualResultMode.Winner, ManualPointsMode.PerPlayer, false, false, direction, false, false),
                new int?[] { 2, 1 }, new int?[] { null, null }, direction == ManualPointsResultMode.Highest ? new int?[] { 1, null } : new int?[] { null, 1 }];
            yield return [new ManualGameOptions(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, false, direction, false, false),
                new int?[] { 2, 1 }, new int?[] { null, null }, direction == ManualPointsResultMode.Highest ? new int?[] { 1, 2 } : new int?[] { 2, 1 }];
        }
    }

    [Theory(DisplayName = "Every result kind uses only its snapshot")]
    [MemberData(nameof(Combinations))]
    public void EveryResultKindUsesOnlyItsSnapshot(ManualGameOptions options, int?[] points, int?[] ranks, int?[] expected) {
        ManualScoreInput[] values = Values(points, ranks);
        IReadOnlyDictionary<Guid, int?> result = ManualScoringRules.ResolveFinal(Rules(options), values);
        Assert.Equal(expected, values.Select(player => result[player.PlayerId]));
    }

    [Theory(DisplayName = "Only top scorers can win within configured tie limits")]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyTopScorersCanWinWithinConfiguredTieLimits(bool ties) {
        ScoringRulesSnapshot rules = Rules(new(ManualResultMode.Winner, ManualPointsMode.PerPlayer, false, ties, ManualPointsResultMode.Highest, false, false));
        ManualScoreInput[] values = Values([10, 10, 5, 5], [1, ties ? 1 : null, null, null]);
        ManualDecision decision = ManualScoringRules.GetDecision(rules, values);
        Assert.Equal(ManualDecisionKind.WinnerTie, decision.Kind);
        Assert.Equal(values.Take(2).Select(player => player.PlayerId), decision.Blocks.Single().PlayerIds);
        Assert.Equal(ties ? 2 : 1, ManualScoringRules.ResolveFinal(rules, values).Count(player => player.Value == 1));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, values.Select(player => player with { Placement = null }).ToArray()));
        values[2] = values[2] with { Placement = 1 };
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, values));
    }

    [Theory(DisplayName = "Independent point blocks preserve competition ranks")]
    [InlineData(false)]
    [InlineData(true)]
    public void IndependentPointBlocksPreserveCompetitionRanks(bool ties) {
        ScoringRulesSnapshot rules = Rules(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, ties, ManualPointsResultMode.Highest, false, false));
        ManualScoreInput[] values = Values([100, 80, 80, 60, 60, 20], [null, 2, 3, 4, ties ? 4 : 5, null]);
        ManualDecision decision = ManualScoringRules.GetDecision(rules, values);
        Assert.Equal(new[] { 2, 4 }, decision.Blocks.Select(block => block.FirstRank));
        IReadOnlyDictionary<Guid, int?> resolved = ManualScoringRules.ResolveFinal(rules, values);
        Assert.Equal(new int?[] { 1, 2, 3, 4, ties ? 4 : 5, 6 }, values.Select(player => resolved[player.PlayerId]));
        values[1] = values[1] with { Placement = 1 };
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, values));
    }

    [Fact(DisplayName = "Lowest score keeps unassigned ties undecided until both players have distinct ranks")]
    public void ResolveLowestScoreTie() {
        ScoringRulesSnapshot rules = Rules(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, false, ManualPointsResultMode.Lowest));
        ManualScoreInput[] values = Values([4, -2, 0, -2], [null, 2, null, null]);
        ManualDecision decision = ManualScoringRules.GetDecision(rules, values);
        Assert.Equal(ManualDecisionKind.PlacementTies, decision.Kind);
        Assert.Equal([values[1].PlayerId, values[3].PlayerId], Assert.Single(decision.Blocks).PlayerIds);

        ManualScoringRules.ValidateDraft(rules, values);
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, values));
        values[3] = values[3] with { Placement = 2 };
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, values));

        values[3] = values[3] with { Placement = 1 };
        IReadOnlyDictionary<Guid, int?> result = ManualScoringRules.ResolveFinal(rules, values);
        Assert.Equal(new int?[] { 4, 2, 3, 1 }, values.Select(player => result[player.PlayerId]));
    }

    [Fact(DisplayName = "Manual ranking rejects dense ranks, forbidden ties and incomplete results")]
    public void ManualRankingRejectsDenseRanksForbiddenTiesIncompleteResults() {
        ScoringRulesSnapshot ties = Rules(new(ManualResultMode.Placements, ManualPointsMode.None, false, true, ManualPointsResultMode.Manual, false, false));
        ManualScoreInput[] values = Values([null, null, null], [1, 1, 3]);
        Assert.Equal(3, ManualScoringRules.ResolveFinal(ties, values).Count);
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(ties, [values[0], values[1], values[2] with { Placement = 2 }]));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(ties with { AllowTies = false }, values));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(ties, [values[0], values[1], values[2] with { Placement = null }]));
    }

    [Fact(DisplayName = "Missing, zero, negative and extreme points stay distinct")]
    public void MissingZeroNegativeExtremePointsStayDistinct() {
        ScoringRulesSnapshot rules = Rules(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, false, ManualPointsResultMode.Lowest, false, false));
        ManualScoreInput[] values = Values([int.MinValue, 0, int.MaxValue], [null, null, null]);
        Assert.Equal(new int?[] { 1, 2, 3 }, values.Select(player => ManualScoringRules.ResolveFinal(rules, values)[player.PlayerId]));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules with { AllowNegativePoints = false }, values));
        values[0] = values[0] with { Points = null };
        ManualScoringRules.ValidateDraft(rules, values);
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(rules, values));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(Rules(new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual)), Values([0], [null])));
        Assert.Throws<ArgumentException>(() => ManualScoringRules.ResolveFinal(Rules(new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual)), Values([null], [1])));
    }
}
