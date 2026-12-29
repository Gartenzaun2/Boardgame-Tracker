using Microsoft.EntityFrameworkCore;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.App.Games.ArkNova.Navigation;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.App;
using BoardgameTracker.App.Features.Groups.CreateGroup;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.Settings.Navigation;
using BoardgameTracker.Core.GameSessions;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class GroupCreationNavigationTests {
    [Theory(DisplayName = "Management completion removes only the completed forms")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ManagementCompletionRemovesOnlyCompletedFormsAsync(bool fromDuplicates) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), db);
        Shell.Current = shell;
        await shell.NavigateToMainSectionAsync(AppMainSection.Participants);
        ShellNavigationService navigation = new([], new(db));
        CreateGroupViewModel draft = Draft(db, navigation);
        var stack = shell.CurrentItem.CurrentItem.Navigation.NavigationStackPages;
        Page caller = stack[0];
        stack.Add(new CreateGroupPage { ViewModel = draft });
        if (fromDuplicates)
            stack.Add(new DuplicateGroupPage { ViewModel = draft });
        await navigation.CompleteGroupCreationAsync(draft, new(db.Group.Id, null, fromDuplicates));
        Assert.Same(caller, Assert.Single(stack));
        Assert.Equal(fromDuplicates ? "../.." : "..", shell.Calls[^1].Route);
        Assert.False(shell.Animations[^1]);
    }

    [Theory(DisplayName = "Reusing a group opens its current game session and returns to the group list")]
    [InlineData(false, "ArkNovaRunningPage")]
    [InlineData(true, "ArkNovaScoringPage")]
    public async Task ResumeFromDuplicateAsync(bool scoring, string expectedRoute) {
        CancellationToken token = TestContext.Current.CancellationToken;
        await using SliceDatabase db = await SliceDatabase.CreateAsync(assignGame: true);
        GameSession gameSession = await db.AddSessionAsync(scoring);
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), db);
        Shell.Current = shell;
        await shell.NavigateToGroupsForGameAsync("ark-nova");
        var stack = shell.CurrentItem.CurrentItem.Navigation.NavigationStackPages;
        Page groupList = stack[^1];
        ArkNovaGameSessionNavigationHandler handler = new(new(db, TestGameContent.Create()));
        ShellNavigationService navigation = new([handler], new(db));
        CreateGroupViewModel draft = Draft(db, navigation);
        draft.SetCallingGame("ark-nova");
        await draft.LoadAsync(token);
        draft.GroupName = "Ignored";
        foreach (SelectablePlayer player in draft.AvailablePlayers.ToArray())
            draft.AddExistingPlayerCommand.Execute(player);
        stack.Add(new CreateGroupPage { ViewModel = draft });
        await draft.SaveCommand.ExecuteAsync(null);
        // The Shell double pushes a generic page for routes. Supply the bound duplicate page.
        stack[^1] = new DuplicateGroupPage { ViewModel = draft };
        await draft.ReuseDuplicateCommand.ExecuteAsync(Assert.Single(draft.Duplicates));

        Assert.True(draft.IsSaveCompleted);
        Assert.False(draft.HasError);
        Assert.Equal(expectedRoute, shell.Calls[^1].Route);
        Assert.Equal(gameSession.Id, shell.Calls[^1].Parameters[NavigationParameters.GameSessionId]);
        Assert.Same(groupList, stack[^2]);
        await shell.ReturnToGameSessionCallerAsync();
        Assert.Same(groupList, stack[^1]);
    }

    [Fact(DisplayName = "Retry after group creation resolves a newly started game session without another insert")]
    public async Task ResolveCurrentTargetOnRetryAsync() {
        CancellationToken token = TestContext.Current.CancellationToken;
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), db);
        Shell.Current = shell;
        await shell.NavigateToGroupsForGameAsync("ark-nova");
        ArkNovaGameSessionNavigationHandler handler = new(new(db, TestGameContent.Create()));
        ShellNavigationService navigation = new([handler], new(db));
        CreateGroupViewModel draft = Draft(db, navigation);
        draft.SetCallingGame("ark-nova");
        await draft.LoadAsync(token);
        draft.GroupName = "New group";
        draft.AddExistingPlayerCommand.Execute(draft.AvailablePlayers.Single(player => player.Id == db.First.Id));
        shell.CurrentItem.CurrentItem.Navigation.NavigationStackPages.Add(new CreateGroupPage { ViewModel = draft });
        shell.FailNextNavigation = NavigationFailurePoint.Before;
        await draft.SaveCommand.ExecuteAsync(null);
        Assert.True(draft.IsSaveCompleted);
        Assert.True(draft.HasError);
        Assert.Equal("ArkNovaPreparationPage", shell.Calls[^1].Route);

        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Guid groupId = await verify.GroupGames.Select(groupGame => groupGame.GroupId).SingleAsync(token);
        GameSession gameSession = new(db.GameId, groupId, DateTimeOffset.UtcNow, [db.First.Id]);
        verify.GameSessions.Add(gameSession);
        await verify.SaveChangesAsync(token);
        await draft.SaveCommand.ExecuteAsync(null);
        Assert.False(draft.HasError);
        Assert.Equal("ArkNovaRunningPage", shell.Calls[^1].Route);
        Assert.Equal(gameSession.Id, shell.Calls[^1].Parameters[NavigationParameters.GameSessionId]);
        Assert.Equal(2, await verify.Groups.CountAsync(token));
        Assert.Single(await verify.GroupGames.ToArrayAsync(token));
        Assert.Single(await verify.GameSessions.ToArrayAsync(token));
    }

    [Fact(DisplayName = "Play completion removes the draft after preparation opens")]
    public async Task PlayCompletionRemovesDraftAfterPreparationOpensAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync(assignGame: true);
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), db);
        Shell.Current = shell;
        PreparationHandler handler = new(shell);
        ShellNavigationService navigation = new([handler], new(db));
        CreateGroupViewModel draft = Draft(db, navigation);
        CreateGroupViewModel otherDraft = Draft(db, navigation);
        var stack = shell.CurrentItem.CurrentItem.Navigation.NavigationStackPages;
        CreateGroupPage creation = new() { ViewModel = draft };
        DuplicateGroupPage duplicates = new() { ViewModel = draft };
        CreateGroupPage unrelated = new() { ViewModel = otherDraft };
        stack.AddRange([unrelated, creation, duplicates]);
        GroupSaveOutcome outcome = new(db.Group.Id, "ark-nova", true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => navigation.CompleteGroupCreationAsync(draft, outcome));
        Assert.Contains(creation, stack);
        Assert.Contains(duplicates, stack);
        Assert.Contains(unrelated, stack);
        handler.Fail = false;
        await navigation.CompleteGroupCreationAsync(draft, outcome);
        Assert.DoesNotContain(creation, stack);
        Assert.DoesNotContain(duplicates, stack);
        Assert.Contains(unrelated, stack);
        Assert.Same(handler.Preparation, stack[^1]);
        Assert.Equal(new[] { ("ark-nova", db.Group.Id), ("ark-nova", db.Group.Id) }, handler.Attempts);
    }

    [Fact(DisplayName = "Draft navigation passes duplicate context directly")]
    public async Task DraftNavigationPassesDuplicateContextDirectlyAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), db);
        Shell.Current = shell;
        ShellNavigationService navigation = new([], new(db));
        CreateGroupViewModel draft = Draft(db, navigation);
        await navigation.OpenGroupCreationAsync("selected-game");
        Assert.Equal(nameof(CreateGroupPage), shell.Calls[^1].Route);
        Assert.Equal("selected-game", shell.Calls[^1].Parameters[NavigationParameters.GameKey]);
        await navigation.ShowGroupDuplicatesAsync(draft);
        Assert.Equal(nameof(DuplicateGroupPage), shell.Calls[^1].Route);
        Assert.Same(draft, shell.Calls[^1].Parameters[NavigationParameters.GroupDraft]);
        Assert.All(shell.Animations, animation => Assert.False(animation));
    }

    [Fact(DisplayName = "Management opens each editor with its own creation flag or identity")]
    public async Task OpenManagementEditorsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), db);
        Shell.Current = shell;
        ShellNavigationService navigation = new([], new(db));

        await navigation.OpenPlayerCreationAsync();
        Assert.Equal("EditPlayerPage", shell.Calls[^1].Route);
        Assert.Equal(true, shell.Calls[^1].Parameters[NavigationParameters.NewPlayer]);
        await navigation.OpenPlayerEditorAsync(db.First.Id);
        Assert.Equal("EditPlayerPage", shell.Calls[^1].Route);
        Assert.Equal(db.First.Id, shell.Calls[^1].Parameters[NavigationParameters.PlayerId]);
        await navigation.OpenGroupCreationAsync();
        Assert.Equal("CreateGroupPage", shell.Calls[^1].Route);
        Assert.Equal(true, shell.Calls[^1].Parameters[NavigationParameters.GroupManagement]);
        Assert.False(shell.Calls[^1].Parameters.ContainsKey(NavigationParameters.GameKey));
        await navigation.OpenGroupEditorAsync(db.Group.Id);
        Assert.Equal("EditGroupPage", shell.Calls[^1].Route);
        Assert.Equal(db.Group.Id, shell.Calls[^1].Parameters[NavigationParameters.GroupId]);
    }

    private static CreateGroupViewModel Draft(SliceDatabase db, INavigationService navigation)
        => new(new(db), new(db), new(db), new(db), new(db, new GameEnabledStoreFake()), navigation, NullLogger<CreateGroupViewModel>.Instance);

    private sealed class PreparationHandler(AppShell shell) : IGameSessionNavigationHandler {
        public bool Fail { get; set; } = true;

        public Page Preparation { get; } = new();
        public List<(string Key, Guid GroupId)> Attempts { get; } = [];
        public bool CanHandle(string gameKey)
            => gameKey == "ark-nova";

        public string DisplayName => "Game";
        public string BadgeText => "G";
        public Task OpenGameSessionAsync(Guid gameSessionId, bool fromPreparation = false)
            => Task.CompletedTask;

        public Task OpenGroupAsync(string gameKey, Guid groupId, OpenGameSession? openGameSession) {
            Attempts.Add((gameKey, groupId));
            Assert.Null(openGameSession);
            if (Fail)
                throw new InvalidOperationException("Preparation unavailable");
            shell.CurrentItem.CurrentItem.Navigation.NavigationStackPages.Add(Preparation);
            return Task.CompletedTask;
        }
    }
}
