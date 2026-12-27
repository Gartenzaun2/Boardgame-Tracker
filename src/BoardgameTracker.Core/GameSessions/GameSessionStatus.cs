namespace BoardgameTracker.Core.GameSessions;

/// <summary>
/// Defines the persisted lifecycle states of a game session.
/// </summary>
public enum GameSessionStatus {
    Running = 1,
    Scoring = 2,
    Completed = 3
}

/// <summary>Running and scoring games can both be resumed and protect their group assignments.</summary>
public static class GameSessionStatusSets {
    public static IReadOnlyList<GameSessionStatus> Open { get; } = Array.AsReadOnly<GameSessionStatus>([GameSessionStatus.Running, GameSessionStatus.Scoring]);
}
