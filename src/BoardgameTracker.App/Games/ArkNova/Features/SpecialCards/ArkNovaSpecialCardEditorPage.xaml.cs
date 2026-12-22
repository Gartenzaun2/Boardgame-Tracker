using BoardgameTracker.App.Navigation;

namespace BoardgameTracker.App.Games.ArkNova.Features.SpecialCards;

public partial class ArkNovaSpecialCardEditorPage : ContentPage, IQueryAttributable {
    private readonly ArkNovaSpecialCardEditorViewModel _viewModel;
    private Guid? _specialCardId;
    private bool _isLeaving;
    public ArkNovaSpecialCardEditorPage(ArkNovaSpecialCardEditorViewModel viewModel) {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        _viewModel.SavedAsync = () => Shell.Current.GoToAsync("..", false);
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        _specialCardId = null;
        if (query.TryGetValue(NavigationParameters.SpecialCardId, out object? value) && value is not null) {
            if (value is not Guid id || id == Guid.Empty)
                throw new InvalidOperationException("Invalid special-card navigation ID.");
            _specialCardId = id;
        }
    }

    protected override async void OnAppearing() {
        base.OnAppearing();
        if (!_viewModel.IsSaved)
            await _viewModel.LoadAsync(_specialCardId);
    }

    private async void OnSaveClicked(object? sender, EventArgs e) {
        if (_isLeaving || !_viewModel.IsEditorContentEnabled)
            return;
        _isLeaving = true;
        try {
            await _viewModel.SaveAsync();
        } finally {
            _isLeaving = false;
        }
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (_viewModel.IsSaved) {
            await _viewModel.SaveAsync();
            return;
        }
        if (_isLeaving || !_viewModel.IsEditorContentEnabled)
            return;
        _isLeaving = true;
        try {
            await Shell.Current.GoToAsync("..", false);
        } finally {
            _isLeaving = false;
        }
    }

    private void OnSymbolClicked(object? sender, EventArgs e) {
        if (sender is Button { CommandParameter: string position } && int.TryParse(position, out int index))
            _viewModel.OpenSymbolPicker(index);
    }

    private void OnSymbolOptionTapped(object? sender, TappedEventArgs e) {
        if (e.Parameter is ArkNovaSymbolOption option)
            _viewModel.SelectSymbol(option.Symbol);
    }

    private void OnCloseSymbolPickerClicked(object? sender, EventArgs e)
        => _viewModel.CloseSymbolPicker();

    /// <summary>Handles system back by retrying saved departure or closing symbol selection before leaving the editor.</summary>
    protected override bool OnBackButtonPressed() {
        // The synchronous back callback dispatches the asynchronous close/navigation flow.
        if (_isLeaving || _viewModel.IsBusy)
            return true;
        if (_viewModel.IsSaved) {
            Dispatcher.Dispatch(async () => await _viewModel.SaveAsync());
            return true;
        }
        if (!_viewModel.IsSymbolPickerVisible)
            return base.OnBackButtonPressed();
        _viewModel.CloseSymbolPicker();
        return true;
    }
}
