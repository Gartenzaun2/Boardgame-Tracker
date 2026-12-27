using BoardgameTracker.App.Presentation.GameSessions;

namespace BoardgameTracker.App.Presentation.Controls;

public partial class PlacementSelection : ContentView {
    public PlacementSelection() => InitializeComponent();

    private void OnPlacementClicked(object? sender, EventArgs e) {
        if (BindingContext is IPlacementSelection selection && sender is Button { CommandParameter: PlacementOptionViewModel option })
            selection.SelectPlacement(option.PlayerId, option.Placement);
    }
}
