using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.History;
using BoardgameTracker.Core.GameSessions;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Features.History;

/// <summary>Confirms deletion against the loaded correction and leaves the entire session stack on success.</summary>
public sealed class HistoryDeletionFlow {
    private readonly DeleteCompletedGameSessionUseCase _deleteSession;
    private readonly ILogger<HistoryDeletionFlow> _logger;

    public HistoryDeletionFlow(DeleteCompletedGameSessionUseCase deleteSession, ILogger<HistoryDeletionFlow> logger) {
        _deleteSession = deleteSession;
        _logger = logger;
    }

    /// <summary>A failed return can be retried without attempting a second deletion.</summary>
    public bool IsDeleted { get; private set; }

    public async Task DeleteAsync(Page owner, GameSession gameSession, Action onDeleted) {
        if (gameSession.Status != GameSessionStatus.Completed)
            return;

        try {
            if (!IsDeleted) {
                string message = $"{gameSession.Game.Name} · {gameSession.StartedAt.ToLocalTime():g}\n{gameSession.Group.Name}\n\n{AppResources.DeleteGameSessionMessage}";
                if (!await AppDialogPage.ShowAsync(owner, AppResources.DeleteGameSessionTitle, message, AppResources.DeleteGameSession, AppResources.Cancel, destructive: true))
                    return;

                await _deleteSession.DeleteAsync(gameSession.Id, gameSession.Game.Key);
                IsDeleted = true;
                onDeleted();
            }

            await ReturnAfterDeletionAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not delete or leave completed session {GameSessionId}. Deleted: {Deleted}.", gameSession.Id, IsDeleted);
            await AppDialogPage.ShowAsync(owner, AppResources.DeleteGameSessionTitle, IsDeleted ? AppResources.NavigationFailed : AppResources.HistoryDeleteFailed, AppResources.Ok);
        }
    }

    public Task ReturnAfterDeletionAsync()
        => AppShell.CurrentInstance.ReturnToGameSessionCallerAsync();
}
