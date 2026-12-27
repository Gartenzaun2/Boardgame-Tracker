using BoardgameTracker.App.LiveGames;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;

namespace BoardgameTracker.App.Games.TerraformingMars;

/// <summary>Publishes the same seating route and progress token used on the running page.</summary>
public sealed class TerraformingMarsLiveGameExtension(TerraformingMarsSessionQuery query, TerraformingMarsRunningGameSessionUseCase running) : ILiveGameExtension {
    public bool CanHandle(string gameKey) => gameKey == TerraformingMarsGame.Key;

    public Task<bool> AdvanceAsync(LiveGameReference reference)
        => running.AdvanceAsync(reference.SessionId, reference.Revision!.Value, reference.ModifiedAt);

    public async Task<IReadOnlyList<LiveGameItem>> GetItemsAsync(RunningSession session) {
        TerraformingMarsGameSession? detail = await query.GetAsync(session.Id);
        if (detail?.CaptureGenerations != true || detail.Session.Status != GameSessionStatus.Running
            || detail.Session.ModifiedAt != session.ModifiedAt)
            return [];

        return [new($"G{detail.Generations.Count + 1}", 1, true, !(detail.LockedUntil > DateTimeOffset.UtcNow),
            "advance", detail.Revision, Route(detail), AppResources.MarsAdvance, detail.LockedUntil)];
    }

    private static string Route(TerraformingMarsGameSession detail) {
        string[] names = [.. detail.Session.Players.OrderBy(player => player.Order).Select(player => player.Player.Name)];
        IReadOnlyList<string> route = detail.GetRoute(names);
        if (route.Count == 1)
            return string.Format(AppResources.MarsStart, route[0]);

        return string.Join(" → ", route);
    }
}
