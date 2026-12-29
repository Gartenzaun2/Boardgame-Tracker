using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Presentation.Controls;

namespace BoardgameTracker.App.Features.Groups.ListGroups;

public partial class GroupListPage : ContentPage, IQueryAttributable {
    private readonly GroupListViewModel _viewModel;

    private bool _appeared;

    public GroupListPage(GroupListViewModel viewModel) {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    public GroupListViewModel ViewModel => _viewModel;
    public string GameKey => _viewModel.SelectedGameKey;

    public async void ApplyQueryAttributes(IDictionary<string, object> query) {
        // Shell may omit a consumed parameter when the settings page pops.
        if (!query.TryGetValue(NavigationParameters.GameKey, out object? value) && !string.IsNullOrWhiteSpace(GameKey))
            return;

        if (value is not string key || string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("A game context is required.");

        // Shell can deliver a new key after the page has already appeared.
        if (_viewModel.SetGameContext(key) && _appeared)
            await _viewModel.LoadAsync();
    }

    /// <summary>Refresh assignments after preparation or group editing, skipping the appearance caused by a local dialog.</summary>
    protected override async void OnAppearing() {
        base.OnAppearing();
        _appeared = true;
        if (AppDialogPage.IsOpen(this))
            return;

        _viewModel.EndNavigation();
        await _viewModel.LoadAsync();
    }

    protected override void OnDisappearing() {
        base.OnDisappearing();
        if (AppDialogPage.IsOpen(this))
            return;

        _appeared = false;
        _viewModel.LeaveGameContext();
    }

    /// <summary>Uses the header flow to close selection first and handle navigation failures consistently.</summary>
    protected override bool OnBackButtonPressed() {
        _viewModel.GoBackCommand.Execute(null);
        return true;
    }
}
