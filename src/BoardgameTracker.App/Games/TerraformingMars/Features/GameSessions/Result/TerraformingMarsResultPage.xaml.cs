using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Result;

public partial class TerraformingMarsResultPage : ContentPage, IQueryAttributable {
    private readonly TerraformingMarsResultViewModel _viewModel;
    private readonly TerraformingMarsGameSessionNavigationHandler _sessionNavigation;
    private readonly ResultNavigation _resultNavigation;
    private Guid _gameSessionId;

    public TerraformingMarsResultPage(TerraformingMarsResultViewModel viewModel, TerraformingMarsGameSessionNavigationHandler sessionNavigation, ResultNavigation resultNavigation) {
        InitializeComponent();
        _viewModel = viewModel;
        _sessionNavigation = sessionNavigation;
        _resultNavigation = resultNavigation;
        BindingContext = viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue(NavigationParameters.GameSessionId, out object? value) && value is Guid id) {
            _gameSessionId = id;
            bool historical = query.TryGetValue(NavigationParameters.ResultIsHistorical, out object? context) && context is true;
            PageHeader.ShowBack = historical;
            EditButton.IsVisible = historical;
            DoneButton.IsVisible = !historical;
        }
    }

    /// <summary>Reload the recorded values after returning from the correction form.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (!AppDialogPage.IsOpen(this))
            await _viewModel.LoadAsync(_gameSessionId);
    }

    private async void OnEditClicked(object? sender, EventArgs e) {
        if (!EditButton.IsVisible || _viewModel.IsBusy || !_viewModel.CanCorrect)
            return;

        await _resultNavigation.OpenEditorAsync(this, () => _sessionNavigation.OpenCorrectionAsync(_gameSessionId));
    }

    private async void OnDoneClicked(object? sender, EventArgs e)
        => await _resultNavigation.ReturnAsync(this);

    /// <summary>System back leaves the entire session flow, just like the header and Done button.</summary>
    protected override bool OnBackButtonPressed() {
        Dispatcher.Dispatch(async () => await _resultNavigation.ReturnAsync(this));
        return true;
    }
}
