using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Features.Games.ListGames;

public partial class GamesPage : ContentPage {
    private readonly GamesViewModel _viewModel;
    private readonly IGameCreationNavigation _gameCreationNavigation;
    private readonly ILogger<GamesPage> _logger;

    public GamesPage(GamesViewModel viewModel, IGameCreationNavigation gameCreationNavigation, ILogger<GamesPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _gameCreationNavigation = gameCreationNavigation;
        _logger = logger;
        BindingContext = viewModel;
    }

    private bool _isNavigating;

    /// <summary>Refresh availability after leaving settings or creation. Dismissing an information dialog needs no reload.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (!AppDialogPage.IsOpen(this))
            await _viewModel.LoadAsync();
    }

    private async void OnCreateGameClicked(object? sender, EventArgs e) {
        if (_isNavigating || _viewModel.IsBusy)
            return;
        _isNavigating = true;
        try {
            await _gameCreationNavigation.NavigateToCreationAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open game creation.");
            await ShowNavigationErrorAsync(AppResources.NavigationFailed);
        } finally {
            _isNavigating = false;
        }
    }

    private async Task ShowNavigationErrorAsync(string message) {
        try {
            await AppDialogPage.ShowAsync(this, AppResources.Games, message, AppResources.Ok);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not show the game navigation error.");
        }
    }

    private async void OnInfoClicked(object? sender, EventArgs e)
        => await AppDialogPage.ShowAsync(this, AppResources.Games, AppResources.GameCatalogHint, AppResources.Ok);

    private async void OnGameTapped(object? sender, TappedEventArgs e) {
        if (_isNavigating || _viewModel.IsBusy || e.Parameter is not GameSelectionRow { CanOpen: true } row
            || !_viewModel.Games.Any(game => ReferenceEquals(game, row)))
            return;
        _isNavigating = true;
        IsEnabled = false;
        try {
            if (Shell.Current is AppShell shell)
                await shell.NavigateToGroupsForGameAsync(row.Key);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open groups for the selected game.");
            await ShowNavigationErrorAsync(AppResources.OpenGroupFailed);
        } finally {
            _isNavigating = false;
            IsEnabled = true;
        }
    }
}
