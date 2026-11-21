namespace BoardgameTracker.Core.Games.ManualGames;

public enum ManualHistoricalPlacements { None, Winners, Full }

/// <summary>Historical modes belong to the session; current game settings never reinterpret them.</summary>
public sealed record ManualHistoricalResult(ManualResultMode ResultMode, ManualPointsMode PointsMode) {
    public bool HasPoints => PointsMode == ManualPointsMode.PerPlayer;
    public ManualHistoricalPlacements Placements => ResultMode switch {
        ManualResultMode.Winner => ManualHistoricalPlacements.Winners,
        ManualResultMode.Placements => ManualHistoricalPlacements.Full,
        _ => ManualHistoricalPlacements.None
    };
    public bool CanCorrect => PointsMode != ManualPointsMode.None || ResultMode != ManualResultMode.None;

    // Corrections retain recorded modes and never derive new placements from changed points.
    public ScoringRulesSnapshot EditingRules => new(ResultMode, PointsMode, PointsMode != ManualPointsMode.None,
        ResultMode is ManualResultMode.Winner or ManualResultMode.Placements, ManualPointsResultMode.Manual);

    public static ManualHistoricalResult FromValues(IReadOnlyList<ManualScoreInput> values, ScoringRulesSnapshot snapshot,
        bool? cooperativeWon = null, int? sharedPoints = null) {
        ManualHistoricalResult form = new(snapshot.ResultMode, snapshot.PointsMode);
        form.ValidateValues(values, cooperativeWon, sharedPoints);
        return form;
    }

    public void ValidateCorrection(IReadOnlyList<ManualScoreInput> values, ScoringRulesSnapshot snapshot,
        bool? cooperativeWon = null, int? sharedPoints = null) {
        if (!CanCorrect || ResultMode != snapshot.ResultMode || PointsMode != snapshot.PointsMode)
            throw new ArgumentException("The historical result form must remain unchanged.");
        ValidateValues(values, cooperativeWon, sharedPoints);
    }

    private void ValidateValues(IReadOnlyList<ManualScoreInput> values, bool? cooperativeWon, int? sharedPoints) {
        if (!Enum.IsDefined(ResultMode) || !Enum.IsDefined(PointsMode)
            || PointsMode == ManualPointsMode.Shared && ResultMode != ManualResultMode.Cooperative)
            throw new ArgumentException("Invalid historical modes.");
        if (values.Count == 0 || values.Any(player => player.PlayerId == Guid.Empty)
            || values.Select(player => player.PlayerId).Distinct().Count() != values.Count)
            throw new ArgumentException("Each participant must occur exactly once.");
        if (values.Any(player => player.Points.HasValue != (PointsMode == ManualPointsMode.PerPlayer))
            || sharedPoints.HasValue != (PointsMode == ManualPointsMode.Shared)
            || cooperativeWon.HasValue != (ResultMode == ManualResultMode.Cooperative))
            throw new ArgumentException("Historical points and outcome must match their recorded modes.");
        switch (ResultMode) {
            case ManualResultMode.None:
            case ManualResultMode.Cooperative:
                if (values.Any(player => player.Placement.HasValue))
                    throw new ArgumentException("This historical result has no individual placements.");
                break;
            case ManualResultMode.Winner:
                if (values.Any(player => player.Placement is not (null or 1)) || !values.Any(player => player.Placement == 1))
                    throw new ArgumentException("A winner result requires at least one winner and no other ranks.");
                break;
            case ManualResultMode.Placements:
                // Historical corrections preserve shared ranks and gaps, even if today's settings forbid ties.
                if (values.Any(player => player.Placement is not int rank || rank < 1 || rank > values.Count)
                    || !values.Any(player => player.Placement == 1))
                    throw new ArgumentException("Full placements require a valid rank for every participant and a first place.");
                break;
        }
    }
}
