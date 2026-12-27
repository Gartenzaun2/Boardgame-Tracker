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
public sealed class TerraformingMarsGameSessionNavigationHandler(TerraformingMarsSessionQuery results,
    LiveGameCoordinator? liveGames = null) : IGameSessionNavigationHandler, IGameSessionResumeHandler {
    public string GameKey => TerraformingMarsGame.Key;
    public static string GameDisplayName => TerraformingMarsGame.Name;
    public static string GameBadgeText => TerraformingMarsGame.BadgeText;
    public const string CorrectionParameter = "TerraformingMarsCorrection";

    public Task OpenCorrectionAsync(Guid id)
        => Shell.Current.GoToAsync(nameof(TerraformingMarsScoringPage), false, new ShellNavigationQueryParameters {
            [NavigationParameters.GameSessionId] = id,
            [CorrectionParameter] = true
        });

    public Task ReturnFromCorrectionAsync() => Shell.Current.GoToAsync("..", false);

    public async Task ContinueAsync(Guid id) {
        GameSessionStatus status = await results.GetStatusAsync(id) ?? throw new InvalidOperationException();
        await Shell.Current.GoToAsync(GetSessionRoute(status), false, new ShellNavigationQueryParameters {
            [NavigationParameters.GameSessionId] = id
        });
    }

    public async Task OpenGameSessionAsync(Guid gameSessionId) {
        GameSessionStatus status = await results.GetStatusAsync(gameSessionId)
            ?? throw new InvalidOperationException("The game session does not exist.");
        await NavigateToGameSessionAsync(Shell.Current, gameSessionId, status);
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
        if (gameSession.Status is not (GameSessionStatus.Running or GameSessionStatus.Scoring))
            return;
        await shell.NavigateToGroupsForGameAsync(gameSession.GameKey, remember: false,
            destinationRoute: GetSessionRoute(gameSession.Status),
            parameters: new() { [NavigationParameters.GameSessionId] = gameSession.GameSessionId },
            resumeGameSessionId: gameSession.GameSessionId);
    }

    private async Task NavigateToGameSessionAsync(Shell shell, Guid gameSessionId, GameSessionStatus status) {
        string route = GetSessionRoute(status);
        ShellNavigationQueryParameters parameters = new() {
            [NavigationParameters.GameSessionId] = gameSessionId,
            [NavigationParameters.ResultIsHistorical] = status == GameSessionStatus.Completed
        };
        if (status == GameSessionStatus.Running && liveGames is not null)
            await liveGames.SelectAsync(gameSessionId);
        await (shell is AppShell appShell
            ? appShell.OpenGameSessionPageAsync(route, parameters, TerraformingMarsGame.Key,
                status is GameSessionStatus.Running or GameSessionStatus.Scoring ? gameSessionId : null)
            : shell.GoToAsync(route, false, parameters));
    }

    private static string GetSessionRoute(GameSessionStatus status)
        => status switch {
            GameSessionStatus.Running => nameof(TerraformingMarsRunningPage),
            GameSessionStatus.Scoring => nameof(TerraformingMarsScoringPage),
            GameSessionStatus.Completed => nameof(TerraformingMarsResultPage),
            _ => throw new InvalidOperationException($"Unsupported GameSession status '{status}'.")
        };
}
