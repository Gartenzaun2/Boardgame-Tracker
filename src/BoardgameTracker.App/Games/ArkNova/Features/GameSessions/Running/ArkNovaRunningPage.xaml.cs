using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;
using BoardgameTracker.App.Features.Groups.ListGroups;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.App.Navigation;
using Microsoft.Maui.Dispatching;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Running;

/// <summary>
/// MAUI view for an active Ark Nova session. It delegates session actions to the view model.
/// </summary>
public partial class ArkNovaRunningPage : ContentPage, IQueryAttributable {
    private readonly ArkNovaRunningViewModel _viewModel;
    private readonly ILogger<ArkNovaRunningPage> _logger;
    private bool _isNavigating;
    private bool _hasBegunScoring;
    private bool _isDiscarded;

    public ArkNovaRunningPage(ArkNovaRunningViewModel viewModel, ILogger<ArkNovaRunningPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _logger = logger;
        BindingContext = _viewModel;
    }

    /// <summary>Subscribe while visible so a live display action can refresh the clock without rebuilding the roster.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (_viewModel.LiveGames is { } liveGames)
            liveGames.TimingChanged += OnTimingChanged;
        PageHeader.SetTimingPageVisible(true);

        if (_gameSessionId != Guid.Empty)
            await _viewModel.LoadAsync(_gameSessionId);
        LiveSwitch.Configure(BoardgameTracker.Core.Games.ArkNova.ArkNovaGame.Key, _gameSessionId);
    }

    private void OnTimingChanged(Guid id) {
        Dispatcher.Dispatch(() => {
            if (id == _gameSessionId)
                _ = _viewModel.RefreshTimingAsync(id);
        });
    }

    protected override void OnDisappearing() {
        if (_viewModel.LiveGames is { } liveGames)
            liveGames.TimingChanged -= OnTimingChanged;
        PageHeader.SetTimingPageVisible(false);
        base.OnDisappearing();
    }

    private async void OnBackClicked(object? sender, EventArgs e)
        => await ReturnAsync();

    /// <summary>Routes system back to the retained session caller rather than the previous session page.</summary>
    protected override bool OnBackButtonPressed() {
        // The synchronous back callback dispatches the asynchronous close/navigation flow.
        Dispatcher.Dispatch(async () => await ReturnAsync());
        return true;
    }

    private async Task ReturnAsync() {
        if (_isNavigating || _viewModel.IsBusy)
            return;
        _isNavigating = true;
        try {
            await AppShell.CurrentInstance.ReturnToGameSessionCallerAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not return from the running Ark Nova session.");
            await ShowNavigationErrorAsync(_isDiscarded ? AppResources.NavigationAfterDiscardFailed : AppResources.NavigationFailed);
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnEndClicked(object? sender, EventArgs e) {
        if (_isNavigating || _viewModel.IsBusy || _isDiscarded)
            return;
        _isNavigating = true;
        try {
            if (!_hasBegunScoring) {
                if (!await _viewModel.BeginScoringAsync())
                    return;
                _hasBegunScoring = true;
            }

            await Shell.Current.GoToAsync(nameof(ArkNovaScoringPage), false, new ShellNavigationQueryParameters {
                    [NavigationParameters.GameSessionId] = _viewModel.GameSessionId
                });
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open Ark Nova scoring. Persistence completed: {Persisted}.", _hasBegunScoring);
            await ShowNavigationErrorAsync(_hasBegunScoring ? AppResources.NavigationAfterScoringStartedFailed : AppResources.EndGameFailed);
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnDiscardClicked(object? sender, EventArgs e) {
        if (_isNavigating || _viewModel.IsBusy || _hasBegunScoring)
            return;
        _isNavigating = true;
        try {
            if (!_isDiscarded) {
                bool confirmed = await AppDialogPage.ShowAsync(this,
                    AppResources.DiscardGameTitle,
                    AppResources.DiscardGameMessage,
                    AppResources.Discard,
                    AppResources.Cancel, destructive: true);

                if (!confirmed)
                    return;

                if (!await _viewModel.DiscardAsync())
                    return;
                _isDiscarded = true;
            }

            await AppShell.CurrentInstance.ReturnToGameSessionCallerAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not leave discarded Ark Nova session. Persistence completed: {Persisted}.", _isDiscarded);
            await ShowNavigationErrorAsync(_isDiscarded ? AppResources.NavigationAfterDiscardFailed : AppResources.DiscardGameFailed);
        } finally {
            _isNavigating = false;
        }
    }

    private async Task ShowNavigationErrorAsync(string message) {
        try {
            await AppDialogPage.ShowAsync(this, AppResources.ArkNova, message, AppResources.Ok);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not display the Ark Nova running navigation error.");
        }
    }
}
