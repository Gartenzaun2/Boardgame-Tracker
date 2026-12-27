using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Features.Settings.Licenses;

public partial class LicenseListPage : ContentPage {
    private readonly LicenseListViewModel _viewModel;
    private readonly ILogger<LicenseListPage> _logger;

    public LicenseListPage(LicenseListViewModel viewModel, ILogger<LicenseListPage> logger) {
        InitializeComponent();
        _viewModel = viewModel;
        _logger = logger;
        BindingContext = viewModel;
    }

    private bool _isNavigating;

    protected override async void OnAppearing() {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private async void OnLicenseClicked(object? sender, EventArgs e) {
        if (_isNavigating || _viewModel.IsBusy || sender is not Button { CommandParameter: ThirdPartyLicense license }
            || !_viewModel.Components.Any(component => ReferenceEquals(component, license)))
            return;

        _isNavigating = true;

        try {
            await Shell.Current.GoToAsync(nameof(LicenseDetailPage), false, new ShellNavigationQueryParameters {
                [NavigationParameters.LicenseComponentId] = license.Id
            });
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open license detail for {ComponentId}.", license.Id);
            await AppDialogPage.ShowAsync(this, AppResources.OpenSourceLicenses, AppResources.LicensesLoadFailed, AppResources.Ok);
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (_isNavigating || _viewModel.IsBusy)
            return;

        _isNavigating = true;

        try {
            await Shell.Current.GoToAsync("..", false);
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnRetryClicked(object? sender, EventArgs e)
        => await _viewModel.LoadAsync();

    /// <summary>Blocks system back during loading or navigation so an unfinished transition is not interrupted.</summary>
    protected override bool OnBackButtonPressed()
        => _isNavigating || _viewModel.IsBusy || base.OnBackButtonPressed();
}
