using BoardgameTracker.App.Features.History;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Scoring;

/// <summary>Hosts points and any required result decision on separate live pages or in one history correction.</summary>
/// <remarks>
/// Going back from a live decision saves the draft first. A resumed session may have opened
/// directly at the decision, so the points page may be missing from the stack. In that case
/// open it and remove the decision page to avoid returning to it on the next back action.
/// </remarks>
public partial class ManualScoringPage : ContentPage, IQueryAttributable {
    private readonly ManualScoringViewModel _viewModel;
    private readonly ManualGameSessionNavigationHandler _navigation;
    private readonly HistoryDeletionFlow _deletion;
    private readonly ILogger<ManualScoringPage> _logger;
    private Guid _id;
    private bool _isPointsPage;
    private bool _isCorrection;
    private bool _isNavigating;
    public ManualScoringPage(ManualScoringViewModel viewModel, ManualGameSessionNavigationHandler navigation, HistoryDeletionFlow deletion, ILogger<ManualScoringPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _navigation = navigation;
        _deletion = deletion;
        _logger = logger;
        BindingContext = viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (!query.TryGetValue(NavigationParameters.GameSessionId, out object? value) && _id != Guid.Empty)
            return;

        if (value is not Guid gameSessionId || gameSessionId == Guid.Empty)
            throw new InvalidOperationException("A game session is required for scoring.");

        _id = gameSessionId;
        _isCorrection = query.TryGetValue(ManualGameSessionNavigationHandler.CorrectionParameter, out object? mode) && mode is true;
        _isPointsPage = query.TryGetValue(ManualGameSessionNavigationHandler.PointsStepParameter, out object? step) && step is true;
    }

    /// <summary>MAUI shows or resumes the page; ignore its own modal dismissal so loading cannot replace in-progress form state.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (AppDialogPage.IsOpen(this))
            return;

        if (_isCorrection)
            await _viewModel.LoadCorrectionAsync(_id);
        else
            await _viewModel.LoadAsync(_id, _isPointsPage);
    }

    private void OnPointsEntryReady(object? sender, EventArgs e) {
        if (sender is not Entry { BindingContext: ManualScoringPlayerViewModel player } entry)
            return;
        ConfigurePointsKeyboard(entry, player.AllowNegativePoints);
    }

    private static partial void ConfigurePointsKeyboard(Entry entry, bool allowNegativePoints);

    private void OnSharedPointsEntryReady(object? sender, EventArgs e) {
        if (sender is Entry entry)
            ConfigurePointsKeyboard(entry, _viewModel.AllowNegativePoints);
    }

    private async void OnSharedPointsTextChanged(object? sender, TextChangedEventArgs e) {
        if (_viewModel.CanEdit) {
            _viewModel.SharedPointsText = e.NewTextValue;
            await _viewModel.PointsChangedAsync();
        }
    }

    private async void OnCooperativeWonChanged(object? sender, ToggledEventArgs e) {
        if (_viewModel.CanEdit) {
            _viewModel.CooperativeWon = e.Value;
            await _viewModel.PointsChangedAsync();
        }
    }

    private async void OnPointsTextChanged(object? sender, TextChangedEventArgs e) {
        if (_viewModel.CanEdit && sender is Entry { BindingContext: ManualScoringPlayerViewModel player }) {
            player.PointsText = e.NewTextValue;
            await _viewModel.PointsChangedAsync();
        }
    }

    private async void OnPrimaryClicked(object? sender, EventArgs e) {
        if (_isNavigating || !_viewModel.CanSubmit)
            return;
        ManualSubmitResult? result = await _viewModel.SubmitAsync();
        if (result == null || _isCorrection && result == ManualSubmitResult.Decision)
            return;
        _isNavigating = true;
        try {
            if (_isCorrection)
                await _navigation.ReturnFromCorrectionAsync();
            else
                await _navigation.ContinueAsync(_id);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not navigate after manual scoring.");
            await AppDialogPage.ShowAsync(this, AppResources.Scoring, AppResources.ScoringLoadFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }

    private async Task BackAsync() {
        if (_isNavigating || !_viewModel.CanInteract)
            return;
        // Corrections stay in memory; only live scoring writes a draft before leaving.
        if (!_isCorrection && !await _viewModel.SaveDraftAsync())
            return;
        _isNavigating = true;
        try {
            if (_viewModel.IsDeleted) {
                await _deletion.ReturnAfterDeletionAsync();
                return;
            }
            if (_isCorrection) {
                await _navigation.ReturnFromCorrectionAsync();
                _viewModel.CancelCorrection();
            } else if (!_isPointsPage && _viewModel.HasPointsStep) {
                IReadOnlyList<Page> stack = Navigation.NavigationStack;
                if (stack.Count > 1 && stack[^2] is ManualScoringPage previous && previous._isPointsPage)
                    await Shell.Current.GoToAsync("..", false);
                else {
                    await Shell.Current.GoToAsync(ManualGameSessionNavigationHandler.PointsRoute, false, new ShellNavigationQueryParameters { [NavigationParameters.GameSessionId] = _id, [ManualGameSessionNavigationHandler.PointsStepParameter] = true });
                    Navigation.RemovePage(this);
                }
            } else
                await ((AppShell)Shell.Current).ReturnToGameSessionCallerAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not leave scoring.");
            await AppDialogPage.ShowAsync(this, AppResources.Scoring, AppResources.NavigationFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnBackClicked(object? sender, EventArgs e)
        => await BackAsync();

    /// <summary>Routes system back through draft saving or correction cancellation before navigation.</summary>
    protected override bool OnBackButtonPressed() {
        // MAUI needs an immediate handled result; the guarded asynchronous flow runs via the dispatcher.
        if (_viewModel.CanInteract && !_isNavigating)
            Dispatcher.Dispatch(async () => await BackAsync());
        return true;
    }

    private async void OnDiscardClicked(object? sender, EventArgs e) {
        if (_isNavigating || !_viewModel.CanInteract)
            return;
        if (_isCorrection) {
            if (!_viewModel.CanEdit || _viewModel.HistoricalSession is not { } gameSession)
                return;

            _viewModel.IsConfirming = true;
            try {
                await _deletion.DeleteAsync(this, gameSession, _viewModel.MarkDeleted);
            } finally {
                _viewModel.IsConfirming = false;
            }
            return;
        }

        bool confirmed;
        _viewModel.IsConfirming = true;
        try {
            confirmed = await AppDialogPage.ShowAsync(this, AppResources.DiscardScoringTitle, AppResources.DiscardScoringMessage, AppResources.Discard, AppResources.Cancel, destructive: true);
        } finally {
            _viewModel.IsConfirming = false;
        }
        if (!confirmed)
            return;
        _isNavigating = true;
        try {
            if (await _viewModel.DiscardAsync(confirmed))
                await ((AppShell)Shell.Current).ReturnToGameSessionCallerAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not discard manual scoring.");
            await AppDialogPage.ShowAsync(this, AppResources.DiscardScoringTitle, AppResources.DiscardScoringFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }
}
