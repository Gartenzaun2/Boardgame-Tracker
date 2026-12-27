using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using Microsoft.Maui.Dispatching;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Running;

public partial class TerraformingMarsRunningPage : ContentPage, IQueryAttributable {
    private readonly TerraformingMarsRunningViewModel _viewModel;
    private readonly TerraformingMarsGameSessionNavigationHandler _navigation;
    private readonly ILogger<TerraformingMarsRunningPage> _logger;
    private Guid _sessionId;
    private bool _isTransitioning;
    private readonly IDispatcherTimer _clock;
    public TerraformingMarsRunningPage(TerraformingMarsRunningViewModel viewModel, TerraformingMarsGameSessionNavigationHandler navigation, ILogger<TerraformingMarsRunningPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _navigation = navigation;
        _logger = logger;
        BindingContext = viewModel;
        _clock = Dispatcher.CreateTimer();
        _clock.Interval = TimeSpan.FromSeconds(1);
        _clock.Tick += (_, _) => _viewModel.RefreshClock();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue(NavigationParameters.GameSessionId, out object? value) && value is Guid id)
            _sessionId = id;
    }

    /// <summary>Subscribe while visible so a live display action can refresh the clock without rebuilding the roster.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        _clock.Start();
        if (_viewModel.LiveGames is { } liveGames)
            liveGames.TimingChanged += OnTimingChanged;
        PageHeader.SetTimingPageVisible(true);
        if (!AppDialogPage.IsOpen(this))
            await _viewModel.LoadAsync(_sessionId);
        LiveSwitch.Configure(_viewModel.GameKey, _sessionId);
    }

    private void OnTimingChanged(Guid id) {
        Dispatcher.Dispatch(async () => {
            if (id == _sessionId)
                await _viewModel.RefreshTimingAsync(id);
        });
    }

    protected override void OnDisappearing() {
        if (_viewModel.LiveGames is { } liveGames)
            liveGames.TimingChanged -= OnTimingChanged;
        PageHeader.SetTimingPageVisible(false);
        _clock.Stop();
        base.OnDisappearing();
    }

    private async Task ReturnAsync() {
        if (_isTransitioning || !_viewModel.CanInteract)
            return;
        _isTransitioning = true;
        try {
            await ((AppShell)Shell.Current).ReturnToGameSessionCallerAsync();
        } finally {
            _isTransitioning = false;
        }
    }

    private async void OnBackClicked(object? sender, EventArgs e)
        => await ReturnAsync();

    /// <summary>Routes system back to the retained session caller instead of popping an arbitrary session page.</summary>
    protected override bool OnBackButtonPressed() {
        // The synchronous back callback dispatches the asynchronous close/navigation flow.
        if (_viewModel.CanInteract && !_isTransitioning)
            Dispatcher.Dispatch(async () => await ReturnAsync());
        return true;
    }

    private async void OnEndClicked(object? sender, EventArgs e) {
        if (_isTransitioning || !_viewModel.CanInteract)
            return;
        _isTransitioning = true;
        try {
            if (await _viewModel.BeginScoringAsync())
                await _navigation.ContinueAsync(_viewModel.SessionId);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open Terraforming Mars scoring.");
            await AppDialogPage.ShowAsync(this, AppResources.Scoring,
                _viewModel.IsScoring ? AppResources.NavigationAfterScoringStartedFailed : AppResources.ScoringLoadFailed, AppResources.Ok);
        } finally {
            _isTransitioning = false;
        }
    }

    private async void OnDiscardClicked(object? sender, EventArgs e) {
        if (!_viewModel.CanInteract || _isTransitioning)
            return;
        bool confirmed;
        _viewModel.IsConfirming = true;
        try {
            confirmed = await AppDialogPage.ShowAsync(this, AppResources.DiscardGameTitle, AppResources.DiscardGameMessage,
                AppResources.Discard, AppResources.Cancel, destructive: true);
        } finally {
            _viewModel.IsConfirming = false;
        }
        if (await _viewModel.DiscardAsync(confirmed))
            await ReturnAsync();
    }
}
