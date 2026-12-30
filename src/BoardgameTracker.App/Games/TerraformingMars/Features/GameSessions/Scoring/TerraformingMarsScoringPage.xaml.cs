using BoardgameTracker.App.Features.History;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;

/// <summary>Hosts point entry and the optional tie step while preserving the navigation target for corrections.</summary>
public partial class TerraformingMarsScoringPage : ContentPage, IQueryAttributable {
    private readonly TerraformingMarsScoringViewModel _viewModel;
    private readonly TerraformingMarsGameSessionNavigationHandler _sessionNavigation;
    private readonly HistoryDeletionFlow _deletion;
    private readonly ILogger<TerraformingMarsScoringPage> _logger;
    private Guid _gameSessionId;
    private bool _isCorrection;
    private bool _isNavigating;

    public TerraformingMarsScoringPage(TerraformingMarsScoringViewModel viewModel, TerraformingMarsGameSessionNavigationHandler sessionNavigation, HistoryDeletionFlow deletion, ILogger<TerraformingMarsScoringPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _sessionNavigation = sessionNavigation;
        _deletion = deletion;
        _logger = logger;
        BindingContext = viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (!query.TryGetValue(NavigationParameters.GameSessionId, out object? value) && _gameSessionId != Guid.Empty)
            return;

        if (value is not Guid gameSessionId || gameSessionId == Guid.Empty)
            throw new InvalidOperationException("A game session is required for scoring.");

        _gameSessionId = gameSessionId;
        _isCorrection = query.TryGetValue(TerraformingMarsGameSessionNavigationHandler.CorrectionParameter, out object? mode) && mode is true;
    }

    /// <summary>MAUI shows or resumes the page; ignore its own modal dismissal so loading cannot replace in-progress form state.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (AppDialogPage.IsOpen(this))
            return;

        await _viewModel.LoadAsync(_gameSessionId, _isCorrection);
    }

    private void OnPointsEntryReady(object? sender, EventArgs e) {
        if (sender is not Entry { BindingContext: TerraformingMarsScoringPlayerViewModel } entry)
            return;
        ConfigurePointsKeyboard(entry, true);
    }

    private static partial void ConfigurePointsKeyboard(Entry entry, bool allowNegativePoints);

    private async void OnPointsTextChanged(object? sender, TextChangedEventArgs e) {
        if (!_viewModel.IsBusy && _viewModel.CanEdit && sender is Entry { BindingContext: TerraformingMarsScoringPlayerViewModel player }) {
            player.PointsText = e.NewTextValue;
            await _viewModel.SaveDraftAsync();
        }
    }

    private async void OnInfoClicked(object? sender, EventArgs e)
        => await AppDialogPage.ShowAsync(this, AppResources.ResolveTies, AppResources.MarsTie, AppResources.Ok);

    private async void OnPrimaryClicked(object? sender, EventArgs e) {
        if (_isNavigating || !_viewModel.CanSubmit)
            return;
        if (!await _viewModel.SubmitAsync())
            return;
        _isNavigating = true;
        try {
            if (_isCorrection)
                await _sessionNavigation.ReturnFromCorrectionAsync();
            else
                await _sessionNavigation.ContinueAsync(_gameSessionId);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not navigate after Terraforming Mars scoring.");
            await AppDialogPage.ShowAsync(this, AppResources.Scoring, AppResources.ScoringLoadFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }

    private async Task BackAsync() {
        if (_isNavigating || !_viewModel.CanInteract)
            return;
        _isNavigating = true;
        try {
            if (_viewModel.IsDeleted) {
                await _deletion.ReturnAfterDeletionAsync();
                return;
            }
            if (!_isCorrection && _viewModel.ReturnToPoints())
                return;
            if (!_isCorrection && !await _viewModel.SaveDraftAsync())
                return;
            if (_isCorrection)
                await _sessionNavigation.ReturnFromCorrectionAsync();
            else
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

    /// <summary>
    /// Handles system back through the same flow as the header. Live tie resolution returns to points
    /// first. Leaving live points requires a successful draft save, while a correction exits without autosaving.
    /// </summary>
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
            if (await _viewModel.DiscardAsync())
                await ((AppShell)Shell.Current).ReturnToGameSessionCallerAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not discard Terraforming Mars scoring.");
            await AppDialogPage.ShowAsync(this, AppResources.DiscardScoringTitle, AppResources.DiscardScoringFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }
}
