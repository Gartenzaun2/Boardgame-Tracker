using BoardgameTracker.App.Navigation;

namespace BoardgameTracker.App.Features.Settings.Licenses;

public partial class LicenseDetailPage : ContentPage, IQueryAttributable {
    private readonly LicenseDetailViewModel _viewModel;

    public LicenseDetailPage(LicenseDetailViewModel viewModel) {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    private string _componentId = string.Empty;
    private bool _isNavigating;

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        _componentId = query.TryGetValue(NavigationParameters.LicenseComponentId, out object? value) && value is string id
            ? id : string.Empty;
    }

    protected override async void OnAppearing() {
        base.OnAppearing();
        await _viewModel.LoadAsync(_componentId);
    }

    private async void OnRetryClicked(object? sender, EventArgs e)
        => await _viewModel.LoadAsync(_componentId);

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

    /// <summary>Blocks system back during loading or navigation so an unfinished transition is not interrupted.</summary>
    protected override bool OnBackButtonPressed()
        => _isNavigating || _viewModel.IsBusy || base.OnBackButtonPressed();
}
