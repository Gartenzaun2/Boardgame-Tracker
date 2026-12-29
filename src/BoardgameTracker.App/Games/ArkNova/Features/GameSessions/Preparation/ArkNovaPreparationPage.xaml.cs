using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Running;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Core.Games.ArkNova;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Preparation;

/// <summary>
/// MAUI view for Ark Nova preparation. It receives the group id through Shell,
/// binds screen state to the view model and performs concrete Shell navigation.
/// </summary>
public partial class ArkNovaPreparationPage : ContentPage, IQueryAttributable, IPreparationPage {
    public bool HasDraft => _viewModel.Clock.IsAvailable;
    private readonly ArkNovaPreparationViewModel _viewModel;
    private readonly INavigationService _navigation;
    private Guid _groupId;
    private readonly ILogger<ArkNovaPreparationPage> _logger;
    /// <summary>Retains a successful start so retrying navigation opens the persisted session without creating another one.</summary>
    private Guid? _startedGameSessionId;
    /// <summary>Guards the page across validation dialogs and Shell navigation, including time after the start write has finished.</summary>
    private bool _isStartingOrNavigating;

    private readonly BoardgameTracker.App.LiveGames.LiveGameCoordinator _liveGames;

    public ArkNovaPreparationPage(ArkNovaPreparationViewModel viewModel, ILogger<ArkNovaPreparationPage> logger,
        BoardgameTracker.App.LiveGames.LiveGameCoordinator liveGames, INavigationService navigation) {
        _liveGames = liveGames;
        _navigation = navigation;
        InitializeComponent();
        _viewModel = viewModel;
        _logger = logger;
        BindingContext = _viewModel;
    }

    public ArkNovaPreparationViewModel ViewModel => _viewModel;

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (!query.TryGetValue(NavigationParameters.GroupId, out object? value)
            || value is not Guid groupId
            || groupId == Guid.Empty) {
            throw new InvalidOperationException(
                $"Required navigation parameter '{NavigationParameters.GroupId}' is missing or invalid.");
        }

        _groupId = groupId;
    }

    /// <summary>MAUI shows or resumes the page; ignore its own modal dismissal so loading cannot replace in-progress form state.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        PageHeader.SetTimingPageVisible(true);
        if (AppDialogPage.IsOpen(this))
            return;

        if (_groupId != Guid.Empty && _viewModel.GroupId != _groupId)
            await _viewModel.LoadAsync(_groupId);
    }

    protected override void OnDisappearing() {
        PageHeader.SetTimingPageVisible(false);
        base.OnDisappearing();
    }

    private async void OnLastGameSessionClicked(object? sender, EventArgs e) {
        if (_isStartingOrNavigating || !_viewModel.CanInteract || _viewModel.LastGameSessionId is not Guid sessionId)
            return;

        _isStartingOrNavigating = true;
        try {
            await _navigation.OpenLastGameSessionAsync(ArkNovaGame.Key, sessionId);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open historical GameSession {GameSessionId}.", sessionId);
            await AppDialogPage.ShowAsync(Shell.Current.CurrentPage, AppResources.Result, AppResources.HistoryOpenFailed, AppResources.Ok);
        } finally {
            _isStartingOrNavigating = false;
        }
    }

    private async void OnRandomStartClicked(object? sender, EventArgs e) {
        if (_viewModel.CanInteract && sender is ImageButton button)
            await StartingPlayerDice.RollAsync(button, () => _viewModel.RotateToRandomStartingPlayer());
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (!_isStartingOrNavigating && !_viewModel.IsBusy && _viewModel.ActiveSubdialog == ArkNovaPreparationSubdialog.None)
            await Shell.Current.GoToAsync("..", false);
    }

    /// <summary>Handles system back by closing zoo-plan selection before allowing MAUI to leave preparation.</summary>
    protected override bool OnBackButtonPressed() {
        if (_viewModel.IsBusy)
            return true;
        if (_viewModel.ActiveSubdialog == ArkNovaPreparationSubdialog.SelectZooPlan) {
            _viewModel.CloseZooPlanPicker();
            return true;
        }
        return base.OnBackButtonPressed();
    }

    private async void OnStartClicked(object? sender, EventArgs e) {
        if (_isStartingOrNavigating || !_viewModel.CanInteract)
            return;
        _isStartingOrNavigating = true;
        try {
            if (_startedGameSessionId is null && !_viewModel.CanStart) {
                string message = _viewModel.Players
                    .Select(player => player.Color)
                    .Distinct()
                    .Count() != _viewModel.Players.Count
                    ? AppResources.UniqueColorsRequired
                    : AppResources.ZooPlanSelectionRequired;

                await AppDialogPage.ShowAsync(this,
                    AppResources.StartValidationTitle,
                    message,
                    AppResources.Ok);
                return;
            }

            _startedGameSessionId ??= await _viewModel.StartAsync();
            Guid? gameSessionId = _startedGameSessionId;

            if (gameSessionId is null)
                return;
            await _liveGames.SelectAsync(gameSessionId.Value);

            if (Shell.Current is AppShell shell) {
                shell.CaptureGameSessionCaller(useRoot: true);
                shell.RememberGameSession(gameSessionId.Value, ArkNovaGame.Key);
            }

            await Shell.Current.GoToAsync(nameof(ArkNovaRunningPage), false, new ShellNavigationQueryParameters {
                    [NavigationParameters.GameSessionId] = gameSessionId.Value
                });
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open Ark Nova after starting. Persistence completed: {Persisted}.", _startedGameSessionId is not null);
            try {
                await AppDialogPage.ShowAsync(this, AppResources.ArkNova,
                    _startedGameSessionId is not null ? AppResources.NavigationAfterStartFailed : AppResources.StartGameFailed, AppResources.Ok);
            } catch (Exception dialogException) {
                _logger.LogError(dialogException, "Could not display the Ark Nova start navigation error.");
            }
        } finally {
            _isStartingOrNavigating = false;
        }
    }
}
