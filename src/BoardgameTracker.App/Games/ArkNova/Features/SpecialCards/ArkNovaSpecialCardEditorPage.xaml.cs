using BoardgameTracker.App.Navigation;

namespace BoardgameTracker.App.Games.ArkNova.Features.SpecialCards;

public partial class ArkNovaSpecialCardEditorPage : ContentPage, IQueryAttributable {
    private readonly ArkNovaSpecialCardEditorViewModel _viewModel;
    private Guid? _specialCardId;
    public ArkNovaSpecialCardEditorPage(ArkNovaSpecialCardEditorViewModel viewModel) {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    public ArkNovaSpecialCardEditorViewModel ViewModel => _viewModel;

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        _specialCardId = null;
        if (query.TryGetValue(NavigationParameters.SpecialCardId, out object? value) && value is not null) {
            if (value is not Guid id || id == Guid.Empty)
                throw new InvalidOperationException("Invalid special-card navigation ID.");
            _specialCardId = id;
        }
    }

    /// <summary>A committed card stays locked if departure failed. Reloading would turn a retry into another edit.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        if (!_viewModel.IsSaveCompleted)
            await _viewModel.LoadAsync(_specialCardId);
    }

    /// <summary>Routes synchronous system back through the editor so it can close its picker or retry departure.</summary>
    protected override bool OnBackButtonPressed() {
        Dispatcher.Dispatch(async () => await _viewModel.GoBackCommand.ExecuteAsync(null));
        return true;
    }
}
