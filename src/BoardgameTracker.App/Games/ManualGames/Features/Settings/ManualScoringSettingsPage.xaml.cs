using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.App.Games.ManualGames.Features.Settings;

public partial class ManualScoringSettingsPage : ContentPage {
    private readonly ManualGameEditorViewModel _viewModel;

    public ManualScoringSettingsPage(ManualGameEditorViewModel viewModel) {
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

    private async void OnResultModeClicked(object? sender, EventArgs e) {
        if (!_viewModel.CanEdit)
            return;
        _viewModel.IsModalDialogOpen = true;
        try {
            int selected = await AppDialogPage.ChooseAsync(this, AppResources.ManualResultModeLabel, _viewModel.ResultChoices, (int)_viewModel.ResultMode);
            if (selected >= 0)
                _viewModel.ResultMode = (ManualResultMode)selected;
        } catch (Exception exception) {
            _viewModel.ReportDialogFailure(exception);
        } finally {
            _viewModel.IsModalDialogOpen = false;
        }
    }

    private async void OnPointsModeClicked(object? sender, EventArgs e) {
        if (!_viewModel.CanEdit)
            return;
        _viewModel.IsModalDialogOpen = true;
        try {
            int selected = await AppDialogPage.ChooseAsync(this, AppResources.ManualPointsModeLabel, _viewModel.PointsChoices, (int)_viewModel.PointsMode);
            if (selected >= 0)
                _viewModel.PointsMode = (ManualPointsMode)selected;
        } catch (Exception exception) {
            _viewModel.ReportDialogFailure(exception);
        } finally {
            _viewModel.IsModalDialogOpen = false;
        }
    }

    private async void OnPointsResultModeClicked(object? sender, EventArgs e) {
        if (!_viewModel.CanEdit || !_viewModel.ShowPointsResult)
            return;
        _viewModel.IsModalDialogOpen = true;
        try {
            int selected = await AppDialogPage.ChooseAsync(this, AppResources.ResultFromPoints, _viewModel.PointsResultChoices, (int)_viewModel.PointsResultMode);
            if (selected >= 0)
                _viewModel.PointsResultMode = (ManualPointsResultMode)selected;
        } catch (Exception exception) {
            _viewModel.ReportDialogFailure(exception);
        } finally {
            _viewModel.IsModalDialogOpen = false;
        }
    }

    private async void OnResultModeInfoClicked(object? sender, EventArgs e) {
        if (!_viewModel.CanEdit)
            return;
        _viewModel.IsModalDialogOpen = true;
        try {
            await AppDialogPage.ShowAsync(this, AppResources.ManualResultModeLabel, AppResources.ManualResultModeInfo, AppResources.Ok);
        } catch (Exception exception) {
            _viewModel.ReportDialogFailure(exception);
        } finally {
            _viewModel.IsModalDialogOpen = false;
        }
    }
}
