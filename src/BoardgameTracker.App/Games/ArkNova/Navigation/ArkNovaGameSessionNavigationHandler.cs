using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Preparation;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Running;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Result;

namespace BoardgameTracker.App.Games.ArkNova.Navigation;

/// <summary>Restores game and group context before routing an Ark Nova session to its current stage.</summary>
public sealed class ArkNovaGameSessionNavigationHandler(ArkNovaGameSessionResultQuery results,
    BoardgameTracker.App.LiveGames.LiveGameCoordinator? liveGames = null) : IGameSessionNavigationHandler, IGameSessionResumeHandler {
    public string GameKey => ArkNovaGame.Key;
    public static string GameDisplayName => AppResources.ArkNova;
    public static string GameBadgeText => AppResources.ArkNova;

    public async Task OpenGameSessionAsync(Guid gameSessionId, bool fromPreparation = false) {
        GameSessionStatus status = await results.GetStatusAsync(gameSessionId)
            ?? throw new InvalidOperationException("The game session does not exist.");
        await NavigateToGameSessionAsync(Shell.Current, gameSessionId, status, fromPreparation);
    }

    public async Task OpenGroupAsync(string gameKey, Guid groupId, OpenGameSession? openGameSession) {
        if (!CanHandle(gameKey))
            throw new ArgumentException("The selected game is not Ark Nova.", nameof(gameKey));
        if (openGameSession != null) {
            if (openGameSession.GameKey != gameKey || !GameSessionStatusSets.Open.Contains(openGameSession.Status))
                throw new InvalidOperationException("Invalid open game session for Ark Nova.");
            await NavigateToGameSessionAsync(Shell.Current, openGameSession.GameSessionId, openGameSession.Status);
            return;
        }
        await Shell.Current.GoToAsync(nameof(ArkNovaPreparationPage), false, new ShellNavigationQueryParameters {
            [NavigationParameters.GroupId] = groupId
        });
    }

    public bool CanHandle(string gameKey)
        => gameKey == GameKey;

    public async Task ResumeAsync(AppShell shell, OpenGameSession gameSession) {
        if (gameSession.Status is not (GameSessionStatus.Running or GameSessionStatus.Scoring))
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
        if (status == GameSessionStatus.Running && liveGames != null)
            await liveGames.SelectAsync(gameSessionId);

        if (shell is AppShell appShell) {
            Guid? resumeGameSessionId = status is GameSessionStatus.Running or GameSessionStatus.Scoring ? gameSessionId : null;
            await appShell.OpenGameSessionPageAsync(route, parameters, ArkNovaGame.Key, resumeGameSessionId, fromPreparation);
        } else
            await shell.GoToAsync(route, false, parameters);
    }

    private static string GetSessionRoute(GameSessionStatus status)
        => status switch {
            GameSessionStatus.Running => nameof(ArkNovaRunningPage),
            GameSessionStatus.Scoring => nameof(ArkNovaScoringPage),
            GameSessionStatus.Completed => nameof(ArkNovaResultPage),
            _ => throw new InvalidOperationException($"Unsupported GameSession status '{status}'.")
        };
}
