using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.App.Features.Groups.CreateGroup;
using BoardgameTracker.App.Features.Groups.ListGroups;
using BoardgameTracker.App.Features.Players.EditPlayer;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Settings.Navigation;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class PlayNavigationTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private sealed class SettingsHandler : IGameSettingsNavigation {
        public List<string> Opened { get; } = [];

        public bool CanHandle(string gameKey)
            => gameKey == "ark-nova";

        public Task OpenAsync(string gameKey) {
            Opened.Add(gameKey);
            return Task.CompletedTask;
        }
    }

    [Fact(DisplayName = "Group settings use the selected game, respect the picker and leave a hidden game on reload")]
    public async Task OpenGroupSettingsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameEnabledStoreFake store = new();
        EditorNavigationFake navigation = new();
        SettingsHandler settings = new();
        GroupListViewModel groups = new(new(db), new(db), new(db, store), NullLogger<GroupListViewModel>.Instance, navigation, [settings]);
        groups.SetGameContext("ark-nova");
        await groups.LoadAsync(Token);
        groups.ChooseExistingCommand.Execute(null);
        await groups.OpenSettingsCommand.ExecuteAsync(null);
        Assert.Empty(settings.Opened);
        groups.CloseSelectionCommand.Execute(null);
        await groups.OpenSettingsCommand.ExecuteAsync(null);
        Assert.Equal("ark-nova", Assert.Single(settings.Opened));
        Assert.True(groups.CanInteract);

        store.SetEnabled("ark-nova", false);
        await groups.LoadAsync(Token);
        Assert.Equal("..", Assert.Single(navigation.Calls).Route);
        Assert.False(groups.CanCreate);
        Assert.Empty(groups.AvailableGroups);
    }

    private sealed class Handler(string key) : IGameSessionNavigationHandler {
        public string GameKey => key;
        public bool CanHandle(string gameKey)
            => gameKey == key;

        public string DisplayName => "Localized " + key;
        public string BadgeText => "Badge";
        public List<(Guid Id, Guid? Session)> Opened { get; } = [];
        public Task OpenGameSessionAsync(Guid gameSessionId, bool fromPreparation = false)
            => Task.CompletedTask;

        public Task OpenGroupAsync(string gameKey, Guid groupId, OpenGameSession? openGameSession) {
            Opened.Add((groupId, openGameSession?.GameSessionId));
            return Task.CompletedTask;
        }
    }

    [Theory(DisplayName = "Play lists current games and retains the game list below groups")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task PlayListsCurrentGamesRetainsGameListBelowGroupsAsync(int scenario) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        var store = new MainSectionNavigationTests.SettingsStore();
        var shell = MainSectionNavigationTests.CreateShell(store, db);
        Assert.Equal(new[] { "GamesPage", "HistoryPage", "PlayerListPage", "AppSettingsPage" }, shell.CurrentItem.Items.Select(tab => tab.Route));
        await shell.NavigateToMainSectionAsync(AppMainSection.Play);
        Assert.Single(shell.CurrentItem.CurrentItem.Navigation.NavigationStack);
        if (scenario > 0)
            await db.AddSessionAsync(scoring: true);
        if (scenario > 1) {
            await using BoardgameTrackerDbContext seed = db.CreateDbContext();
            Group second = new("Another group", [db.First.Id]);
            seed.Groups.Add(second);
            Guid gameId = db.GameId;
            if (scenario == 3) {
                Game other = new("another-game", "another-game", "another-game", 1, 8);
                seed.Games.Add(other);
                gameId = other.Id;
            }
            seed.GameSessions.Add(new(gameId, second.Id, DateTimeOffset.UtcNow, [db.First.Id]));
            await seed.SaveChangesAsync(Token);
        }
        int callsBeforeTap = shell.Calls.Count;
        await shell.NavigateFromMainTabTapAsync(shell.CurrentItem.Items[0]);
        Assert.Equal(callsBeforeTap + 1, shell.Calls.Count);
        Assert.False(shell.Animations[^1]);
        bool expectGroups = scenario is 1 or 2;
        Assert.Equal(expectGroups ? 2 : 1, shell.CurrentItem.CurrentItem.Navigation.NavigationStack.Count);
        Assert.Equal(expectGroups ? "//GamesPage/GroupListPage" : "//GamesPage", shell.Calls[^1].Route);
        Assert.Null(store.Value.LastGameSessionId);
        if (expectGroups) {
            Assert.Equal("ark-nova", shell.Calls[^1].Parameters[NavigationParameters.GameKey]);
            await shell.GoToAsync("..");
            Assert.Single(shell.CurrentItem.CurrentItem.Navigation.NavigationStack);
            Assert.Equal("GamesPage", shell.CurrentItem.CurrentItem.Route);
        }
    }

    [Fact(DisplayName = "Preparation returns to the selected game's groups")]
    public async Task PreparationReturnsSelectedGameSGroupsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        var shell = MainSectionNavigationTests.CreateShell(new(), db);
        await shell.NavigateToGroupsForGameAsync("ark-nova");
        Page groupPage = shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1];
        await shell.GoToAsync("Preparation");
        shell.CaptureGameSessionCaller(useRoot: true);
        await shell.GoToAsync("Running");
        await shell.GoToAsync("Scoring");
        await shell.ReturnToGameSessionCallerAsync();
        Assert.Same(groupPage, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        Assert.Equal(2, shell.CurrentItem.CurrentItem.Navigation.NavigationStack.Count);
    }

    [Fact(DisplayName = "Active assignments sort open games before recent results")]
    public async Task ActiveAssignmentsSortOpenGamesBeforeRecentResultsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        Group noLink = new("Not assigned", [db.First.Id]);
        Group archived = new("Archived", [db.First.Id]);
        archived.IsArchived = true;
        Group recent = new("Recent completed", [db.First.Id]);
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            seed.Groups.AddRange(noLink, archived, recent);
            var game = await seed.Games.SingleAsync(game => game.Id == db.GameId, Token);
            seed.GroupGames.AddRange(GroupGame.Create(db.Group, game), GroupGame.Create(archived, game), GroupGame.Create(recent, game));
            GameSession completed = new(db.GameId, recent.Id, DateTimeOffset.UtcNow, [db.First.Id]);
            completed.BeginScoring(completed.StartedAt);
            completed.Complete(completed.StartedAt);
            seed.GameSessions.Add(completed);
            GameSession historical = new(db.GameId, noLink.Id, DateTimeOffset.UtcNow, [db.First.Id]);
            historical.BeginScoring(historical.StartedAt);
            historical.Complete(historical.StartedAt);
            seed.GameSessions.Add(historical);
            await seed.SaveChangesAsync(Token);
        }
        await db.AddSessionAsync();
        IReadOnlyList<GroupGameSessionOverview> groups = await new GroupsQuery(db).ListAssignedByGameAsync(db.GameId, Token);
        Assert.Equal(new[] { db.Group.Id, recent.Id }, groups.Select(group => group.Group.Id));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Equal(3, await verify.GameSessions.CountAsync(Token));
    }

    [Fact(DisplayName = "Opening preparation persists the assignment even on cancellation")]
    public async Task OpeningPreparationPersistsAssignmentEvenOnCancellationAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        Handler handler = new("ark-nova");
        GroupListViewModel vm = new(new(db), new(db), new(db, new GameEnabledStoreFake()), NullLogger<GroupListViewModel>.Instance, new ShellNavigationService([handler], new(db)), []);
        vm.SetGameContext(handler.GameKey);
        await vm.LoadAsync(Token);
        Assert.Empty(vm.Groups);
        Assert.True(vm.CanCreate);
        Assert.True(vm.CanChoose);
        vm.ChooseExistingCommand.Execute(null);
        await vm.SelectExistingAsync(Assert.Single(vm.AvailableGroups));
        Assert.False(vm.HasError);
        Assert.Equal((db.Group.Id, (Guid?)null), Assert.Single(handler.Opened));
        await vm.LoadAsync(Token); // Returning from an abandoned preparation does not undo the link.
        Assert.Equal(db.Group.Id, Assert.Single(vm.Groups).Id);
        Assert.False(vm.CanChoose);
    }

    public enum GroupSaveAction {
        Create,
        Reuse,
        Reactivate,
        CreateAdditional
    }

    [Theory(DisplayName = "Group save uses actual identity and explicit origin for every action")]
    [InlineData(GroupSaveAction.Create, false)]
    [InlineData(GroupSaveAction.Create, true)]
    [InlineData(GroupSaveAction.Reuse, false)]
    [InlineData(GroupSaveAction.Reuse, true)]
    [InlineData(GroupSaveAction.Reactivate, false)]
    [InlineData(GroupSaveAction.Reactivate, true)]
    [InlineData(GroupSaveAction.CreateAdditional, false)]
    [InlineData(GroupSaveAction.CreateAdditional, true)]
    public async Task GroupSaveUsesActualIdentityAndExplicitOriginForEveryActionAsync(GroupSaveAction action, bool playOrigin) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync(archived: action == GroupSaveAction.Reactivate);
        EditorNavigationFake navigation = new();
        CreateGroupViewModel vm = new(new(db), new(db), new(db), new(db), new(db, new GameEnabledStoreFake()), navigation, NullLogger<CreateGroupViewModel>.Instance);
        if (playOrigin)
            vm.SetCallingGame("ark-nova");
        else
            vm.SetGroupManagementOrigin();
        await vm.LoadAsync(Token);
        vm.GroupName = "New identity";
        vm.AddExistingPlayerCommand.Execute(vm.AvailablePlayers.Single(player => player.Id == db.First.Id));
        if (action != GroupSaveAction.Create)
            vm.AddExistingPlayerCommand.Execute(vm.AvailablePlayers.Single(player => player.Id == db.Second.Id));
        GroupSaveOutcome? saved = null;
        navigation.OnGroupCreationCompleted = outcome => {
            saved = outcome;
            return Task.CompletedTask;
        };
        await vm.SaveCommand.ExecuteAsync(null);
        if (action is GroupSaveAction.Reuse or GroupSaveAction.Reactivate)
            await vm.ReuseDuplicateCommand.ExecuteAsync(Assert.Single(vm.Duplicates));
        if (action == GroupSaveAction.CreateAdditional)
            await vm.CreateAdditionalGroupCommand.ExecuteAsync(null);
        Assert.False(vm.HasError);
        Assert.NotNull(saved);
        Assert.Equal(playOrigin ? "ark-nova" : null, saved.GameKey);
        Assert.Equal(action != GroupSaveAction.Create, saved.FromDuplicates);
        if (action is GroupSaveAction.Reuse or GroupSaveAction.Reactivate)
            Assert.Equal(db.Group.Id, saved.GroupId);
        else
            Assert.NotEqual(db.Group.Id, saved.GroupId);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Group group = await verify.Groups.SingleAsync(group => group.Id == saved.GroupId, Token);
        Assert.Equal(action is GroupSaveAction.Reuse or GroupSaveAction.Reactivate ? db.Group.Name : "New identity", group.Name);
        Assert.Equal(playOrigin ? 1 : 0, await verify.GroupGames.CountAsync(assignment => assignment.GroupId == saved.GroupId, Token));
    }

    [Fact(DisplayName = "Retrying group navigation preserves identity and skips the write")]
    public async Task RetryingGroupNavigationPreservesIdentitySkipsWriteAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        EditorNavigationFake navigation = new();
        CreateGroupViewModel vm = new(new(db), new(db), new(db), new(db), new(db, new GameEnabledStoreFake()), navigation, NullLogger<CreateGroupViewModel>.Instance);
        vm.SetCallingGame("ark-nova");
        await vm.LoadAsync(Token);
        vm.GroupName = "One save only";
        vm.NewPlayerName = "Guest";
        vm.AddNewPlayerCommand.Execute(null);
        Guid? id = null;
        int calls = 0;
        navigation.OnGroupCreationCompleted = outcome => {
            Assert.Equal(id ?? outcome.GroupId, outcome.GroupId);
            id = outcome.GroupId;
            calls++;
            throw new InvalidOperationException("Navigation unavailable");
        };
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.True(vm.HasError);
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.Equal(2, calls);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Equal(2, await verify.Groups.CountAsync(Token));
        Assert.Equal(3, await verify.Players.CountAsync(Token));
        Assert.Equal(id, (await verify.Groups.SingleAsync(group => group.Name == "One save only", Token)).Id);
    }

    [Fact(DisplayName = "Only startup creation uses fallback navigation")]
    public async Task OnlyStartupCreationUsesFallbackNavigationAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext clear = db.CreateDbContext()) {
            await clear.Groups.ExecuteDeleteAsync(Token);
            await clear.Players.ExecuteDeleteAsync(Token);
        }
        StartupNavigationQuery query = new(db);
        StartupNavigation startup = await query.ResolveAsync(AppNavigationSettings.Default with { LastMainSection = AppMainSection.History }, Token);
        Assert.Equal(AppMainSection.Participants, startup.Section);
        Assert.Null(startup.Resume);
        EditPlayerViewModel first = new(new(db), new(db), new(db), new EditorNavigationFake(), NullLogger<EditPlayerViewModel>.Instance);
        first.InitializeNew();
        Assert.False(await first.SaveAsync(Token));
        Assert.True(first.IsCreateMode);
        first.PlayerName = "First";
        Assert.True(await first.SaveAsync(Token));
        Assert.True(first.IsCreateMode);
        Assert.Equal(AppMainSection.Play, (await query.ResolveAsync(AppNavigationSettings.Default, Token)).Section);
        EditPlayerViewModel second = new(new(db), new(db), new(db), new EditorNavigationFake(), NullLogger<EditPlayerViewModel>.Instance);
        second.InitializeNew();
        second.PlayerName = "Second";
        Assert.True(await second.SaveAsync(Token));
        Assert.True(second.IsCreateMode);
        Assert.Equal(AppMainSection.History, (await query.ResolveAsync(AppNavigationSettings.Default with { LastMainSection = AppMainSection.History }, Token)).Section);
    }

    [Fact(DisplayName = "Startup resumes open games and falls back for missing or completed games")]
    public async Task StartupResumesOpenGamesFallsBackMissingOrCompletedGamesAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        AppNavigationSettings settings = AppNavigationSettings.Default with { LastGameSessionId = gameSession.Id, LastMainSection = AppMainSection.History };
        StartupNavigationQuery query = new(db);
        Assert.Equal(gameSession.Id, (await query.ResolveAsync(settings, Token)).Resume!.GameSessionId);
        await using (BoardgameTrackerDbContext change = db.CreateDbContext()) {
            GameSession persisted = await change.GameSessions.AsTracking().SingleAsync(Token);
            persisted.BeginScoring(persisted.StartedAt);
            persisted.Complete(persisted.StartedAt);
            await change.SaveChangesAsync(Token);
        }
        StartupNavigation completed = await query.ResolveAsync(settings, Token);
        Assert.Null(completed.Resume);
        Assert.Equal(AppMainSection.History, completed.Section);
        Assert.Null((await query.ResolveAsync(settings with { LastGameSessionId = Guid.NewGuid() }, Token)).Resume);
    }

    [Theory(DisplayName = "Current main sections resolve stored values")]
    [InlineData(1, AppMainSection.Play)]
    [InlineData(3, AppMainSection.History)]
    [InlineData(4, AppMainSection.Settings)]
    [InlineData(5, AppMainSection.Participants)]
    public void CurrentMainSectionsResolveStoredValues(int stored, AppMainSection expected)
        => Assert.Equal(expected, AppMainSections.FromStoredValue(stored));

    [Theory(DisplayName = "Invalid main sections fall back to play")]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(-1)]
    [InlineData(999)]
    public async Task InvalidMainSectionsFallBackToPlayAsync(int? stored) {
        Assert.Null(AppMainSections.FromStoredValue(stored));
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        StartupNavigationQuery query = new(db);
        AppNavigationSettings settings = AppNavigationSettings.Default with {
            LastMainSection = stored.HasValue ? (AppMainSection)stored.Value : null
        };
        Assert.Equal(AppMainSection.Play, (await query.ResolveAsync(settings, Token)).Section);
    }
}
