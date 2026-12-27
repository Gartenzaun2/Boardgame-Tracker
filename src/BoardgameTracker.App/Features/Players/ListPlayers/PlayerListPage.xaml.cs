using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.App.Features.Players.ListPlayers;

public partial class PlayerListPage : ContentPage {
    public PlayerListPage(PlayerListViewModel viewModel) {
        ViewModel = viewModel;
        InitializeComponent();
        BindingContext = viewModel;
    }

    public PlayerListViewModel ViewModel { get; }

    /// <summary>Reload after returning from an editor, but preserve the list when dismissing the info dialog.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (!AppDialogPage.IsOpen(this))
            await ViewModel.LoadAsync();
    }

    public void SelectPlayers()
        => ViewModel.SelectPlayers();

    private async void OnInfoClicked(object? sender, EventArgs e)
        => await AppDialogPage.ShowAsync(this, AppResources.Participants, AppResources.PlayersInfo, AppResources.Ok);

    protected override bool OnBackButtonPressed()
        => ViewModel.IsBusy || base.OnBackButtonPressed();
}
