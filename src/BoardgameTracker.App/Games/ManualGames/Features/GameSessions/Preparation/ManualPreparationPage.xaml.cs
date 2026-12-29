using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Running;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Preparation;

public partial class ManualPreparationPage : ContentPage, IQueryAttributable, IPreparationPage {
    public bool HasDraft => _viewModel.Clock.IsAvailable;
    private readonly ManualPreparationViewModel _viewModel;
    private readonly INavigationService _navigation;
    private readonly ILogger<ManualPreparationPage> _logger;
    private string _gameKey = string.Empty;
    private Guid _groupId;
    private bool _isNavigating;
    private readonly BoardgameTracker.App.LiveGames.LiveGameCoordinator _liveGames;

    public ManualPreparationPage(ManualPreparationViewModel viewModel, ILogger<ManualPreparationPage> logger,
        BoardgameTracker.App.LiveGames.LiveGameCoordinator liveGames, INavigationService navigation) {
        _liveGames = liveGames;
        _navigation = navigation;
        InitializeComponent();
        _viewModel = viewModel;
        _logger = logger;
        BindingContext = viewModel;
    }

    public ManualPreparationViewModel ViewModel => _viewModel;

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue(NavigationParameters.GameKey, out object? key) && key is string gameKey)
            _gameKey = gameKey;
        if (query.TryGetValue(NavigationParameters.GroupId, out object? group) && group is Guid id)
            _groupId = id;
    }

    /// <summary>MAUI shows or resumes the page; ignore its own modal dismissal so loading cannot replace in-progress form state.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        PageHeader.SetTimingPageVisible(true);
        if (!AppDialogPage.IsOpen(this))
            await _viewModel.LoadAsync(_gameKey, _groupId);
    }

    protected override void OnDisappearing() {
        PageHeader.SetTimingPageVisible(false);
        base.OnDisappearing();
    }

    private async void OnLastGameSessionClicked(object? sender, EventArgs e) {
        if (_isNavigating || !_viewModel.CanInteract || _viewModel.LastGameSessionId is not Guid sessionId)
            return;

        _isNavigating = true;
        try {
            await _navigation.OpenLastGameSessionAsync(_gameKey, sessionId);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open historical GameSession {GameSessionId}.", sessionId);
            await AppDialogPage.ShowAsync(Shell.Current.CurrentPage, AppResources.Result, AppResources.HistoryOpenFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnRandomStartClicked(object? sender, EventArgs e) {
        if (_viewModel.CanInteract && sender is ImageButton button)
            await StartingPlayerDice.RollAsync(button, () => _viewModel.RotateRandom());
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (_viewModel.IsChoosingColor)
            _viewModel.CloseColorPicker();
        else if (_viewModel.CanInteract && !_isNavigating)
            await Shell.Current.GoToAsync("..", false);
    }

    /// <summary>Closes color selection on system back and protects loading or navigation before allowing departure.</summary>
    protected override bool OnBackButtonPressed() {
        if (_viewModel.IsChoosingColor) {
            _viewModel.CloseColorPicker();
            return true;
        }
        return _isNavigating || _viewModel.IsBusy || base.OnBackButtonPressed();
    }

    private async void OnStartClicked(object? sender, EventArgs e) {
        if (_isNavigating || !_viewModel.CanStart)
            return;
        Guid? id = await _viewModel.StartAsync();
        if (id == null)
            return;
        _isNavigating = true;
        try {
            await _liveGames.SelectAsync(id.Value);
            if (Shell.Current is AppShell shell) {
                shell.CaptureGameSessionCaller(useRoot: true);
                shell.RememberGameSession(id.Value, _viewModel.GameKey);
            }
            await Shell.Current.GoToAsync(nameof(ManualRunningPage), false,
                new ShellNavigationQueryParameters { [NavigationParameters.GameSessionId] = id.Value });
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open started manual session.");
            await AppDialogPage.ShowAsync(this, AppResources.RunningGame, AppResources.ManualSessionLoadFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }
}
