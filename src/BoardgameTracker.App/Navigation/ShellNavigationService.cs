using BoardgameTracker.App.Features.Groups.EditGroup;
using BoardgameTracker.App.Features.Groups.ListGroups;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.App.Features.Players.EditPlayer;
using BoardgameTracker.App.Features.Groups.CreateGroup;
using BoardgameTracker.Application.Settings.Navigation;

namespace BoardgameTracker.App.Navigation;

/// <summary>Adapts ViewModel navigation requests to the active MAUI AppShell.</summary>
public sealed class ShellNavigationService : INavigationService {
    private readonly GroupsQuery _groupsQuery;
    private readonly IEnumerable<IGameSessionNavigationHandler> _gameSessionNavigationHandlers;

    public ShellNavigationService(IEnumerable<IGameSessionNavigationHandler> gameSessionNavigationHandlers, GroupsQuery groupsQuery) {
        _groupsQuery = groupsQuery;
        _gameSessionNavigationHandlers = gameSessionNavigationHandlers;
    }

    // Resolve the active Shell only when called: constructor injection could create
    // a cycle through AppShell's Pages and their ViewModels.
    public Task GoBackAsync()
        => AppShell.CurrentInstance.GoToAsync("..", false);

    public Task NavigateToMainSectionAsync(AppMainSection section)
        => AppShell.CurrentInstance.NavigateToMainSectionAsync(section);

    public async Task OpenGroupAsync(string gameKey, Guid groupId) {
        IGameSessionNavigationHandler handler = _gameSessionNavigationHandlers.Single(handler => handler.CanHandle(gameKey));
        OpenGameSession? openGameSession = await _groupsQuery.FindLatestOpenGameSessionForAssignedGroupAsync(gameKey, groupId);
        await handler.OpenGroupAsync(gameKey, groupId, openGameSession);
    }

    public Task OpenLastGameSessionAsync(string gameKey, Guid gameSessionId) {
        IGameSessionNavigationHandler handler = _gameSessionNavigationHandlers.Single(handler => handler.CanHandle(gameKey));
        return handler.OpenGameSessionAsync(gameSessionId, fromPreparation: true);
    }

    public Task OpenPlayerCreationAsync()
        => AppShell.CurrentInstance.GoToAsync(nameof(EditPlayerPage), false,
            new ShellNavigationQueryParameters { [NavigationParameters.NewPlayer] = true });

    public Task OpenPlayerEditorAsync(Guid playerId)
        => AppShell.CurrentInstance.GoToAsync(nameof(EditPlayerPage), false,
            new ShellNavigationQueryParameters { [NavigationParameters.PlayerId] = playerId });

    private static Page? CurrentPage => AppShell.CurrentInstance.CurrentItem.CurrentItem.Navigation.NavigationStack.LastOrDefault();

    public Task CloseGroupEditorAsync(EditGroupViewModel editor) {
        if (CurrentPage is EditGroupPage page && ReferenceEquals(page.ViewModel, editor))
            return GoBackAsync();

        return Task.CompletedTask;
    }

    public Task RefreshVisibleGroupsAsync() {
        if (CurrentPage is GroupListPage page)
            return page.ViewModel.LoadAsync();

        return Task.CompletedTask;
    }

    public Task OpenGroupEditorAsync(Guid groupId)
        => AppShell.CurrentInstance.GoToAsync(nameof(EditGroupPage), false,
            new ShellNavigationQueryParameters { [NavigationParameters.GroupId] = groupId });

    public Task OpenGroupCreationAsync()
        => AppShell.CurrentInstance.GoToAsync(nameof(CreateGroupPage), false,
            new ShellNavigationQueryParameters { [NavigationParameters.GroupManagement] = true });

    public Task OpenGroupCreationAsync(string gameKey)
        => AppShell.CurrentInstance.GoToAsync(nameof(CreateGroupPage), false,
            new ShellNavigationQueryParameters { [NavigationParameters.GameKey] = gameKey });

    public Task ShowGroupDuplicatesAsync(CreateGroupViewModel draft)
        => AppShell.CurrentInstance.GoToAsync(nameof(DuplicateGroupPage), false,
            new ShellNavigationQueryParameters { [NavigationParameters.GroupDraft] = draft });

    public async Task CompleteGroupCreationAsync(CreateGroupViewModel draft, GroupSaveOutcome outcome) {
        // A tab switch may have replaced the draft with a different navigation stack.
        bool IsDraft(Page page) =>
            page is CreateGroupPage creation && ReferenceEquals(creation.ViewModel, draft)
            || page is DuplicateGroupPage duplicate && ReferenceEquals(duplicate.ViewModel, draft);

        if (CurrentPage is not Page current || !IsDraft(current)) {
            await RefreshVisibleGroupsAsync();
            return;
        }

        if (outcome.GameKey == null) {
            await AppShell.CurrentInstance.GoToAsync(outcome.FromDuplicates ? "../.." : "..", false);
            return;
        }

        await OpenGroupAsync(outcome.GameKey, outcome.GroupId);

        // Remove only this draft after the module has opened its destination.
        var navigation = AppShell.CurrentInstance.CurrentItem.CurrentItem.Navigation;
        foreach (Page page in navigation.NavigationStack.Where(IsDraft).ToArray())
            navigation.RemovePage(page);
    }
}
