using BoardgameTracker.Core.Games.ArkNova.GameSessions;

namespace BoardgameTracker.Core.GameSessions;

public sealed partial class GameSessionPlayer
{
    public void SelectZooPlan(int number)
    {
        if (ArkNova is not null)
            throw new InvalidOperationException("The zoo plan is already recorded.");
        ArkNova = new(GameSessionId, PlayerId, number);
    }

    /// <summary>Loaded explicitly for ArkNova queries.</summary>
    public ArkNovaGameSessionPlayer? ArkNova { get; private set; }
}
