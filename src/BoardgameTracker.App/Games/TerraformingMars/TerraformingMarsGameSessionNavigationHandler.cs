using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Preparation;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.App.LiveGames;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Running;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;

namespace BoardgameTracker.App.Games.TerraformingMars;

/// <summary>Restores game and group context before routing a Terraforming Mars session to its current stage.</summary>
public sealed class TerraformingMarsGameSessionNavigationHandler : IGameSessionNavigationHandler, IGameSessionResumeHandler {
    private readonly TerraformingMarsSessionQuery _sessionQuery;
    private readonly LiveGameCoordinator? _liveGames;

    public TerraformingMarsGameSessionNavigationHandler(TerraformingMarsSessionQuery sessionQuery, LiveGameCoordinator? liveGames = null) {
        _sessionQuery = sessionQuery;
        _liveGames = liveGames;
    }

    public string GameKey => TerraformingMarsGame.Key;
    public static string GameDisplayName => TerraformingMarsGame.Name;
    public static string GameBadgeText => TerraformingMarsGame.BadgeText;
    public const string CorrectionParameter = "TerraformingMarsCorrection";

    public Task OpenCorrectionAsync(Guid gameSessionId)
        => Shell.Current.GoToAsync(nameof(TerraformingMarsScoringPage), false, new ShellNavigationQueryParameters {
            [NavigationParameters.GameSessionId] = gameSessionId,
            [CorrectionParameter] = true
        });

    public Task ReturnFromCorrectionAsync()
        => Shell.Current.GoToAsync("..", false);

    public async Task ContinueAsync(Guid gameSessionId) {
        GameSessionStatus status = await _sessionQuery.GetStatusAsync(gameSessionId) ?? throw new InvalidOperationException();
        await Shell.Current.GoToAsync(GetSessionRoute(status), false, new ShellNavigationQueryParameters {
            [NavigationParameters.GameSessionId] = gameSessionId
        });
    }

    public async Task OpenGameSessionAsync(Guid gameSessionId, bool fromPreparation = false) {
        GameSessionStatus status = await _sessionQuery.GetStatusAsync(gameSessionId)
            ?? throw new InvalidOperationException("The game session does not exist.");
        await NavigateToGameSessionAsync(Shell.Current, gameSessionId, status, fromPreparation);
    }

    public async Task OpenGroupAsync(string gameKey, Guid groupId, OpenGameSession? openGameSession) {
        if (!CanHandle(gameKey))
            throw new ArgumentException("The selected game is not Terraforming Mars.", nameof(gameKey));
        if (openGameSession != null) {
            if (openGameSession.GameKey != gameKey || !GameSessionStatusSets.Open.Contains(openGameSession.Status))
                throw new InvalidOperationException("Invalid open game session for Terraforming Mars.");
            await NavigateToGameSessionAsync(Shell.Current, openGameSession.GameSessionId, openGameSession.Status);
            return;
        }
        await Shell.Current.GoToAsync(nameof(TerraformingMarsPreparationPage), false, new ShellNavigationQueryParameters {
            [NavigationParameters.GameKey] = gameKey,
            [NavigationParameters.GroupId] = groupId
        });
    }

    public bool CanHandle(string gameKey)
        => gameKey == GameKey;

    public async Task ResumeAsync(AppShell shell, OpenGameSession gameSession) {
        if (!GameSessionStatusSets.Open.Contains(gameSession.Status))
            return;
        await shell.NavigateToGroupsForGameAsync(gameSession.GameKey, remember: false,
            destinationRoute: GetSessionRoute(gameSession.Status),
            parameters: new() { [NavigationParameters.GameSessionId] = gameSession.GameSessionId },
            resumeGameSessionId: gameSession.GameSessionId);
    }

    private async Task NavigateToGameSessionAsync(Shell shell, Guid gameSessionId, GameSessionStatus status, bool fromPreparation = false) {
        if (fromPreparation && status != GameSessionStatus.Completed)
            throw new InvalidOperationException("The previous game session is not completed.");

        string route = GetSessionRoute(status);
        ShellNavigationQueryParameters parameters = new() {
            [NavigationParameters.GameSessionId] = gameSessionId,
            [NavigationParameters.ResultIsHistorical] = status == GameSessionStatus.Completed
        };
        if (status == GameSessionStatus.Running && _liveGames != null)
            await _liveGames.SelectAsync(gameSessionId);
        if (shell is AppShell appShell)
            await appShell.OpenGameSessionPageAsync(route, parameters, TerraformingMarsGame.Key, GameSessionStatusSets.Open.Contains(status) ? gameSessionId : null, fromPreparation);
        else
            await shell.GoToAsync(route, false, parameters);
    }

    private static string GetSessionRoute(GameSessionStatus status)
        => status switch {
            GameSessionStatus.Running => nameof(TerraformingMarsRunningPage),
            GameSessionStatus.Scoring => nameof(TerraformingMarsScoringPage),
            GameSessionStatus.Completed => nameof(TerraformingMarsResultPage),
            _ => throw new InvalidOperationException($"Unsupported GameSession status '{status}'.")
        };
}
