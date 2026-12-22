using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Scoring;

// The same concrete layout serves the points step or the single conditional decision step.
public partial class ManualScoringPage : ContentPage, IQueryAttributable {
    private readonly ManualScoringViewModel _viewModel;
    private readonly ManualGameSessionNavigationHandler _navigation;
    private readonly ILogger<ManualScoringPage> _logger;
    private Guid _id;
    private bool _isPointsPage;
    private bool _isCorrection;
    private bool _isNavigating;
    public ManualScoringPage(ManualScoringViewModel viewModel, ManualGameSessionNavigationHandler navigation,
        ILogger<ManualScoringPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _navigation = navigation;
        _logger = logger;
        BindingContext = viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue(NavigationParameters.GameSessionId, out object? id) && id is Guid value)
            _id = value;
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
        if (!_viewModel.IsBusy) {
            _viewModel.SharedPointsText = e.NewTextValue;
            await _viewModel.PointsChangedAsync();
        }
    }

    private async void OnCooperativeWonChanged(object? sender, ToggledEventArgs e) {
        if (!_viewModel.IsBusy) {
            _viewModel.CooperativeWon = e.Value;
            await _viewModel.PointsChangedAsync();
        }
    }

    private async void OnPointsTextChanged(object? sender, TextChangedEventArgs e) {
        if (!_viewModel.IsBusy && sender is Entry { BindingContext: ManualScoringPlayerViewModel player }) {
            player.PointsText = e.NewTextValue;
            await _viewModel.PointsChangedAsync();
        }
    }

    private async void OnWinnerChanged(object? sender, CheckedChangedEventArgs e) {
        if (sender is CheckBox { BindingContext: ManualScoringPlayerViewModel player })
            await _viewModel.SelectWinnerAsync(player, e.Value);
    }

    private async void OnRankClicked(object? sender, EventArgs e) {
        if (sender is Button { BindingContext: ManualRankChoice choice })
            await choice.ChooseAsync();
    }

    private async void OnPrimaryClicked(object? sender, EventArgs e) {
        if (_isNavigating || !_viewModel.CanSubmit)
            return;
        ManualSubmitResult? result = await _viewModel.SubmitAsync();
        if (result is null || _isCorrection && result == ManualSubmitResult.Decision)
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
        if (_isCorrection && _viewModel.TryReturnToCorrectionPoints())
            return;
        _isNavigating = true;
        try {
            if (_isCorrection) {
                _viewModel.CancelCorrection();
                await _navigation.ReturnFromCorrectionAsync();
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
            _isNavigating = true;
            try {
                _viewModel.CancelCorrection();
                await _navigation.ReturnFromCorrectionAsync();
            } finally {
                _isNavigating = false;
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
