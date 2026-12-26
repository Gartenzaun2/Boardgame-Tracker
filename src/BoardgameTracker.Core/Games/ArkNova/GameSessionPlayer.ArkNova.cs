using BoardgameTracker.Core.Games.ArkNova.GameSessions;

namespace BoardgameTracker.Core.GameSessions;

public sealed partial class GameSessionPlayer
{
    /// <summary>Loaded explicitly for ArkNova queries.</summary>
    public ArkNovaGameSessionPlayer? ArkNova { get; private set; }
}
