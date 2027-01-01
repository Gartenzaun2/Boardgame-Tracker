using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.Core.Players;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.Games.ManualGames;

namespace BoardgameTracker.App.Games.ManualGames.Features.Settings;

public partial class ManualGameEditorPage : ContentPage, IQueryAttributable {
    private readonly ManualGameEditorViewModel _viewModel;
    private string? _gameKey;

    public ManualGameEditorPage(ManualGameEditorViewModel viewModel) {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue(NavigationParameters.GameKey, out object? key))
            _gameKey = key as string;
    }

    /// <summary>Modal dismissal must preserve the settings draft already initialized by the ViewModel.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (!AppDialogPage.IsOpen(this))
            await _viewModel.LoadAsync(_gameKey);
        LiveSwitch.Configure(_gameKey);
    }

    private async void OnEnabledToggled(object? sender, ToggledEventArgs e)
        => await _viewModel.SetEnabledAsync(e.Value);

    /// <summary>Edits a private copy of the unsaved palette. Only explicit confirmation changes the editor draft.</summary>
    /// <remarks>
    /// The modal flag locks the editor while the dialog is built and displayed. Cancel and
    /// Back return early from the try block. A presentation failure reports the error and
    /// returns from the catch block. All paths run finally, restoring the editor even on
    /// early return. Only confirmation reaches ApplyColors after that unlock, when CanEdit
    /// can succeed again. The stored game still changes only on a successful editor save.
    /// </remarks>
    private async void OnAllowedColorsClicked(object? sender, EventArgs e) {
        if (!_viewModel.CanEdit)
            return;

        HashSet<PlayerColor> selected = [.. _viewModel.AllowedColors];
        _viewModel.IsModalDialogOpen = true;
        try {
            Label count = new();
            ResourceDictionary resources = Microsoft.Maui.Controls.Application.Current!.Resources;
            Button all = new() { Text = AppResources.SelectAll, Style = (Style)resources["TextActionButton"] };
            Button apply = new() { Text = AppResources.Apply, Style = (Style)resources["PrimaryCompactButton"] };
            VerticalStackLayout editor = new() { Spacing = 8, Children = { count, new Label { Text = _viewModel.ColorHint }, all } };
            Dictionary<PlayerColor, Button> choices = [];
            foreach (PlayerColor color in Enum.GetValues<PlayerColor>()) {
                Button choice = new() {
                    BackgroundColor = PlayerColorPresentation.GetBackground(color),
                    TextColor = PlayerColorPresentation.GetText(color),
                    MinimumHeightRequest = 48
                };
                choice.Clicked += (_, _) => {
                    if (!selected.Add(color))
                        selected.Remove(color);
                    RefreshSelection();
                };
                choices.Add(color, choice);
                editor.Children.Add(choice);
            }

            void RefreshSelection() {
                count.Text = ManualGameEditorViewModel.FormatColorCount(selected.Count);
                apply.IsEnabled = selected.Count >= _viewModel.MinimumColors;
                foreach ((PlayerColor color, Button choice) in choices) {
                    bool active = selected.Contains(color);
                    string name = PlayerColorPresentation.GetName(color);
                    choice.Text = active ? $"✓  {name}" : name;
                    SemanticProperties.SetDescription(choice, active ? $"{name} · {AppResources.SelectedSymbol}" : name);
                    choice.IsEnabled = !active || selected.Count > _viewModel.MinimumColors;
                }
            }

            all.Clicked += (_, _) => {
                selected.UnionWith(choices.Keys);
                RefreshSelection();
            };
            RefreshSelection();
            if (!await AppDialogPage.EditAsync(this, AppResources.ManualAllowedColors, editor, apply))
                return;
        } catch (Exception exception) {
            _viewModel.ReportDialogFailure(exception);
            return;
        } finally {
            _viewModel.IsModalDialogOpen = false;
        }
        _viewModel.ApplyColors(selected);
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

    private async void OnDeleteClicked(object? sender, EventArgs e) {
        if (!await _viewModel.RefreshDeleteEligibilityAsync())
            return;

        bool confirmed;
        _viewModel.IsModalDialogOpen = true;
        try {
            confirmed = await AppDialogPage.ShowAsync(this, AppResources.DeleteManualGame,
                AppResources.DeleteManualGameQuestion, AppResources.DeleteManualGame, AppResources.Cancel, destructive: true);
        } catch (Exception exception) {
            _viewModel.ReportDialogFailure(exception);
            return;
        } finally {
            _viewModel.IsModalDialogOpen = false;
        }

        if (!confirmed)
            return;

        if (!await _viewModel.DeleteAsync())
            return;

        if (_viewModel.DeletionWarning is string warning) {
            _viewModel.IsModalDialogOpen = true;
            try {
                await AppDialogPage.ShowAsync(this, AppResources.DeleteManualGame, warning, AppResources.Ok);
            } catch (Exception exception) {
                _viewModel.ReportDialogFailure(exception);
                return;
            } finally {
                _viewModel.IsModalDialogOpen = false;
            }
        }

        await _viewModel.GoBackCommand.ExecuteAsync(null);
    }

    /// <summary>Uses the header departure command so saved settings stay frozen after navigation failure.</summary>
    protected override bool OnBackButtonPressed() {
        _viewModel.GoBackCommand.Execute(null);
        return true;
    }
}
