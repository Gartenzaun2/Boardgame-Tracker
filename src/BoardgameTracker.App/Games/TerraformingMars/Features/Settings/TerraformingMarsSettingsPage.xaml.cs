using BoardgameTracker.App.Features.Settings.MyGames;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.Settings;

public partial class TerraformingMarsSettingsPage : ContentPage {
    private readonly TerraformingMarsSettingsViewModel _viewModel;
    private readonly MyGamesViewModel _gamesSettingsViewModel;

    /// <summary>Prevents overlapping modal presentation and navigation while awaiting Shell.</summary>
    private bool _isChoosingOrNavigating;

    public TerraformingMarsSettingsPage(TerraformingMarsSettingsViewModel viewModel, MyGamesViewModel gamesSettingsViewModel) {
        InitializeComponent();
        _viewModel = viewModel;
        _gamesSettingsViewModel = gamesSettingsViewModel;
        BindingContext = viewModel;
    }

    /// <summary>Refresh enablement after returning from material management.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (AppDialogPage.IsOpen(this))
            return;
        _viewModel.Load();
        EnablementPanel.IsEnabled = false;
        await _gamesSettingsViewModel.LoadAsync();
        EnablementPanel.BindingContext = _gamesSettingsViewModel.Games.SingleOrDefault(game => game.GameKey == TerraformingMarsGame.Key);
        EnablementPanel.IsEnabled = !_gamesSettingsViewModel.HasError && EnablementPanel.BindingContext != null;
        EnablementError.Text = _gamesSettingsViewModel.ErrorMessage;
        EnablementError.IsVisible = _gamesSettingsViewModel.HasError;
        LiveSwitch.Configure(TerraformingMarsGame.Key);
    }

    private async void OnGameEnabledToggled(object? sender, ToggledEventArgs e) {
        if (sender is not Switch { BindingContext: GameSettingsRow row } || _gamesSettingsViewModel.IsBusy)
            return;
        EnablementPanel.IsEnabled = false;
        await _gamesSettingsViewModel.SetEnabledAsync(row, e.Value);
        EnablementPanel.IsEnabled = true;
        EnablementError.Text = _gamesSettingsViewModel.ErrorMessage;
        EnablementError.IsVisible = _gamesSettingsViewModel.HasError;
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (!_isChoosingOrNavigating)
            await Shell.Current.GoToAsync("..", false);
    }

    private async void OnContentLanguageClicked(object? sender, EventArgs e) {
        if (_isChoosingOrNavigating)
            return;
        _isChoosingOrNavigating = true;
        try {
            await AppDialogPage.ChooseAsync(this, AppResources.ContentLanguage, [AppResources.MarsEnglish], 0);
        } finally {
            _isChoosingOrNavigating = false;
        }
    }

    private async void OnPlansClicked(object? sender, EventArgs e)
        => await OpenAsync(TerraformingMarsMaterialKind.Plan);

    private async void OnCorporationsClicked(object? sender, EventArgs e)
        => await OpenAsync(TerraformingMarsMaterialKind.Corporation);

    private async Task OpenAsync(TerraformingMarsMaterialKind kind) {
        if (_isChoosingOrNavigating)
            return;
        _isChoosingOrNavigating = true;
        try {
            await Shell.Current.GoToAsync(nameof(TerraformingMarsMaterialsPage), false,
                new ShellNavigationQueryParameters { [nameof(TerraformingMarsMaterialKind)] = kind });
        } finally {
            _isChoosingOrNavigating = false;
        }
    }
}
