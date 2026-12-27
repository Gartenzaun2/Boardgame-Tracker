using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.Core.GameSessions;

public sealed partial class GameSessionPlayer
{
    public void SetManualPoints(int? points)
    {
        if (Manual is not null)
            Manual.SetPoints(points);
        else if (points.HasValue)
            Manual = new(GameSessionId, PlayerId, points);
    }

    /// <summary>Loaded explicitly for ManualGames queries.</summary>
    public ManualGameSessionPlayer? Manual { get; private set; }
}
