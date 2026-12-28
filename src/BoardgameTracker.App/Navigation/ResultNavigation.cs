using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Navigation;

/// <summary>Serializes editor entry and return to the captured caller for one result page.</summary>
public sealed class ResultNavigation {
    private readonly ILogger<ResultNavigation> _logger;
    private bool _isNavigating;

    public ResultNavigation(ILogger<ResultNavigation> logger) {
        _logger = logger;
    }

    public Task OpenEditorAsync(Page owner, Func<Task> openEditor)
        => NavigateAsync(owner, openEditor, AppResources.EditResult, AppResources.ScoringLoadFailed);

    public Task ReturnAsync(Page owner)
        => NavigateAsync(owner, () => AppShell.CurrentInstance.ReturnToGameSessionCallerAsync(), AppResources.Result, AppResources.NavigationFailed);

    private async Task NavigateAsync(Page owner, Func<Task> navigate, string title, string error) {
        if (_isNavigating)
            return;

        _isNavigating = true;
        try {
            await navigate();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not navigate from the result page.");
            await AppDialogPage.ShowAsync(owner, title, error, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }
}
