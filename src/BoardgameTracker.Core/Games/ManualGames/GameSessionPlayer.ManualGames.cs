using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.Core.GameSessions;

public sealed partial class GameSessionPlayer
{
    /// <summary>Loaded explicitly for ManualGames queries.</summary>
    public ManualGameSessionPlayer? Manual { get; private set; }
}
