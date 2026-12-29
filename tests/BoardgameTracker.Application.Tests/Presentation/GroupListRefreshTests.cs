using BoardgameTracker.App;
using BoardgameTracker.App.Features.Groups.CreateGroup;
using BoardgameTracker.App.Features.Groups.EditGroup;
using BoardgameTracker.App.Features.Groups.ListGroups;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Settings.Navigation;
using BoardgameTracker.Core.Games;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class GroupListRefreshTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Repeated refreshes replace a pending group snapshot with one fresh read")]
    public async Task CoalesceRefreshesAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync(assignGame: true);
        // Pause the available groups query after the assigned groups have already been read.
        PausedContextFactory factory = new(db, pauseAt: 3);
        GroupListViewModel list = CreateList(db, factory, new EditorNavigationFake());
        List<Guid> published = [];
        list.PropertyChanged += (_, args) => {
            if (args.PropertyName == nameof(list.Groups))
                published.AddRange(list.Groups.Select(group => group.Id));
        };

        Task first = list.LoadAsync(Token);
        await factory.WaitForPauseAsync(first);
        Task second;
        Task third;
        try {
            await new RemoveGroupGameUseCase(db).RemoveGroupGameAsync(db.Group.Id, db.GameId, Token);
            second = list.LoadAsync(Token);
            third = list.LoadAsync(Token);
            Assert.False(second.IsCompleted);
            Assert.False(third.IsCompleted);
        } finally {
            factory.Release.SetResult();
        }
        await Task.WhenAll(first, second, third);

        Assert.False(list.IsBusy);
        Assert.False(list.HasError);
        Assert.Empty(published);
        Assert.Empty(list.Groups);
        Assert.Equal(db.Group.Id, Assert.Single(list.AvailableGroups).Id);
        Assert.Equal(6, factory.Calls);
    }

    [Fact(DisplayName = "Changing games discards the previous game's pending results")]
    public async Task ChangeGameDuringLoadAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync(assignGame: true);
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            seed.Games.Add(new Game("other", "Other", "O", 1, 4));
            await seed.SaveChangesAsync(Token);
        }

        PausedContextFactory factory = new(db, pauseAt: 3);
        GroupListViewModel list = CreateList(db, factory, new EditorNavigationFake());
        Task first = list.LoadAsync(Token);
        await factory.WaitForPauseAsync(first);
        Task next;
        try {
            Assert.True(list.SetGameContext("other"));
            Assert.Empty(list.Groups);
            Assert.Empty(list.AvailableGroups);
            next = list.LoadAsync(Token);
        } finally {
            factory.Release.SetResult();
        }
        await Task.WhenAll(first, next);

        Assert.False(list.HasError);
        Assert.Equal("Other", list.SelectedGameName);
        Assert.Empty(list.Groups);
        Assert.Equal(db.Group.Id, Assert.Single(list.AvailableGroups).Id);
        Assert.False(list.SetGameContext("other"));
    }

    [Theory(DisplayName = "A group save finishing after a tab switch refreshes the visible game without popping it")]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task SwitchTabsDuringEditAsync(bool assigned, bool archived, bool archiveAfterSave) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync(archived, assigned);
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), db);
        Shell.Current = shell;
        await shell.NavigateToMainSectionAsync(AppMainSection.Participants);
        ShellNavigationService navigation = new([], new(db));
        PausedContextFactory write = new(db);
        EditGroupViewModel editor = new(new(db), new(write), new(db, new GameEnabledStoreFake()), navigation,
            NullLogger<EditGroupViewModel>.Instance);
        shell.CurrentItem.CurrentItem.Navigation.NavigationStackPages.Add(new EditGroupPage { ViewModel = editor });
        await editor.LoadAsync(db.Group.Id, Token);
        editor.GroupName = "Updated";
        editor.IsGroupArchived = archiveAfterSave;
        if (!assigned)
            editor.AddGameCommand.Execute(Assert.Single(editor.GamesAvailableToAdd));

        Task save = editor.SaveCommand.ExecuteAsync(null);
        await write.WaitForPauseAsync(save);
        GroupListViewModel list = CreateList(db, db, navigation);
        try {
            await shell.NavigateToGroupsForGameAsync("ark-nova");
            GroupListPage page = Assert.IsType<GroupListPage>(shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
            page.ViewModel = list;
            await list.LoadAsync(Token);
            Assert.Equal(assigned && !archived, !list.IsEmpty);
        } finally {
            write.Release.SetResult();
        }
        await save;

        Assert.True(editor.IsSaveCompleted);
        Assert.False(editor.HasError);
        Assert.False(list.HasError);
        Assert.IsType<GroupListPage>(shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        Assert.Empty(list.AvailableGroups);
        if (archiveAfterSave) {
            Assert.Empty(list.Groups);
        } else {
            GroupListItemViewModel row = Assert.Single(list.Groups);
            Assert.Equal(db.Group.Id, row.Id);
            Assert.Equal("Updated", row.Name);
            Assert.False(row.HasLastStartedAt);
        }
    }

    [Fact(DisplayName = "A new group appears when creation finishes after the game has opened")]
    public async Task SwitchTabsDuringCreationAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), db);
        Shell.Current = shell;
        await shell.NavigateToMainSectionAsync(AppMainSection.Participants);
        ShellNavigationService navigation = new([], new(db));
        PausedContextFactory write = new(db);
        CreateGroupViewModel draft = new(new(db), new(write), new(db), new(db), new(db, new GameEnabledStoreFake()),
            navigation, NullLogger<CreateGroupViewModel>.Instance);
        shell.CurrentItem.CurrentItem.Navigation.NavigationStackPages.Add(new CreateGroupPage { ViewModel = draft });
        draft.SetGroupManagementOrigin();
        await draft.LoadAsync(Token);
        draft.GroupName = "New group";
        draft.AddExistingPlayerCommand.Execute(draft.AvailablePlayers.Single(player => player.Id == db.First.Id));
        Assert.Single(draft.Games).IsSelected = true;

        Task save = draft.SaveCommand.ExecuteAsync(null);
        await write.WaitForPauseAsync(save);
        GroupListViewModel list = CreateList(db, db, navigation);
        try {
            await shell.NavigateToGroupsForGameAsync("ark-nova");
            GroupListPage page = Assert.IsType<GroupListPage>(shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
            page.ViewModel = list;
            await list.LoadAsync(Token);
            Assert.Empty(list.Groups);
        } finally {
            write.Release.SetResult();
        }
        await save;

        Assert.True(draft.IsSaveCompleted);
        Assert.False(draft.HasError);
        Assert.IsType<GroupListPage>(shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        Assert.Equal("New group", Assert.Single(list.Groups).Name);
        Assert.Equal(db.Group.Id, Assert.Single(list.AvailableGroups).Id);
    }

    private static GroupListViewModel CreateList(SliceDatabase db, IDbContextFactory<BoardgameTrackerDbContext> groups, INavigationService navigation) {
        GroupListViewModel list = new(new(groups), new(db), new(db, new GameEnabledStoreFake()),
            NullLogger<GroupListViewModel>.Instance, navigation, []);
        list.SetGameContext("ark-nova");
        return list;
    }

    /// <summary>Pauses a selected asynchronous context creation so the test can change the page or request a refresh mid-query.</summary>
    /// <remarks>
    /// Race the entry signal against the operation itself. If the operation finishes without reaching
    /// the selected call, the assertion fails immediately instead of waiting for a signal that cannot arrive.
    /// Release lets the blocked call create its context against the state established by the test.
    /// </remarks>
    private sealed class PausedContextFactory(SliceDatabase db, int pauseAt = 1) : IDbContextFactory<BoardgameTrackerDbContext> {
        public int Calls { get; private set; }
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task WaitForPauseAsync(Task operation) {
            Task completed = await Task.WhenAny(_entered.Task, operation).WaitAsync(Token);
            Assert.Same(_entered.Task, completed);
        }

        public BoardgameTrackerDbContext CreateDbContext()
            => db.CreateDbContext();

        public async Task<BoardgameTrackerDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) {
            Calls++;
            if (Calls == pauseAt) {
                _entered.SetResult();
                await Release.Task.WaitAsync(cancellationToken);
            }

            return CreateDbContext();
        }
    }
}
