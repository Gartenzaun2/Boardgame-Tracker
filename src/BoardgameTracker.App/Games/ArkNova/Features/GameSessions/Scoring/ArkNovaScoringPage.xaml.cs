using BoardgameTracker.App.Features.History;
using BoardgameTracker.App.Presentation.Controls;
using Microsoft.Extensions.Logging;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Result;
using BoardgameTracker.App.Games.ArkNova.Features.Settings;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

public partial class ArkNovaScoringPage : ContentPage, IQueryAttributable {
    private readonly ArkNovaScoringViewModel _viewModel;
    private readonly HistoryDeletionFlow _deletion;
    private readonly ILogger<ArkNovaScoringPage> _logger;

    public ArkNovaScoringPage(ArkNovaScoringViewModel viewModel, HistoryDeletionFlow deletion, ILogger<ArkNovaScoringPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _deletion = deletion;
        _logger = logger;
        BindingContext = viewModel;
    }

    public ArkNovaScoringViewModel ViewModel => _viewModel;

    /// <summary>MAUI shows or resumes the page; ignore its own modal dismissal so loading cannot replace in-progress form state.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (AppDialogPage.IsOpen(this))
            return;
        if (_gameSessionId != Guid.Empty && _viewModel.IsIdle)
            await _viewModel.LoadAsync(_gameSessionId);
    }

    private async void OnPlayerTapped(object? sender, TappedEventArgs e) {
        if (e.Parameter is not ArkNovaScoringPlayerViewModel player || !_viewModel.Players.Contains(player))
            return;

        if (!_viewModel.TryBeginNavigation())
            return;

        try {
            await Shell.Current.GoToAsync(nameof(ArkNovaPlayerScoringPage), false, new ShellNavigationQueryParameters {
                    [NavigationParameters.GameSessionId] = _gameSessionId,
                    [NavigationParameters.PlayerId] = player.PlayerId,
                    [NavigationParameters.CorrectionDraft] = _viewModel.Draft!
                });
        } finally {
            _viewModel.EndNavigation();
        }
    }

    private async void OnSpecialCardOptionTapped(object? sender, TappedEventArgs e) {
        if (!_viewModel.IsIdle || _viewModel.ActiveSubdialog != ArkNovaScoringSubdialog.SelectSpecialCard)
            return;
        _viewModel.IsSaving = true;
        try {
            if (e.Parameter is not ArkNovaSpecialCardOptionViewModel option || !_viewModel.SpecialCardOptions.Contains(option)
                || _viewModel.SpecialCardTargetPlayerId is not Guid playerId)
                return;

            if (option.IsAssignedToTarget) {
                await _viewModel.RemoveSpecialCardAsync(playerId, option.Card.Card.Id);
                return;
            }

            if (option.IsAssignedToOtherPlayer) {
                bool confirmed = await AppDialogPage.ShowAsync(this,
                    AppResources.SpecialCardMultipleTitle,
                    string.Format(
                        AppResources.SpecialCardMultipleMessageFormat,
                        option.Card.Name),
                    AppResources.Yes,
                    AppResources.Cancel);

                if (!confirmed)
                    return;
            }

            await _viewModel.AssignSpecialCardAsync(playerId, option.Card.Card.Id);
        } catch (Exception exception) {
            _logger.LogError(exception, "Ark Nova scoring operation failed for GameSession {GameSessionId}.", _gameSessionId);
            await AppDialogPage.ShowAsync(this, AppResources.Scoring, AppResources.CorrectionFailed, AppResources.Ok);
        } finally {
            _viewModel.IsSaving = false;
        }
    }

    private async void OnCompleteClicked(object? sender, EventArgs e)
        => await _viewModel.CompleteAsync(NavigateAfterCompletionAsync);

    private Task NavigateAfterCompletionAsync(bool hasTies) {
        if (_viewModel.IsHistorical && !hasTies)
            return Shell.Current.GoToAsync("..", false);

        string route = hasTies ? nameof(ArkNovaTieResolutionPage) : nameof(ArkNovaResultPage);
        ShellNavigationQueryParameters parameters = new() { [NavigationParameters.GameSessionId] = _gameSessionId };
        if (hasTies && _viewModel.Draft != null)
            parameters[NavigationParameters.CorrectionDraft] = _viewModel.Draft;
        return Shell.Current.GoToAsync(route, false, parameters);
    }

    private async void OnDiscardClicked(object? sender, EventArgs e) {
        if (!_viewModel.CanEditScoring)
            return;
        _viewModel.IsSaving = true;
        try {
            if (_viewModel.Draft is { } draft) {
                await _deletion.DeleteAsync(this, draft.Data.GameSession, _viewModel.MarkDeleted);
                return;
            }

            bool confirmed = await AppDialogPage.ShowAsync(this, AppResources.DiscardScoringTitle, AppResources.DiscardScoringMessage, AppResources.Discard, AppResources.Cancel, destructive: true);

            if (!confirmed)
                return;

            if (await _viewModel.DiscardAsync())
                await AppShell.CurrentInstance.ReturnToGameSessionCallerAsync();
        } finally {
            _viewModel.IsSaving = false;
        }
    }

    private async void OnPhotoReviewInfoClicked(object? sender, EventArgs e) {
        if (_viewModel.IsIdle && _viewModel.ActiveSubdialog == ArkNovaScoringSubdialog.ReviewPhoto)
            await AppDialogPage.ShowAsync(this, AppResources.PhotoReviewTitle, AppResources.PhotoReviewHint, AppResources.Ok);
    }

    private async void OnPhotoInfoClicked(object? sender, EventArgs e) {
        if (_viewModel.CanEditScoring)
            await AppDialogPage.ShowAsync(this, AppResources.PhotoHelpTitle, AppResources.PhotoHelpMessage, AppResources.Ok);
    }

    private async void OnSettingsClicked(object? sender, EventArgs e) {
        if (_viewModel.CanEditScoring)
            await Shell.Current.GoToAsync(nameof(ArkNovaSettingsPage), false);
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (_viewModel.IsScoringContentEnabled)
            await ReturnAsync();
    }

    private async Task ReturnAsync() {
        if (_viewModel.IsSaveCompleted) {
            await _viewModel.CompleteAsync(NavigateAfterCompletionAsync);
            return;
        }
        if (!_viewModel.TryBeginNavigation(isReturn: true))
            return;
        try {
            if (_viewModel.IsHistorical && !_viewModel.IsDeleted) {
                await Shell.Current.GoToAsync("..", false);
                return;
            }

            await AppShell.CurrentInstance.ReturnToGameSessionCallerAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not return from Ark Nova scoring.");
            try {
                await AppDialogPage.ShowAsync(this, AppResources.Scoring, AppResources.NavigationFailed, AppResources.Ok);
            } catch (Exception dialogException) {
                _logger.LogError(dialogException, "Could not display the Ark Nova scoring navigation error.");
            }
        } finally {
            _viewModel.EndNavigation();
        }
    }

    /// <summary>Handles system back by closing the active picker or review before leaving the scoring flow.</summary>
    protected override bool OnBackButtonPressed() {
        if (!_viewModel.IsIdle)
            return true;
        if (_viewModel.ActiveSubdialog == ArkNovaScoringSubdialog.SelectSpecialCard) {
            _viewModel.CloseSpecialCardPicker();
            return true;
        }
        if (_viewModel.ActiveSubdialog == ArkNovaScoringSubdialog.SelectPhotoSource) {
            _viewModel.ClosePhotoSource();
            return true;
        }
        if (_viewModel.ActiveSubdialog == ArkNovaScoringSubdialog.ReviewPhoto) {
            // The synchronous back callback cannot await the asynchronous review cancellation.
            Dispatcher.Dispatch(async () => await _viewModel.CancelPhotoReviewAsync());
            return true;
        }

        Dispatcher.Dispatch(async () => await ReturnAsync());
        return true;
    }
}
