using BoardgameTracker.Core.GameSessions;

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

    /// <summary>
    /// Keeps the recorded result and points modes while allowing corrections to enter negative scores
    /// and shared ranks where applicable. Placements remain manual so changing points cannot silently
    /// reorder the historical result.
    /// </summary>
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
                PlacementRules.ValidateWinners(values.Select(player => player.Placement).ToArray(), allowTies: true, complete: true);
                break;
            case ManualResultMode.Placements:
                // Historical corrections preserve shared ranks and gaps, even if today's settings forbid ties.
                PlacementRules.ValidateFullResult(values.Select(player => player.Placement).ToArray(), allowTies: true, requireCompetitionRanks: false);
                break;
        }
    }
}
