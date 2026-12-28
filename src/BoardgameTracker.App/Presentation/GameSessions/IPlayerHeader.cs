using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.Core.Players;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MauiColor = Microsoft.Maui.Graphics.Color;

namespace BoardgameTracker.App.Presentation.GameSessions;

/// <summary>Shared identity and optional preparation commands. Running rows supply no actions.</summary>
public interface IPlayerHeader {
    string Name { get; }
    string PositionText { get; }
    bool HasOrder { get; }
    bool HasColor { get; }
    string ColorName { get; }
    MauiColor PlayerTextColor { get; }
    PreparationActions? Actions { get; }
}

public sealed record ColorChoice(PlayerColor Color, IRelayCommand Select) {
    public string Name => PlayerColorPresentation.GetName(Color);
    public MauiColor Background => PlayerColorPresentation.GetBackground(Color);
}

/// <summary>Only preparation rows have actions. The game decides which moves and colors are legal.</summary>
public partial class PreparationActions(IRelayCommand? up, IRelayCommand? down, IRelayCommand? palette) : ObservableObject {
    public IRelayCommand? Up { get; } = up;
    public IRelayCommand? Down { get; } = down;
    public IRelayCommand? Palette { get; } = palette;
    public bool HasActions => Up != null || Down != null || Palette != null;
    public bool HasOrderActions => Up != null || Down != null;
    public bool HasPalette => Palette != null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen))]
    public partial IReadOnlyList<ColorChoice> Choices { get; private set; } = [];
    public bool IsOpen => Choices.Count > 0;

    public void Open(IEnumerable<PlayerColor> colors, PlayerColor? current, Action<PlayerColor> select) {
        Choices = colors.Where(color => color != current)
            .Select(color => new ColorChoice(color, new RelayCommand(() => select(color)))).ToArray();
    }

    public void Close()
        => Choices = [];
}
