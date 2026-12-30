using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.Core.Players;
using CommunityToolkit.Mvvm.ComponentModel;
using BoardgameTracker.Core.GameSessions;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace BoardgameTracker.App.Presentation.GameSessions;

/// <summary>Read-only header for a loaded game session player. Screens rebuild their rows
/// on reload. Editable scores stay in the scoring view model until the user saves them.</summary>
public class GameSessionPlayerViewModel(GameSessionPlayer sessionPlayer) : ObservableObject, IPlayerHeader {
    protected GameSessionPlayer SessionPlayer { get; } = sessionPlayer;

    public Guid PlayerId => SessionPlayer.PlayerId;
    public string Name => SessionPlayer.Player.Name;
    public PreparationActions? Actions => null;
    public int? Position => SessionPlayer.Order;
    public bool HasOrder => Position.HasValue;
    public string PositionText => Position?.ToString() ?? string.Empty;
    public PlayerColor? Color => SessionPlayer.Color;
    public bool HasColor => Color.HasValue;
    public MauiColor ColorBrush => Color is PlayerColor color ? PlayerColorPresentation.GetBackground(color) : MauiColor.FromArgb("#00000000");
    public MauiColor PlayerTextColor => Color is PlayerColor color ? PlayerColorPresentation.GetText(color) : MauiColor.FromArgb("#00000000");
    public string ColorName => Color is PlayerColor color ? PlayerColorPresentation.GetName(color) : string.Empty;
}
