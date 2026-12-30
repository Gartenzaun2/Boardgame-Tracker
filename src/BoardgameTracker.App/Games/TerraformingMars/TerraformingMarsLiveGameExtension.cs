using BoardgameTracker.App.LiveGames;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.App.Games.TerraformingMars;

/// <summary>Publishes the same seating route and progress token used on the running page.</summary>
public sealed class TerraformingMarsLiveGameExtension : ILiveGameExtension {
    private readonly TerraformingMarsSessionQuery _sessionQuery;
    private readonly TerraformingMarsRunningGameSessionUseCase _runningGameSessionUseCase;

    public TerraformingMarsLiveGameExtension(TerraformingMarsSessionQuery sessionQuery, TerraformingMarsRunningGameSessionUseCase runningGameSessionUseCase) {
        _sessionQuery = sessionQuery;
        _runningGameSessionUseCase = runningGameSessionUseCase;
    }

    public bool CanHandle(string gameKey)
        => gameKey == TerraformingMarsGame.Key;

    public async Task<bool> HandleActionAsync(LiveGameReference reference) {
        if (reference.Revision is not long revision)
            return false;

        return await _runningGameSessionUseCase.AdvanceAsync(reference.SessionId, revision, reference.ModifiedAt);
    }

    public async Task<LiveGameContent?> GetContentAsync(RunningGameSession gameSession) {
        TerraformingMarsGameSession? tfmSession = await _sessionQuery.GetRunningAsync(gameSession.Id);
        if (tfmSession?.CaptureGenerations != true
            || tfmSession.GameSession.ModifiedAt != gameSession.ModifiedAt)
            return null;

        return new($"G{tfmSession.Generations.Count + 1}", "MarsStatus", FormatRoute(tfmSession), AppResources.MarsAdvance, tfmSession.Revision, tfmSession.LockedUntil);
    }

    private static string FormatRoute(TerraformingMarsGameSession tfmSession) {
        string[] names = [.. tfmSession.GameSession.Players.OrderBy(sessionPlayer => sessionPlayer.Order).Select(sessionPlayer => sessionPlayer.Player.Name)];
        IReadOnlyList<string> route = tfmSession.GetRoute(names);
        if (route.Count == 1)
            return string.Format(AppResources.MarsStart, route[0]);

        return string.Join(" → ", route);
    }
}
