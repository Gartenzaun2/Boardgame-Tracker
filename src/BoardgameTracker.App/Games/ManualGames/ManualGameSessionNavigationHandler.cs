using BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Preparation;
using BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Running;
using BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Result;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.App.Games.ManualGames;

/// <summary>Resolves dynamic manual game keys and restores the correct preparation, running or scoring route.</summary>
public sealed class ManualGameSessionNavigationHandler(ManualSessionQuery query,
    CompleteManualGameSessionUseCase complete,
    BoardgameTracker.App.LiveGames.LiveGameCoordinator? liveGames = null) : IGameSessionNavigationHandler, IGameSessionResumeHandler {
    public const string CorrectionParameter = "ManualCorrection";
    public const string CorrectionRoute = "ManualCorrectionPage";
    public const string PointsRoute = "ManualPointsPage";
    public const string DecisionRoute = "ManualDecisionPage";
    public const string PointsStepParameter = "ManualPointsStep";
    public bool CanHandle(string gameKey)
        => ManualGame.MatchesKey(gameKey);

    private async Task<string> ResolveRouteAsync(ManualGameSession manualSession) {
        if (manualSession.GameSession.Status == GameSessionStatus.Running)
            return nameof(ManualRunningPage);
        if (manualSession.GameSession.Status == GameSessionStatus.Completed)
            return nameof(ManualResultPage);
        ScoringRulesSnapshot rules = manualSession.ScoringRulesSnapshot;
        if (rules.PointsMode == ManualPointsMode.None && rules.ResultMode == ManualResultMode.None) {
            await complete.CompleteAsync(manualSession.GameSessionId);
            return nameof(ManualResultPage);
        }
        ManualScoreInput[] inputs = manualSession.GetScoreInputs();
        ManualDecision decision = ManualScoringRules.GetDecision(rules, inputs);
        bool needsPoints = rules.PointsMode == ManualPointsMode.PerPlayer
            && (inputs.Any(player => player.Points == null) || decision.Kind == ManualDecisionKind.None);
        return rules.ResultMode == ManualResultMode.Cooperative || needsPoints ? PointsRoute : DecisionRoute;
    }

    private static ShellNavigationQueryParameters Parameters(Guid id, string route)
        => new() {
            [NavigationParameters.GameSessionId] = id,
            [PointsStepParameter] = route == PointsRoute
        };

    public async Task OpenGameSessionAsync(Guid gameSessionId, bool fromPreparation = false) {
        ManualGameSession manualSession = await query.GetAsync(gameSessionId) ?? throw new InvalidOperationException("Manual session not found.");
        if (fromPreparation && manualSession.GameSession.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("The previous game session is not completed.");

        string route = await ResolveRouteAsync(manualSession);
        await NavigateToGameSessionAsync(gameSessionId, manualSession.GameSession.Game.Key, manualSession.GameSession.Status, route, fromPreparation);
    }

    private async Task NavigateToGameSessionAsync(Guid gameSessionId, string gameKey, GameSessionStatus status, string route, bool fromPreparation = false) {
        if (status == GameSessionStatus.Running && liveGames != null)
            await liveGames.SelectAsync(gameSessionId);
        ShellNavigationQueryParameters parameters = Parameters(gameSessionId, route);
        if (status == GameSessionStatus.Completed)
            parameters[NavigationParameters.ResultIsHistorical] = true;
        if (Shell.Current is AppShell shell) {
            await shell.OpenGameSessionPageAsync(route, parameters, gameKey,
                status != GameSessionStatus.Completed ? gameSessionId : null, fromPreparation);
        } else
            await Shell.Current.GoToAsync(route, false, parameters);
    }

    public async Task OpenCorrectionAsync(Guid gameSessionId) {
        ManualGameSession manualSession = await query.GetAsync(gameSessionId) ?? throw new InvalidOperationException("Manual session not found.");
        if (manualSession.GameSession.Status != GameSessionStatus.Completed)
            throw new InvalidOperationException("Only completed sessions can be edited.");
        ManualHistoricalResult.FromValues(manualSession.GetScoreInputs(), manualSession.ScoringRulesSnapshot, manualSession.CooperativeWon, manualSession.SharedPoints);
        await Shell.Current.GoToAsync(CorrectionRoute, false, new ShellNavigationQueryParameters {
            [NavigationParameters.GameSessionId] = gameSessionId,
            [CorrectionParameter] = true
        });
    }

    // Both cancel and save pop the single correction page; the retained result reloads on appearing.
    public Task ReturnFromCorrectionAsync()
        => Shell.Current.GoToAsync("..", false);

    // Internal flow transitions retain the caller captured at entry, including a history caller.
    public async Task ContinueAsync(Guid id) {
        ManualGameSession manualSession = await query.GetAsync(id) ?? throw new InvalidOperationException("Manual session not found.");
        string route = await ResolveRouteAsync(manualSession);
        await Shell.Current.GoToAsync(route, false, Parameters(id, route));
    }

    public async Task OpenGroupAsync(string gameKey, Guid groupId, OpenGameSession? openGameSession) {
        if (!CanHandle(gameKey))
            throw new ArgumentException("The key does not belong to ManualGames.", nameof(gameKey));
        if (openGameSession != null) {
            if (openGameSession.GameKey != gameKey || !GameSessionStatusSets.Open.Contains(openGameSession.Status))
                throw new InvalidOperationException("Invalid open game session for the selected manual game.");
            // Only scoring needs the stored rules and inputs to select its next step.
            if (openGameSession.Status == GameSessionStatus.Running)
                await NavigateToGameSessionAsync(openGameSession.GameSessionId, gameKey, openGameSession.Status, nameof(ManualRunningPage));
            else
                await OpenGameSessionAsync(openGameSession.GameSessionId);
            return;
        }
        await Shell.Current.GoToAsync(nameof(ManualPreparationPage), false, new ShellNavigationQueryParameters {
            [NavigationParameters.GameKey] = gameKey, [NavigationParameters.GroupId] = groupId
        });
    }

    public async Task ResumeAsync(AppShell shell, OpenGameSession gameSession) {
        if (!CanHandle(gameSession.GameKey) || gameSession.Status is not (GameSessionStatus.Running or GameSessionStatus.Scoring))
            return;
        ManualGameSession? manualSession = await query.GetAsync(gameSession.GameSessionId);
        if (manualSession == null)
            return;
        string route = await ResolveRouteAsync(manualSession);
        await shell.NavigateToGroupsForGameAsync(manualSession.GameSession.Game.Key, remember: false, destinationRoute: route,
            parameters: Parameters(manualSession.GameSessionId, route),
            resumeGameSessionId: route != nameof(ManualResultPage) ? manualSession.GameSessionId : null);
    }
}
