using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.App.Games.ManualGames.Features.Settings;

public partial class ManualPreparationSettingsPage : ContentPage {
    private readonly ManualGameEditorViewModel _viewModel;

    public ManualPreparationSettingsPage(ManualGameEditorViewModel viewModel) {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        try {
            await Navigation.PopAsync();
        } catch (Exception exception) {
            _viewModel.ReportDialogFailure(exception);
        }
    }
}
