using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;

namespace BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Result;

public partial class ArkNovaResultPage : ContentPage, IQueryAttributable {
    private readonly ArkNovaResultViewModel _viewModel;
    private readonly ResultNavigation _resultNavigation;

    public ArkNovaResultPage(ArkNovaResultViewModel viewModel, ResultNavigation resultNavigation) {
        InitializeComponent();
        _resultNavigation = resultNavigation;
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    /// <summary>Reload the saved result when returning from historical correction.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        await _viewModel.LoadAsync(_gameSessionId);
    }

    private async void OnEditClicked(object? sender, EventArgs e) {
        if (!EditButton.IsVisible)
            return;

        await _resultNavigation.OpenEditorAsync(this, () => Shell.Current.GoToAsync(nameof(ArkNovaScoringPage), false, new ShellNavigationQueryParameters {
            [NavigationParameters.GameSessionId] = _gameSessionId
        }));
    }

    private async void OnDoneClicked(object? sender, EventArgs e)
        => await _resultNavigation.ReturnAsync(this);

    /// <summary>System back leaves the entire session flow, just like the header and Done button.</summary>
    protected override bool OnBackButtonPressed() {
        Dispatcher.Dispatch(async () => await _resultNavigation.ReturnAsync(this));
        return true;
    }
}
