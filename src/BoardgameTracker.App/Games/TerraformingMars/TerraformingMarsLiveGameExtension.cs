using BoardgameTracker.App.LiveGames;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;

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

    public async Task<LiveGameContent?> GetContentAsync(RunningSession session) {
        TerraformingMarsGameSession? detail = await _sessionQuery.GetAsync(session.Id);
        if (detail?.CaptureGenerations != true || detail.Session.Status != GameSessionStatus.Running
            || detail.Session.ModifiedAt != session.ModifiedAt)
            return null;

        return new($"G{detail.Generations.Count + 1}", "MarsStatus", FormatRoute(detail), AppResources.MarsAdvance, detail.Revision, detail.LockedUntil);
    }

    private static string FormatRoute(TerraformingMarsGameSession detail) {
        string[] names = [.. detail.Session.Players.OrderBy(player => player.Order).Select(player => player.Player.Name)];
        IReadOnlyList<string> route = detail.GetRoute(names);
        if (route.Count == 1)
            return string.Format(AppResources.MarsStart, route[0]);

        return string.Join(" → ", route);
    }
}
