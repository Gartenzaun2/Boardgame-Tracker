using BoardgameTracker.App.LiveGames;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Running;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Preparation;

public partial class TerraformingMarsPreparationPage : ContentPage, IQueryAttributable, IPreparationPage {
    public bool HasDraft => _viewModel.Clock.IsAvailable;
    private readonly TerraformingMarsPreparationViewModel _viewModel;
    private readonly INavigationService _navigation;
    private readonly ILogger<TerraformingMarsPreparationPage> _logger;
    private string _gameKey = string.Empty;
    private Guid _groupId;
    private bool _isNavigating;
    private readonly LiveGameCoordinator _liveGames;

    public TerraformingMarsPreparationPage(TerraformingMarsPreparationViewModel viewModel, ILogger<TerraformingMarsPreparationPage> logger, LiveGameCoordinator liveGames, INavigationService navigation) {
        _liveGames = liveGames;
        _navigation = navigation;
        InitializeComponent();
        _viewModel = viewModel;
        _logger = logger;
        BindingContext = viewModel;
    }

    public TerraformingMarsPreparationViewModel ViewModel => _viewModel;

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

    private async void OnPlanClicked(object? sender, EventArgs e) {
        if (!_viewModel.CanEdit || !_viewModel.HasPlans || _isNavigating)
            return;
        _isNavigating = true;
        try {
            TerraformingMarsPlanChoice[] plans = [.. _viewModel.Plans];
            int index = await AppDialogPage.ChooseAsync(this, AppResources.MarsChoosePlan,
                plans.Select(plan => plan.Name).ToArray(), Array.IndexOf(plans, _viewModel.Plan));
            if (index >= 0)
                _viewModel.Plan = plans[index];
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnCorporationClicked(object? sender, EventArgs e) {
        if (_isNavigating || !_viewModel.CanEdit || sender is not Button { BindingContext: TerraformingMarsPreparationPlayerViewModel player })
            return;

        _isNavigating = true;
        try {
            TerraformingMarsCorporationChoice[] choices = _viewModel.GetAvailableCorporations(player);
            int index = await AppDialogPage.ChooseAsync(this, AppResources.MarsChooseCorporation, choices.Select(choice => choice.Name).ToArray(),
                Array.IndexOf(choices, player.Corporation), searchPlaceholder: AppResources.MarsSearch);
            _viewModel.SelectCorporation(player, index < 0 ? null : choices[index]);
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnLastGameSessionClicked(object? sender, EventArgs e) {
        if (_isNavigating || !_viewModel.CanEdit || _viewModel.LastGameSessionId is not Guid sessionId)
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
            await Shell.Current.GoToAsync(nameof(TerraformingMarsRunningPage), false,
                new ShellNavigationQueryParameters { [NavigationParameters.GameSessionId] = id.Value });
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open started Terraforming Mars session.");
            await AppDialogPage.ShowAsync(this, AppResources.RunningGame, AppResources.MarsLoadFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }
}
