using System.Collections.ObjectModel;
using System.Windows.Input;
using BoardgameTracker.Application.Groups.Colors;
using BoardgameTracker.App.Presentation.PlayerColors;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Core.Players;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BoardgameTracker.App.Features.Groups.Colors;

/// <summary>Offers colors for one roster row and swaps an occupied choice with its previous owner.</summary>
public partial class GroupColorSelectionViewModel : ObservableObject {
    private readonly GamePlayerColorCatalog _catalog;
    private readonly IReadOnlyDictionary<string, GameColorPresentation> _games;

    public GroupColorSelectionViewModel(GamePlayerColorCatalog catalog, IEnumerable<GameColorPresentation> games) {
        _catalog = catalog;
        _games = games.ToDictionary(game => game.GameKey);
    }

    private GroupPlayerItemViewModel? _target;
    private IReadOnlyList<GroupPlayerItemViewModel> _players = [];
    public string? GameKey { get; private set; }

    public bool HasColors => _catalog.Get(GameKey).AllowedColors.Count > 0;
    public string Title => string.Format(AppResources.SetColorForGameFormat,
        GameKey is not null && _games.TryGetValue(GameKey, out GameColorPresentation? game) ? game.Name() : GameKey);
    public string PlayerName => _target?.Name ?? string.Empty;
    public ObservableCollection<GroupColorOption> Options { get; } = [];
    [ObservableProperty]
    public partial GroupColorSubdialog ActiveSubdialog { get; private set; }

    /// <returns>True when the game context changed and any open selection was closed; false when the context was already configured.</returns>
    public bool Configure(string? gameKey) {
        if (GameKey == gameKey)
            return false;
        Close();
        GameKey = gameKey;
        OnPropertyChanged(nameof(HasColors));
        OnPropertyChanged(nameof(Title));
        return true;
    }

    public void Open(GroupPlayerItemViewModel player, IReadOnlyList<GroupPlayerItemViewModel> players) {
        if (!HasColors || !players.Contains(player))
            return;
        _target = player;
        _players = players;
        Options.Clear();
        AddOption(null);
        foreach (PlayerColor color in _catalog.Get(GameKey).AllowedColors)
            AddOption(color);
        OnPropertyChanged(nameof(PlayerName));
        ActiveSubdialog = GroupColorSubdialog.ChooseColor;
    }

    private void AddOption(PlayerColor? color)
        => Options.Add(new(color,
        color is { } value ? PlayerColorPresentation.GetName(value) : AppResources.NoPlayerColor,
        color is { } swatch ? PlayerColorPresentation.GetBackground(swatch) : Microsoft.Maui.Graphics.Colors.Transparent,
        _target?.DefaultColor == color, new Command(() => Select(color))));

    private void Select(PlayerColor? color) {
        if (ActiveSubdialog != GroupColorSubdialog.ChooseColor || _target is null)
            return;
        bool isAllowedColor = color is not { } value || _catalog.Get(GameKey).Allows(value);
        if (!isAllowedColor)
            return;
        GroupPlayerItemViewModel? owner = color is null ? null : _players.FirstOrDefault(player => !ReferenceEquals(player, _target) && player.DefaultColor == color);
        PlayerColor? previous = _target.DefaultColor;
        _target.DefaultColor = color;
        // Selecting an occupied color swaps defaults rather than leaving duplicate assignments.
        if (owner is not null)
            owner.DefaultColor = previous;
        Close();
    }

    [RelayCommand]
    public void Close() {
        ActiveSubdialog = GroupColorSubdialog.None;
        _target = null;
        _players = [];
        Options.Clear();
    }
}

public sealed record GroupColorOption(PlayerColor? Color, string Name, Microsoft.Maui.Graphics.Color Swatch, bool IsSelected, ICommand ChooseCommand) {
    public bool HasSwatch => Color is not null;
}

// The composition root supplies localized game names; group views know no game modules.
public sealed record GameColorPresentation(string GameKey, Func<string> Name);

public enum GroupColorSubdialog {
    None,
    ChooseColor
}
