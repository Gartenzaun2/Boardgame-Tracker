using BoardgameTracker.Core.Groups;
using System.Globalization;
using BoardgameTracker.App.Diagnostics;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Core.GameSessions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace BoardgameTracker.App.Features.Groups.ListGroups;

/// <summary>
/// Shows assigned groups and eligible alternatives for the selected game. Users can open a group,
/// start a new draft or assign an existing group before opening it.
/// </summary>
/// <remarks>
/// After a successful assignment the group leaves the picker before the list reloads.
/// If navigation fails, the assigned row can open the group without repeating the write.
/// Returning to the page refreshes both lists from storage.
/// </remarks>
public partial class GroupListViewModel : ObservableObject {
    private readonly IEnumerable<IGameSettingsNavigation> _settings;
    private readonly INavigationService _navigationService;
    private readonly GroupsQuery _groupsQuery;
    private readonly AddGroupGameUseCase _addGroupGameUseCase;
    private readonly GamesQuery _gamesQuery;
    private readonly ILogger<GroupListViewModel> _logger;

    /// <summary>Signals the end of the current sequence of loads. Null means the next caller must run the loop.</summary>
    private TaskCompletionSource? _loading;
    /// <summary>Holds the latest unprocessed request. Even a non-cancelable default token counts as a request.</summary>
    private CancellationToken? _pendingLoad;
    /// <summary>Identifies a visit to a game, so leaving and returning to the same key invalidates earlier work.</summary>
    private int _contextVersion;

    public GroupListViewModel(GroupsQuery groupsQuery, AddGroupGameUseCase addGroupGameUseCase, GamesQuery gamesQuery, ILogger<GroupListViewModel> logger, INavigationService navigationService, IEnumerable<IGameSettingsNavigation> settings) {
        _settings = settings;
        _groupsQuery = groupsQuery;
        _addGroupGameUseCase = addGroupGameUseCase;
        _gamesQuery = gamesQuery;
        _logger = logger;
        _navigationService = navigationService;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(IsWorking))]
    [NotifyCanExecuteChangedFor(nameof(GoBackCommand))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract), nameof(IsWorking))]
    [NotifyCanExecuteChangedFor(nameof(GoBackCommand))]
    public partial bool IsNavigating { get; private set; }

    public bool IsWorking => IsBusy || IsNavigating;
    private bool IsNotWorking => !IsWorking;
    public bool CanInteract => !IsBusy && !IsNavigating && ActiveSubdialog == GroupListSubdialog.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public string SelectedGameKey { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedGameName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeText { get; private set; } = string.Empty;

    public IReadOnlyList<GroupListItemViewModel> Groups { get; private set; } = [];
    public bool IsEmpty => Groups.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChoose))]
    public partial bool CanCreate { get; private set; }

    public IReadOnlyList<AvailableGroupRow> AvailableGroups { get; private set; } = [];
    public bool CanChoose => CanCreate && AvailableGroups.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    public partial GroupListSubdialog ActiveSubdialog { get; private set; }

    #region Localized UI Text

    [ObservableProperty]
    public partial string EmptyMessage { get; private set; } = string.Empty;

    #endregion

    public bool SetGameContext(string key) {
        if (SelectedGameKey == key)
            return false;

        LeaveGameContext();
        SelectedGameKey = key;
        SelectedGameName = string.Empty;
        BadgeText = string.Empty;
        EmptyMessage = string.Empty;
        ErrorMessage = null;
        CanCreate = false;
        SetGroups([], []);
        return true;
    }

    /// <summary>Prevent late queries and assignments from navigating away from a newer page.</summary>
    public void LeaveGameContext() {
        _contextVersion++;
        _pendingLoad = null;
        ActiveSubdialog = GroupListSubdialog.None;
    }

    /// <summary>
    /// Refreshes the selected game's groups. Overlapping UI callers wait until the last requested refresh finishes.
    /// </summary>
    /// <remarks>
    /// <para>The first caller owns the loop. Each pass takes the token from <c>_pendingLoad</c> and clears
    /// the slot before querying. The pattern match unwraps the nullable token only when a request exists.
    /// A later call fills the slot again and awaits <c>_loading.Task</c> instead of starting another query.</para>
    /// <para>After each query, a filled slot makes the current result obsolete. Leaving the game clears
    /// the slot and advances <c>_contextVersion</c>, so even a result with no replacement is discarded.</para>
    /// <para>The owner completes the shared <c>TaskCompletionSource</c> after clearing the busy state.
    /// Continuations run asynchronously so waiting callers cannot resume inline inside <c>SetResult</c>.
    /// Completion signals that processing ended, even when a query failed.</para>
    /// </remarks>
    /// <param name="cancellationToken">Passed to queries if this request is processed. Canceling it does
    /// not interrupt the shared wait. A cancellation exception from a current query follows the load error path.</param>
    /// <example>
    /// <list type="number">
    /// <item><description>A starts a query and leaves the pending slot empty.</description></item>
    /// <item><description>B requests a refresh, then C replaces B's token before A resumes.</description></item>
    /// <item><description>A discards the query result and runs one more pass with C's token.</description></item>
    /// <item><description>If no further request arrives, the loop exits and releases B and C.</description></item>
    /// </list>
    /// </example>
    public async Task LoadAsync(CancellationToken cancellationToken = default) {
        if (string.IsNullOrWhiteSpace(SelectedGameKey))
            return;

        _pendingLoad = cancellationToken;
        if (_loading != null) {
            await _loading.Task;
            return;
        }

        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _loading = completion;
        try {
            IsBusy = true;
            while (_pendingLoad is CancellationToken token) {
                _pendingLoad = null;
                await LoadGroupsAsync(_contextVersion, token);
            }
        } finally {
            _loading = null;
            IsBusy = false;
            completion.SetResult();
        }
    }

    private async Task LoadGroupsAsync(int version, CancellationToken cancellationToken) {
        bool IsObsolete() => version != _contextVersion || _pendingLoad.HasValue;

        ErrorMessage = null;
        try {
            GameEnablement? game = await _gamesQuery.FindByKeyAsync(SelectedGameKey, cancellationToken);
            if (IsObsolete())
                return;

            // The editor can hide a game or delete a manual game that has no sessions.
            if (game == null || !game.IsEnabled) {
                SetGroups([], []);
                CanCreate = false;
                await _navigationService.GoBackAsync();
                return;
            }

            PlayerAndGroupAvailability availability = await _groupsQuery.GetPlayerAndGroupAvailabilityAsync(cancellationToken);
            if (IsObsolete())
                return;

            IReadOnlyList<GroupGameSessionOverview> rows = await _groupsQuery.ListAssignedByGameAsync(game.Game.Id, cancellationToken);
            if (IsObsolete())
                return;

            IReadOnlyList<Group> available = await _groupsQuery.ListAvailableForGameAsync(game.Game, cancellationToken);
            if (IsObsolete())
                return;

            SelectedGameName = game.Game.Name;
            BadgeText = game.Game.BadgeText;
            CanCreate = availability.HasPlayers;
            if (!availability.HasPlayers)
                EmptyMessage = AppResources.FirstPlayerHint;
            else if (!availability.HasGroups)
                EmptyMessage = AppResources.FirstGroupHint;
            else
                EmptyMessage = AppResources.NoGroupsForGame;

            SetGroups(rows.Select(CreateRow).ToArray(), available.Select(group =>
                new AvailableGroupRow(group)).ToArray());
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load groups for game.");
            if (!IsObsolete())
                ErrorMessage = AppResources.LoadGroupsFailed;
        }
    }

    private static GroupListItemViewModel CreateRow(GroupGameSessionOverview row) {
        string lastStartedText = string.Empty;
        if (row.LastStartedAt is DateTimeOffset lastStartedAt) {
            string localStart = lastStartedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
            lastStartedText = string.Format(CultureInfo.CurrentCulture, AppResources.LastPlayedFormat, localStart);
        }

        return new(row, lastStartedText);
    }

    private void SetGroups(IReadOnlyList<GroupListItemViewModel> assigned, IReadOnlyList<AvailableGroupRow> available) {
        Groups = assigned;
        AvailableGroups = available;
        OnPropertyChanged(nameof(Groups));
        OnPropertyChanged(nameof(AvailableGroups));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CanChoose));
    }

    [RelayCommand]
    private async Task CreateGroupAsync() {
        if (!CanCreate || !CanInteract)
            return;

        if (!TryBeginNavigation())
            return;

        ErrorMessage = null;

        try {
            await _navigationService.OpenGroupCreationAsync(SelectedGameKey);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open group creation.");
            ErrorMessage = AppResources.NavigationFailed;
        } finally {
            EndNavigation();
        }
    }

    [RelayCommand]
    private void ChooseExisting() {
        if (CanChoose && CanInteract)
            ActiveSubdialog = GroupListSubdialog.SelectExistingGroup;
    }

    [RelayCommand]
    public async Task SelectExistingAsync(AvailableGroupRow? group) {
        // A delayed tap can refer to an earlier list even when the new list contains the same ID.
        if (group == null || group.Id == Guid.Empty || !AvailableGroups.Any(candidate => ReferenceEquals(candidate, group)))
            return;

        if (!TryBeginNavigation())
            return;

        ErrorMessage = null;

        int version = _contextVersion;
        string gameKey = SelectedGameKey;
        try {
            GameEnablement current = await _gamesQuery.GetByKeyAsync(gameKey);
            if (version != _contextVersion)
                return;
            if (!current.IsEnabled)
                throw new InvalidOperationException("The selected game is disabled.");
            await _addGroupGameUseCase.AddGroupGameAsync(group.Id, current.Game.Id);
            if (version != _contextVersion) {
                // The assignment was committed for the old context. Refresh the visible list without
                // opening the old group over the page the user has since selected.
                await _navigationService.RefreshVisibleGroupsAsync();
                return;
            }

            SetGroups(Groups, AvailableGroups.Where(candidate => candidate.Id != group.Id).ToArray());
            await LoadAsync();
            if (version != _contextVersion)
                return;

            ActiveSubdialog = GroupListSubdialog.None;
            await _navigationService.OpenGroupAsync(SelectedGameKey, group.Id);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not assign and open game group.");
            if (version == _contextVersion)
                ErrorMessage = UserErrorMessage.Create(AppResources.OpenGroupFailed, exception);
        } finally {
            EndNavigation();
        }
    }

    [RelayCommand]
    private void CloseSelection() {
        if (!IsWorking)
            ActiveSubdialog = GroupListSubdialog.None;
    }

    [RelayCommand]
    public async Task OpenGroupAsync(GroupListItemViewModel? group) {
        if (group == null || group.Id == Guid.Empty || !Groups.Any(item => ReferenceEquals(item, group)))
            return;

        if (!TryBeginNavigation())
            return;

        ErrorMessage = null;

        try {
            await _navigationService.OpenGroupAsync(SelectedGameKey, group.Id);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open game group.");
            ErrorMessage = UserErrorMessage.Create(AppResources.OpenGroupFailed, exception);
        } finally {
            EndNavigation();
        }
    }

    [RelayCommand]
    private async Task OpenSettingsAsync() {
        if (!CanInteract || string.IsNullOrWhiteSpace(SelectedGameKey))
            return;

        if (!TryBeginNavigation())
            return;

        ErrorMessage = null;
        try {
            if (!await _settings.TryOpenAsync(SelectedGameKey))
                ErrorMessage = AppResources.GameSettingsUnavailable;
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not open settings for game {GameKey}.", SelectedGameKey);
            ErrorMessage = AppResources.NavigationFailed;
        } finally {
            EndNavigation();
        }
    }

    [RelayCommand(CanExecute = nameof(IsNotWorking))]
    private async Task GoBackAsync() {
        if (!IsNotWorking)
            return;
        if (ActiveSubdialog != GroupListSubdialog.None) {
            CloseSelection();
            return;
        }
        if (!TryBeginNavigation())
            return;

        ErrorMessage = null;

        try {
            await _navigationService.GoBackAsync();
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not leave group selection.");
            ErrorMessage = AppResources.NavigationFailed;
        } finally {
            EndNavigation();
        }
    }

    /// <returns>True when navigation acquired the existing busy guard; false while loading or another navigation is pending.</returns>
    public bool TryBeginNavigation() {
        if (IsBusy || IsNavigating)
            return false;

        IsNavigating = true;
        return true;
    }

    public void EndNavigation()
        => IsNavigating = false;
}

public sealed record AvailableGroupRow {
    private readonly Group _group;

    public AvailableGroupRow(Group group) {
        _group = group;
        PlayerNames = string.Join(" · ", group.Players.Select(groupPlayer => groupPlayer.Player.Name));
    }

    public Guid Id => _group.Id;
    public string Name => _group.Name;
    public string PlayerNames { get; }
}

public sealed record GroupListItemViewModel {
    private readonly GroupGameSessionOverview _row;

    public GroupListItemViewModel(GroupGameSessionOverview row, string lastStartedText) {
        _row = row;
        LastStartedText = lastStartedText;
        PlayerNames = string.Join(" · ", row.Group.Players.Select(groupPlayer => groupPlayer.Player.Name));
    }

    public Guid Id => _row.Group.Id;
    public string Name => _row.Group.Name;
    public string PlayerNames { get; }
    public string LastStartedText { get; }
    public Guid? OpenGameSessionId => _row.OpenGameSessionId;
    public GameSessionStatus? OpenGameSessionStatus => _row.OpenGameSessionStatus;
    public bool IsOpenGameSessionPaused => _row.IsOpenGameSessionPaused;
    public bool HasOpenGameSession => OpenGameSessionId.HasValue;
    public bool HasLastStartedAt => !string.IsNullOrWhiteSpace(LastStartedText);
}

public enum GroupListSubdialog {
    None,
    SelectExistingGroup
}
