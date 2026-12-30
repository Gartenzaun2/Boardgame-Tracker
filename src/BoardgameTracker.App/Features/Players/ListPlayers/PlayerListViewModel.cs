using BoardgameTracker.App.Navigation;
using CommunityToolkit.Mvvm.Input;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using System.Collections.ObjectModel;
using System.Globalization;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Players;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Features.Players.ListPlayers;

/// <summary>Manages the player and group lists together so filtering out all players does not itself disable group management.</summary>
public partial class PlayerListViewModel : ObservableObject {
    private readonly PlayersQuery _playersQuery;
    private readonly GroupsQuery _groupsQuery;
    private readonly INavigationService _navigationService;
    private readonly ILogger<PlayerListViewModel> _logger;

    public PlayerListViewModel(PlayersQuery playersQuery, GroupsQuery groupsQuery, INavigationService navigationService, ILogger<PlayerListViewModel> logger) {
        _playersQuery = playersQuery;
        _groupsQuery = groupsQuery;
        _navigationService = navigationService;
        _logger = logger;
    }

    /// <summary>Filter changes during a load request one more pass so the latest input is not lost while busy.</summary>
    private bool _isReloadRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    [NotifyCanExecuteChangedFor(nameof(CreatePlayerCommand), nameof(CreateGroupCommand), nameof(EditPlayerCommand), nameof(EditGroupCommand))]
    public partial bool IsBusy { get; private set; }
    private bool IsNotBusy => !IsBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(IsEmpty))]
    public partial string? ErrorMessage { get; private set; }
    public bool HasError => ErrorMessage != null;

    [ObservableProperty]
    public partial bool ShowGroups { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateGroupCommand))]
    public partial bool HasPlayers { get; private set; }
    private bool CanCreateGroup => IsNotBusy && HasPlayers;

    public ObservableCollection<PlayerListRow> Players { get; } = [];
    public bool IsEmpty => Players.Count == 0 && !IsBusy && !HasError;

    [ObservableProperty]
    public partial bool IncludeGuests { get; set; }

    [ObservableProperty]
    public partial bool IncludeArchived { get; set; }

    public ObservableCollection<GroupManagementRow> Groups { get; } = [];

    [ObservableProperty]
    public partial bool IncludeArchivedGroups { get; set; }

    [RelayCommand]
    public void SelectPlayers() {
        if (!IsBusy)
            ShowGroups = false;
    }

    [RelayCommand]
    public void SelectGroups() {
        if (IsNotBusy && HasPlayers)
            ShowGroups = true;
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task CreatePlayerAsync() {
        if (!IsNotBusy)
            return;

        await OpenEditorAsync(_navigationService.OpenPlayerCreationAsync);
    }

    [RelayCommand(CanExecute = nameof(CanCreateGroup))]
    private async Task CreateGroupAsync() {
        if (!CanCreateGroup)
            return;

        await OpenEditorAsync(_navigationService.OpenGroupCreationAsync);
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task EditPlayerAsync(PlayerListRow? row) {
        if (!IsNotBusy || row == null || !Players.Any(player => ReferenceEquals(player, row)))
            return;

        Guid playerId = row.Player.Id;
        if (playerId != Guid.Empty)
            await OpenEditorAsync(() => _navigationService.OpenPlayerEditorAsync(playerId));
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task EditGroupAsync(GroupManagementRow? row) {
        if (!IsNotBusy || row == null || row.Id == Guid.Empty || !Groups.Any(group => ReferenceEquals(group, row)))
            return;

        await OpenEditorAsync(() => _navigationService.OpenGroupEditorAsync(row.Id));
    }

    private async Task OpenEditorAsync(Func<Task> navigateAsync) {
        IsBusy = true;
        ErrorMessage = null;
        try {
            await navigateAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open management editor.");
            ErrorMessage = AppResources.PlayerNavigationFailed;
        } finally {
            IsBusy = false;
        }

        if (_isReloadRequested)
            await LoadAsync();
    }

    partial void OnIncludeGuestsChanged(bool value)
        => _ = LoadAsync();

    partial void OnIncludeArchivedChanged(bool value)
        => _ = LoadAsync();

    partial void OnIncludeArchivedGroupsChanged(bool value)
        => _ = LoadAsync();

    /// <summary>Reloads both lists using the current filters. Calls made while busy request a later refresh and return immediately.</summary>
    /// <remarks>
    /// Each pass clears the flag before reading. Filter changes during the queries can therefore
    /// request another pass after the current rows are displayed. The loop uses the original caller's
    /// token and stops on failure or cancellation. If editor navigation owns the busy flag, its
    /// finally block starts the deferred load instead.
    /// </remarks>
    public async Task LoadAsync(CancellationToken cancellationToken = default) {
        if (IsBusy) {
            _isReloadRequested = true;
            return;
        }

        try {
            IsBusy = true;

            do {
                _isReloadRequested = false;
                ErrorMessage = null;

                IReadOnlyList<Player> players = await _playersQuery.ListAsync(IncludeGuests, IncludeArchived, cancellationToken);
                HasPlayers = players.Count > 0 || await _playersQuery.HasPlayersAsync(cancellationToken);
                if (!HasPlayers)
                    ShowGroups = false;

                IReadOnlyList<Group> groups = await _groupsQuery.ListAsync(IncludeArchivedGroups, cancellationToken);
                Groups.Clear();
                foreach (Group group in groups)
                    Groups.Add(new(group));

                Players.Clear();
                foreach (Player player in players)
                    Players.Add(new(player));
            } while (_isReloadRequested && !cancellationToken.IsCancellationRequested);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load players.");
            ErrorMessage = AppResources.PlayersLoadFailed;
        } finally {
            IsBusy = false;
        }
    }
}

public sealed record PlayerListRow(Player Player) {
    public string Name => Player.Name;
    public bool IsGuest => Player.IsGuest;
    public bool IsArchived => Player.IsArchived;
    public bool HasStatus => IsGuest || IsArchived;
    public string CreatedText => string.Format(AppResources.PlayerCreatedFormat, Player.CreatedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture));
}

public sealed record GroupManagementRow {
    private readonly Group _group;

    public GroupManagementRow(Group group) {
        _group = group;
        PlayerNames = string.Join(" · ", group.Players.Select(groupPlayer => groupPlayer.Player.Name));
    }

    public Guid Id => _group.Id;
    public string Name => _group.Name;
    public string PlayerNames { get; }
    public bool IsArchived => _group.IsArchived;
}
