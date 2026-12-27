using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ArkNova.SpecialCards;

namespace BoardgameTracker.App.Games.ArkNova.Features.SpecialCards;

public partial class ArkNovaSpecialCardsPage : ContentPage {
    private readonly ArkNovaSpecialCardsViewModel _viewModel;
    private bool _isNavigating;
    public ArkNovaSpecialCardsPage(ArkNovaSpecialCardsViewModel viewModel) {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    /// <summary>Reapply the current archive filter after editing a card, skipping local modal transitions.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (AppDialogPage.IsOpen(this))
            return;
        await _viewModel.LoadAsync();
    }

    private async void OnBackClicked(object? sender, EventArgs e)
        => await NavigateAsync(null, true);

    private async void OnNewClicked(object? sender, EventArgs e)
        => await NavigateAsync(null, false);

    private async void OnEditClicked(object? sender, EventArgs e) {
        if (sender is ImageButton { CommandParameter: ArkNovaSpecialCardListItem item }
            && _viewModel.Cards.Any(card => ReferenceEquals(card, item)))
            await NavigateAsync(item.Card.Card.Id, false);
    }

    private async Task NavigateAsync(Guid? id, bool back) {
        if (_isNavigating || _viewModel.IsBusy)
            return;
        _isNavigating = true;
        try {
            if (back)
                await Shell.Current.GoToAsync("..", false);
            else
                await Shell.Current.GoToAsync(nameof(ArkNovaSpecialCardEditorPage), false, new ShellNavigationQueryParameters { [NavigationParameters.SpecialCardId] = id! });
        } finally {
            _isNavigating = false;
        }
    }

    private async void OnInfoClicked(object? sender, EventArgs e)
        => await AppDialogPage.ShowAsync(this, AppResources.SpecialCardManagementTitle,
            AppResources.SpecialCardUsageHint, AppResources.Ok);
}
