using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;

public partial class TerraformingMarsResultPage : ContentPage, IQueryAttributable {
    private readonly TerraformingMarsResultViewModel _viewModel;
    private readonly TerraformingMarsGameSessionNavigationHandler _sessionNavigation;
    private readonly ILogger<TerraformingMarsResultPage> _logger;
    private Guid _gameSessionId;
    private bool _isNavigating;

    public TerraformingMarsResultPage(TerraformingMarsResultViewModel viewModel, TerraformingMarsGameSessionNavigationHandler sessionNavigation, ILogger<TerraformingMarsResultPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _sessionNavigation = sessionNavigation;
        _logger = logger;
        BindingContext = viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue(NavigationParameters.GameSessionId, out object? value) && value is Guid id)
            _gameSessionId = id;
    }

    /// <summary>Reload the recorded values after returning from the correction form.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        await _viewModel.LoadAsync(_gameSessionId);
    }

    private async void OnEditClicked(object? sender, EventArgs e) {
        if (_isNavigating || _viewModel.IsBusy || !_viewModel.CanCorrect)
            return;
        _isNavigating = true;
        try {
            await _sessionNavigation.OpenCorrectionAsync(_gameSessionId);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open historical Terraforming Mars correction.");
            await AppDialogPage.ShowAsync(this, AppResources.EditResult, AppResources.ScoringLoadFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }

    private async Task ReturnAsync() {
        if (_isNavigating || _viewModel.IsBusy)
            return;
        _isNavigating = true;
        try {
            await ((AppShell)Shell.Current).ReturnToGameSessionCallerAsync();
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnDoneClicked(object? sender, EventArgs e)
        => await ReturnAsync();

    /// <summary>Routes system back to the retained caller so completed session pages do not remain in the back stack.</summary>
    protected override bool OnBackButtonPressed() {
        // The synchronous back callback dispatches the asynchronous close/sessionNavigation flow.
        Dispatcher.Dispatch(async () => await ReturnAsync());
        return true;
    }
}
