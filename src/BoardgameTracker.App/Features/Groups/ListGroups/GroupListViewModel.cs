using BoardgameTracker.Core.Groups;
using System.Collections.ObjectModel;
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
/// 1. Load groups assigned to the selected game and eligible groups available for assignment.
/// 2. Select an existing group or create a draft, preserving the selected game's context.
/// 3. Keep successful assignments across navigation failures so retrying only
///    resolves and opens the current target; returning later reloads the filtered lists from persisted data.
/// </summary>
public partial class GroupListViewModel : ObservableObject {
    private readonly IEnumerable<IGameSettingsNavigation> _settings;
    private readonly INavigationService _navigationService;
    private readonly GroupsQuery _groupsQuery;
    private readonly AddGroupGameUseCase _addGroupGameUseCase;
    private readonly GamesQuery _gamesQuery;
    private readonly ILogger<GroupListViewModel> _logger;

    public GroupListViewModel(GroupsQuery groupsQuery, AddGroupGameUseCase addGroupGameUseCase, GamesQuery gamesQuery, ILogger<GroupListViewModel> logger, INavigationService navigationService, IEnumerable<IGameSettingsNavigation> settings) {
        _settings = settings;
        _groupsQuery = groupsQuery;
        _addGroupGameUseCase = addGroupGameUseCase;
        _gamesQuery = gamesQuery;
        _logger = logger;
        _navigationService = navigationService;
        AvailableGroups.CollectionChanged += (_, args) => {
            if (args.Action != System.Collections.Specialized.NotifyCollectionChangedAction.Move)
                OnPropertyChanged(nameof(CanChoose));
        };
        Groups.CollectionChanged += (_, args) => {
            if (args.Action != System.Collections.Specialized.NotifyCollectionChangedAction.Move)
                OnPropertyChanged(nameof(IsEmpty));
        };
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

    public ObservableCollection<GroupListItemViewModel> Groups { get; } = [];
    public bool IsEmpty => Groups.Count == 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChoose))]
    public partial bool CanCreate { get; private set; }

    public ObservableCollection<AvailableGroupRow> AvailableGroups { get; } = [];
    public bool CanChoose => CanCreate && AvailableGroups.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInteract))]
    public partial GroupListSubdialog ActiveSubdialog { get; private set; }

    #region Localized UI Text

    [ObservableProperty]
    public partial string EmptyMessage { get; private set; } = string.Empty;

    #endregion

    public void SetGameContext(string key)
        => SelectedGameKey = key;

    public async Task LoadAsync(CancellationToken cancellationToken = default) {
        if (IsBusy || string.IsNullOrWhiteSpace(SelectedGameKey))
            return;

        IsBusy = true;
        ErrorMessage = null;

        try {
            GameEnablement? game = await _gamesQuery.FindByKeyAsync(SelectedGameKey, cancellationToken);
            // The editor can hide a game or delete a manual game that has no sessions.
            if (game == null || !game.IsEnabled) {
                Groups.Clear();
                AvailableGroups.Clear();
                CanCreate = false;
                await _navigationService.GoBackAsync();
                return;
            }

            SelectedGameName = game.Game.Name;
            BadgeText = game.Game.BadgeText;

            PlayerAndGroupAvailability availability = await _groupsQuery.GetPlayerAndGroupAvailabilityAsync(cancellationToken);
            CanCreate = availability.HasPlayers;
            if (!availability.HasPlayers)
                EmptyMessage = AppResources.FirstPlayerHint;
            else if (!availability.HasGroups)
                EmptyMessage = AppResources.FirstGroupHint;
            else
                EmptyMessage = AppResources.NoGroupsForGame;

            IReadOnlyList<GroupGameSessionOverview> rows = await _groupsQuery.ListAssignedByGameAsync(game.Game.Id, cancellationToken);
            Groups.Clear();
            foreach (GroupGameSessionOverview row in rows) {
                string lastStartedText = string.Empty;
                if (row.LastStartedAt is DateTimeOffset lastStartedAt) {
                    string localStart = lastStartedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
                    lastStartedText = string.Format(CultureInfo.CurrentCulture, AppResources.LastPlayedFormat, localStart);
                }

                string playerNames = string.Join(" · ", row.Group.Players.Select(groupPlayer => groupPlayer.Player.Name));
                Groups.Add(new(row.Group.Id, row.Group.Name, playerNames, lastStartedText,
                    row.OpenGameSessionId, row.OpenGameSessionStatus, row.IsOpenGameSessionPaused));
            }

            AvailableGroups.Clear();
            foreach (Group group in await _groupsQuery.ListAvailableForGameAsync(game.Game, cancellationToken))
                AvailableGroups.Add(new(group.Id, group.Name, string.Join(" · ", group.Players.Select(groupPlayer => groupPlayer.Player.Name))));
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not load groups for game.");
            ErrorMessage = AppResources.LoadGroupsFailed;
        } finally {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CreateGroupAsync() {
        if (!CanCreate || !CanInteract || !TryBeginNavigation())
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
        if (group == null || group.Id == Guid.Empty || !AvailableGroups.Any(candidate => ReferenceEquals(candidate, group)) || !TryBeginNavigation())
            return;

        ErrorMessage = null;

        try {
            GameEnablement current = await _gamesQuery.GetByKeyAsync(SelectedGameKey);
            if (!current.IsEnabled)
                throw new InvalidOperationException("The selected game is disabled.");
            await _addGroupGameUseCase.AddGroupGameAsync(group.Id, current.Game.Id);
            // The assignment is complete even if navigation fails. Retry from the
            // assigned list rather than offering an already assigned group for another write.
            AvailableGroups.Remove(group);
            await LoadAsync();
            ActiveSubdialog = GroupListSubdialog.None;
            await _navigationService.OpenGroupAsync(SelectedGameKey, group.Id);
        } catch (Exception exception) {
            _logger.LogError(exception, "Could not assign and open game group.");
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
        if (group == null || group.Id == Guid.Empty || !Groups.Any(item => ReferenceEquals(item, group)) || !TryBeginNavigation())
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
        if (!CanInteract || string.IsNullOrWhiteSpace(SelectedGameKey) || !TryBeginNavigation())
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

public sealed record AvailableGroupRow(Guid Id, string Name, string PlayerNames);
public sealed record GroupListItemViewModel(Guid Id, string Name, string PlayerNames, string LastStartedText,
    Guid? OpenGameSessionId, GameSessionStatus? OpenGameSessionStatus, bool IsOpenGameSessionPaused) {
    public bool HasOpenGameSession => OpenGameSessionId.HasValue;
    public bool HasLastStartedAt => !string.IsNullOrWhiteSpace(LastStartedText);
}

public enum GroupListSubdialog {
    None,
    SelectExistingGroup
}
