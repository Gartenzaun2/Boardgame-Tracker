using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.Core.Tests.Games.ManualGames;

public sealed class ManualHistoricalResultTests {
    private static ManualScoreInput[] Values(int?[] points, int?[] places)
        => points.Select((value, index) => new ManualScoreInput(Guid.NewGuid(), value, places[index])).ToArray();

    [Theory(DisplayName = "Historical modes retain recorded negatives and ties")]
    [InlineData(ManualResultMode.None, ManualPointsMode.None, null, null, null)]
    [InlineData(ManualResultMode.None, ManualPointsMode.PerPlayer, null, null, null)]
    [InlineData(ManualResultMode.Cooperative, ManualPointsMode.None, null, null, null)]
    [InlineData(ManualResultMode.Cooperative, ManualPointsMode.PerPlayer, null, null, null)]
    [InlineData(ManualResultMode.Cooperative, ManualPointsMode.Shared, null, null, null)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.None, 1, null, 1)]
    [InlineData(ManualResultMode.Winner, ManualPointsMode.PerPlayer, 1, null, 1)]
    [InlineData(ManualResultMode.Placements, ManualPointsMode.None, 1, 3, 3)]
    [InlineData(ManualResultMode.Placements, ManualPointsMode.PerPlayer, 1, 3, 3)]
    public void HistoricalModesRetainRecordedNegativesTies(ManualResultMode result, ManualPointsMode points, int? firstRank, int? secondRank, int? thirdRank) {
        ScoringRulesSnapshot snapshot = new(result, points, false, false, ManualPointsResultMode.Manual);
        ManualScoreInput[] values = Values(points == ManualPointsMode.PerPlayer ? [0, -2, int.MinValue] : [null, null, null], [firstRank, secondRank, thirdRank]);
        bool? won = result == ManualResultMode.Cooperative ? false : null;
        int? shared = points == ManualPointsMode.Shared ? -2 : null;
        ManualHistoricalResult form = ManualHistoricalResult.FromValues(values, snapshot, won, shared);
        Assert.Equal(result, form.ResultMode);
        Assert.Equal(points, form.PointsMode);
        Assert.Equal(result != ManualResultMode.None || points != ManualPointsMode.None, form.CanCorrect);
        if (form.CanCorrect)
            form.ValidateCorrection(values, snapshot, won, shared);
        else
            Assert.Throws<ArgumentException>(() => form.ValidateCorrection(values, snapshot));
        Assert.Throws<ArgumentException>(() => ManualHistoricalResult.FromValues(values.Select(value => value with { Points = points == ManualPointsMode.PerPlayer ? null : 0 }).ToArray(), snapshot, won, shared));
    }

    [Theory(DisplayName = "All first places keep explicit historical mode")]
    [InlineData(ManualResultMode.Winner)]
    [InlineData(ManualResultMode.Placements)]
    public void AllFirstPlacesKeepExplicitHistoricalMode(ManualResultMode result) {
        ScoringRulesSnapshot snapshot = new(result, ManualPointsMode.None, false, true, ManualPointsResultMode.Manual);
        ManualScoreInput[] values = Values([null, null, null], [1, 1, 1]);
        ManualHistoricalResult form = ManualHistoricalResult.FromValues(values, snapshot);
        Assert.Equal(result, form.ResultMode);
        form.ValidateCorrection(values, snapshot);
        Assert.Throws<ArgumentException>(() => form.ValidateCorrection(values, snapshot with { ResultMode = result == ManualResultMode.Winner ? ManualResultMode.Placements : ManualResultMode.Winner }));
    }

    [Fact(DisplayName = "Invalid historical data is rejected instead of reinterpreted")]
    public void InvalidHistoricalDataIsRejectedInsteadOfReinterpreted() {
        ScoringRulesSnapshot none = new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual);
        Assert.Throws<ArgumentException>(() => ManualHistoricalResult.FromValues(Values([0, null], [null, null]), none));
        Assert.Throws<ArgumentException>(() => ManualHistoricalResult.FromValues(Values([null, null], [1, null]), none));
        ScoringRulesSnapshot full = new(ManualResultMode.Placements, ManualPointsMode.None, false, true, ManualPointsResultMode.Manual);
        foreach (int?[] ranks in new int?[][] { [2, null], [2, 2], [1, 3] })
            Assert.Throws<ArgumentException>(() => ManualHistoricalResult.FromValues(Values([null, null], ranks), full));
        Assert.Throws<ArgumentException>(() => ManualHistoricalResult.FromValues(Values([null, null], [null, null]), none, true));
        Assert.Throws<ArgumentException>(() => ManualHistoricalResult.FromValues(Values([null, null], [null, null]), none, sharedPoints: 0));
    }

    [Fact(DisplayName = "Correction changes only the modification time of completed games")]
    public void CorrectionChangesOnlyModificationTimeCompletedGames() {
        DateTimeOffset start = DateTimeOffset.UtcNow.AddHours(-2);
        GameSession gameSession = new(Guid.NewGuid(), Guid.NewGuid(), start, [Guid.NewGuid()]);
        Assert.Throws<InvalidOperationException>(() => gameSession.RecordHistoricalCorrection(start));
        gameSession.BeginScoring(start.AddHours(1));
        Assert.Throws<InvalidOperationException>(() => gameSession.RecordHistoricalCorrection(start.AddHours(1)));
        gameSession.Complete(start.AddMinutes(90));
        gameSession.RecordHistoricalCorrection(start.AddHours(2));
        Assert.Equal(GameSessionStatus.Completed, gameSession.Status);
        Assert.Equal(start, gameSession.StartedAt);
        Assert.Equal(start.AddHours(1), gameSession.EndedAt);
        Assert.Equal(start.AddHours(2), gameSession.ModifiedAt);
    }
}
