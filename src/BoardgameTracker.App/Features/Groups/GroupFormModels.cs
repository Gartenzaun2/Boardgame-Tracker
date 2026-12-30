using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using BoardgameTracker.App.Resources.Localization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BoardgameTracker.App.Features.Groups;

public sealed partial class GroupPlayerDraft : ObservableObject {
    private readonly string? _newName;
    private readonly bool _newIsGuest;

    public GroupPlayerDraft(Player player) => ExistingPlayer = player;

    public GroupPlayerDraft(string name, bool isGuest) {
        _newName = name;
        _newIsGuest = isGuest;
    }

    internal Player? ExistingPlayer { get; }
    public Guid? PlayerId => ExistingPlayer?.Id;
    public string Name => ExistingPlayer?.Name ?? _newName!;
    public bool IsGuest => ExistingPlayer?.IsGuest ?? _newIsGuest;

    [ObservableProperty]
    public partial int Position { get; set; }

    [ObservableProperty]
    public partial bool CanMoveUp { get; set; }

    [ObservableProperty]
    public partial bool CanMoveDown { get; set; }

    public static void RefreshPositionsAndMoveAvailability(IReadOnlyList<GroupPlayerDraft> players) {
        for (int index = 0; index < players.Count; index++) {
            players[index].Position = index + 1;
            players[index].CanMoveUp = index > 0;
            players[index].CanMoveDown = index < players.Count - 1;
        }
    }
}

public sealed class GroupGameSelection(Game game, bool isSelected, bool canRemove = true, bool isEnabled = true, bool isRequired = false) : ObservableObject {
    private bool _isSelected = isRequired || isSelected;

    internal Game Game => game;
    public int MaximumPlayers => game.MaxPlayers;
    public int MinimumPlayers => game.MinPlayers;
    public Guid Id => game.Id;
    public string Name => game.Name;
    public bool IsEnabled { get; } = isEnabled;

    /// <summary>Only the calling game and persisted assignments with open game sessions stay locked across draft changes.</summary>
    public bool CanChange { get; } = !isRequired && (!isSelected || canRemove);

    public bool IsSelected {
        get => _isSelected;
        set {
            if (CanChange)
                SetProperty(ref _isSelected, value);
        }
    }

    #region Localized UI Text

    public string LockReason => isRequired ? AppResources.RequiredGroupGame : AppResources.GroupGameLocked;

    #endregion

    public bool SupportsPlayerCount(int count)
        => count >= MinimumPlayers && count <= MaximumPlayers;
}

public sealed record DuplicateGroupRow {
    private readonly Group _group;

    public DuplicateGroupRow(Group group, string playerNames) {
        _group = group;
        PlayerNames = playerNames;
    }

    public Guid Id => _group.Id;
    public string Name => _group.Name;
    public string PlayerNames { get; }
    public bool IsArchived => _group.IsArchived;
    public string ActionText => IsArchived ? AppResources.ReactivateGroup : AppResources.ReuseGroup;
}
