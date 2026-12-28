using BoardgameTracker.Core.Games.TerraformingMars;

namespace BoardgameTracker.App.Games.TerraformingMars.Features.Settings;

public partial class TerraformingMarsMaterialsPage : ContentPage, IQueryAttributable {
    public TerraformingMarsMaterialsViewModel ViewModel { get; }

    public TerraformingMarsMaterialsPage(TerraformingMarsMaterialsViewModel viewModel) {
        ViewModel = viewModel;
        InitializeComponent();
        BindingContext = viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue(nameof(TerraformingMarsMaterialKind), out object? value) && value is TerraformingMarsMaterialKind kind)
            ViewModel.Kind = kind;
    }

    protected override async void OnAppearing() {
        base.OnAppearing();
        await ViewModel.LoadAsync();
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (ViewModel.CanInteract)
            await Shell.Current.GoToAsync("..", false);
    }

    /// <summary>Close the material editor first and keep the page open during a write.</summary>
    protected override bool OnBackButtonPressed() {
        if (ViewModel.CanInteract)
            return base.OnBackButtonPressed();
        ViewModel.Cancel();
        return true;
    }
}
