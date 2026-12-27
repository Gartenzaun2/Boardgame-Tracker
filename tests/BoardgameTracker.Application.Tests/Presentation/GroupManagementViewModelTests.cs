using BoardgameTracker.Application.Games;
using BoardgameTracker.App.Features.Groups;
using BoardgameTracker.App.Features.Groups.CreateGroup;
using BoardgameTracker.App.Features.Groups.EditGroup;
using BoardgameTracker.App.Features.Players.EditPlayer;
using BoardgameTracker.App.Features.Players.ListPlayers;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Settings.Navigation;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using BoardgameTracker.App.Resources.Localization;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class GroupManagementViewModelTests {
    [Theory(DisplayName = "Completed group forms lock inputs and show completion")]
    [InlineData("CreateGroupPage")]
    [InlineData("ArkNovaSpecialCardEditorPage")]
    public void CompletedGroupFormsLockInputsShowCompletion(string pageName) {
        var page = AppPageHeaderTests.ReadPage(pageName);
        Assert.Contains(page.Descendants(), element => element.Name.LocalName == "ScrollView"
            && (string?)element.Attribute("IsEnabled") == "{Binding CanEdit}");
        Assert.Contains(page.Descendants(), element => element.Name.LocalName == "Button"
            && (string?)element.Attribute("Text") == "{Binding SaveText}");
        Assert.Contains(page.Descendants(), element => element.Name.LocalName == "Label"
            && (string?)element.Attribute("IsVisible") == "{Binding IsSaveCompleted}"
            && (string?)element.Attribute("Text") == "{x:Static res:AppResources.EditorSavedHint}");
    }

    [Fact(DisplayName = "Navigation failures keep the saved group locked for retry")]
    public async Task NavigationFailuresKeepSavedGroupLockedRetryAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        EditorNavigationFake navigation = new();
        CreateGroupViewModel model = new(new(db), new(db), new(db), new(db), new(db, new GameEnabledStoreFake()), navigation, NullLogger<CreateGroupViewModel>.Instance);
        model.SetGroupManagementOrigin();
        await model.LoadAsync(Token);
        model.GroupName = "Gespeicherte Gruppe";
        model.AddExistingPlayerCommand.Execute(model.AvailablePlayers.Single(player => player.Id == db.First.Id));
        model.NewPlayerName = "Neuer Gast";
        model.NewPlayerIsGuest = true;
        model.AddNewPlayerCommand.Execute(null);
        model.Games[0].IsSelected = true;
        List<Guid> completedIds = [];
        navigation.OnGroupCreationCompleted = outcome => {
            completedIds.Add(outcome.GroupId);
            return Task.FromException(new InvalidOperationException("Navigation failed."));
        };
        await model.SaveCommand.ExecuteAsync(null);
        Assert.True(model.IsSaveCompleted);
        Assert.False(model.CanEdit);
        Assert.Equal(AppResources.Done, model.SaveText);
        Assert.StartsWith(AppResources.GroupNavigationFailed, model.ErrorMessage);
        model.RemovePlayerCommand.Execute(model.Players[0]);
        model.BeginNewPlayer();
        Assert.Equal(2, model.Players.Count);
        Assert.Equal(GroupCreationSubdialog.None, model.ActiveSubdialog);
        // Completion must no longer depend on draft validation, even if a stale binding changes it.
        model.GroupName = "";
        Assert.True(model.SaveCommand.CanExecute(null));
        await model.SaveCommand.ExecuteAsync(null);
        navigation.OnGroupCreationCompleted = outcome => {
            completedIds.Add(outcome.GroupId);
            return Task.CompletedTask;
        };
        await model.SaveCommand.ExecuteAsync(null);
        Assert.Equal(3, completedIds.Count);
        Assert.All(completedIds, id => Assert.Equal(completedIds[0], id));
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Equal(3, await verify.Players.CountAsync(Token));
        Assert.Equal(2, await verify.Groups.CountAsync(Token));
        Assert.Single(await verify.GroupGames.ToArrayAsync(Token));
        Assert.Equal("Gespeicherte Gruppe", (await verify.Groups.SingleAsync(group => group.Id == completedIds[0], Token)).Name);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private sealed class Settings : IAppNavigationSettingsStore {
        public AppNavigationSettings Value { get; set; } = AppNavigationSettings.Default;

        public AppNavigationSettings Get()
            => Value;

        public void Save(AppNavigationSettings settings)
            => Value = settings;
    }

    private static CreateGroupViewModel Draft(SliceDatabase db, bool management = true, EditorNavigationFake? navigation = null) {
        navigation ??= new();
        CreateGroupViewModel vm = new(new(db), new(db), new(db), new(db), new(db, new GameEnabledStoreFake()), navigation, NullLogger<CreateGroupViewModel>.Instance);
        if (management)
            vm.SetGroupManagementOrigin();
        else
            vm.SetCallingGame("ark-nova");
        return vm;
    }

    private static void AddExisting(CreateGroupViewModel vm, Guid id) {
        vm.AddExistingPlayerCommand.Execute(vm.AvailablePlayers.Single(player => player.Id == id));
    }

    [Theory(DisplayName = "Missing and unknown origins cannot save a management draft")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("missing")]
    public async Task RejectInvalidGroupOriginAsync(string? gameKey) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        EditorNavigationFake navigation = new();
        CreateGroupViewModel draft = new(new(db), new(db), new(db), new(db), new(db, new GameEnabledStoreFake()), navigation, NullLogger<CreateGroupViewModel>.Instance);
        if (gameKey != null)
            draft.SetCallingGame(gameKey);
        await draft.LoadAsync(Token);
        draft.GroupName = "Invalid";
        draft.NewPlayerName = "New";
        draft.AddNewPlayerCommand.Execute(null);
        await draft.SaveCommand.ExecuteAsync(null);
        Assert.False(draft.CanEdit);
        Assert.False(draft.SaveCommand.CanExecute(null));
        Assert.Equal(AppResources.GroupGameUnavailable, draft.ErrorMessage);
        Assert.Empty(navigation.GroupOutcomes);
    }

    [Fact(DisplayName = "Only the calling game is locked during group creation")]
    public async Task ChangeOptionalGameAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            seed.Games.Add(new("other", "Other", "O", 1, 4));
            await seed.SaveChangesAsync(Token);
        }
        CreateGroupViewModel draft = Draft(db, management: false);
        await draft.LoadAsync(Token);
        AddExisting(draft, db.First.Id);
        GroupGameSelection optional = Assert.Single(draft.AvailableGames);
        draft.AddGameCommand.Execute(optional);
        Assert.True(optional.IsSelected);
        Assert.True(optional.CanChange);
        draft.RemoveGameCommand.Execute(optional);
        Assert.False(optional.IsSelected);
        Assert.True(optional.CanChange);
        Assert.Equal(db.GameId, Assert.Single(draft.SelectedGames).Id);
    }

    [Fact(DisplayName = "Growing membership filters games and blocks invalid selections")]
    public async Task GrowingMembershipFiltersGamesBlocksInvalidSelectionsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        CreateGroupViewModel vm = Draft(db, management: false);
        await vm.LoadAsync(Token);
        vm.GroupName = "Large draft";
        for (int index = 1; index <= 5; index++) {
            vm.NewPlayerName = "Draft" + index;
            vm.AddNewPlayerCommand.Execute(null);
        }
        Assert.Empty(vm.AvailableGames);
        Assert.Single(vm.SelectedGames);
        Assert.True(vm.HasError);
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.Equal(BoardgameTracker.App.Resources.Localization.AppResources.GroupPlayerLimitExceeded, vm.ErrorMessage);
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext()) {
            Assert.Equal(2, await verify.Players.CountAsync(Token));
            Assert.Single(await verify.Groups.ToArrayAsync(Token));
        }
        GroupGameSelection required = Assert.Single(vm.SelectedGames);
        Assert.False(required.CanChange);
        Assert.Equal(AppResources.RequiredGroupGame, required.LockReason);
        vm.RemoveGameCommand.Execute(required);
        required.IsSelected = false;
        Assert.Same(required, Assert.Single(vm.SelectedGames));
        Assert.Empty(vm.AvailableGames);
        vm.RemovePlayerCommand.Execute(vm.Players.Last());
        Assert.False(vm.HasError);
        Assert.Same(required, Assert.Single(vm.SelectedGames));
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.False(vm.HasError);
        await using BoardgameTrackerDbContext saved = db.CreateDbContext();
        Assert.Single(await saved.GroupGames.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Hidden games stay assigned through editing and reactivation")]
    public async Task HiddenGamesStayAssignedThroughEditingReactivationAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, db.GameId, Token);
        GameEnabledStoreFake store = new();
        BoardgameTracker.Application.Games.SetGameEnabledUseCase setGameEnabledUseCase = new(db, store);
        await setGameEnabledUseCase.SetEnabledAsync("ark-nova", false, Token);
        EditorNavigationFake navigation = new();
        CreateGroupViewModel draft = new(new(db), new(db), new(db), new(db), new(db, store), navigation, NullLogger<CreateGroupViewModel>.Instance);
        draft.SetGroupManagementOrigin();
        await draft.LoadAsync(Token);
        Assert.Empty(draft.Games);
        EditGroupViewModel editor = new(new(db), new(db), new(db, store), new EditorNavigationFake(), NullLogger<EditGroupViewModel>.Instance);
        await editor.LoadAsync(db.Group.Id, Token);
        Assert.Empty(editor.SelectedEnabledGames);
        Assert.Empty(editor.GamesAvailableToAdd);
        Assert.True(Assert.Single(editor.GameSelections).IsSelected);
        editor.GroupName = "Changed while hidden";
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.False(editor.HasError);
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext())
            Assert.Equal(db.GameId, (await verify.GroupGames.SingleAsync(Token)).GameId);
        await setGameEnabledUseCase.SetEnabledAsync("ark-nova", true, Token);
        editor = new(new(db), new(db), new(db, store), new EditorNavigationFake(), NullLogger<EditGroupViewModel>.Instance);
        await editor.LoadAsync(db.Group.Id, Token);
        Assert.Equal(db.GameId, Assert.Single(editor.SelectedEnabledGames).Id);
    }

    [Theory(DisplayName = "Group creation accepts mixed players and optional games")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GroupCreationAcceptsMixedPlayersOptionalGamesAsync(bool withGames) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            seed.Games.Add(new Game("second-game", "second-game", "second-game", 1, 8));
            await seed.SaveChangesAsync(Token);
        }
        EditorNavigationFake navigation = new();
        CreateGroupViewModel vm = Draft(db, navigation: navigation);
        await vm.LoadAsync(Token);
        Assert.All(vm.Games, game => Assert.False(game.IsSelected));
        vm.GroupName = "Draft";
        AddExisting(vm, db.First.Id);
        vm.NewPlayerName = "Guest";
        vm.NewPlayerIsGuest = true;
        vm.AddNewPlayerCommand.Execute(null);
        if (withGames)
            foreach (GroupGameSelection game in vm.Games)
            game.IsSelected = true;
        int saved = 0;
        navigation.OnGroupCreationCompleted = duplicate => {
            Assert.False(duplicate.FromDuplicates);
            saved++;
            return Task.CompletedTask;
        };
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext()) {
            Assert.Equal(2, await verify.Players.CountAsync(Token));
            Assert.Single(await verify.Groups.ToArrayAsync(Token));
        }
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.False(vm.HasError);
        Assert.Equal(1, saved);
        await using BoardgameTrackerDbContext final = db.CreateDbContext();
        Group group = await final.Groups.Include(group => group.Players).SingleAsync(group => group.Name == "Draft", Token);
        Assert.Equal(2, group.Players.Count);
        Assert.Equal(3, await final.Players.CountAsync(Token));
        Assert.True((await final.Players.SingleAsync(player => player.Name == "Guest", Token)).IsGuest);
        Assert.Equal(withGames ? 2 : 0, await final.GroupGames.CountAsync(game => game.GroupId == group.Id, Token));
    }

    [Fact(DisplayName = "Cancelling preserves storage and the game context limits preselection")]
    public async Task CancellingPreservesStorageGameContextLimitsPreselectionAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        CreateGroupViewModel vm = Draft(db, management: false);
        await vm.LoadAsync(Token);
        Assert.True(Assert.Single(vm.Games).IsSelected);
        vm.GroupName = "Aborted";
        vm.NewPlayerName = "Unsaved";
        vm.AddNewPlayerCommand.Execute(null);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Equal(2, await verify.Players.CountAsync(Token));
        Assert.Single(await verify.Groups.ToArrayAsync(Token));
        Assert.Empty(await verify.GroupGames.ToArrayAsync(Token));
    }

    [Theory(DisplayName = "Returning from sorted duplicate matches preserves the draft")]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    public async Task ReturningFromSortedDuplicateMatchesPreservesDraftAsync(int count) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            for (int index = 1; index < count; index++) {
                Group duplicate = new("Duplicate " + index, [db.Second.Id, db.First.Id]);
                duplicate.IsArchived = true;
                seed.Groups.Add(duplicate);
            }
            await seed.SaveChangesAsync(Token);
        }
        EditorNavigationFake navigation = new();
        CreateGroupViewModel vm = Draft(db, navigation: navigation);
        await vm.LoadAsync(Token);
        vm.GroupName = "Kept draft";
        vm.NewPlayerName = "Still typing";
        AddExisting(vm, db.Second.Id);
        AddExisting(vm, db.First.Id);
        vm.Games[0].IsSelected = true;
        int opened = 0;
        navigation.OnGroupDuplicatesRequested = () => {
            opened++;
            return Task.CompletedTask;
        };
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.Equal(1, opened);
        Assert.Equal(count, vm.Duplicates.Count);
        Assert.All(vm.Duplicates.Where(row => row.IsArchived), row => Assert.Equal("Ben · Anna", row.Members));
        Assert.Equal("Anna · Ben", vm.Duplicates.Single(row => row.Id == db.Group.Id).Members);
        Assert.Equal(vm.Duplicates.OrderBy(row => row.Name, StringComparer.Ordinal).Select(row => row.Id), vm.Duplicates.Select(row => row.Id));
        await vm.ReturnToDraftCommand.ExecuteAsync(null);
        await vm.LoadAsync(Token);
        Assert.Equal("Kept draft", vm.GroupName);
        Assert.Equal("Still typing", vm.NewPlayerName);
        Assert.Equal(new[] { db.Second.Id, db.First.Id }, vm.Players.Select(player => player.PlayerId!.Value));
        Assert.True(vm.Games[0].IsSelected);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Equal(count, await verify.Groups.CountAsync(Token));
        Assert.Empty(await verify.GroupGames.ToArrayAsync(Token));
    }

    [Theory(DisplayName = "Reuse targets the tapped group and merges assignments")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReuseTargetsTappedGroupMergesAssignmentsAsync(bool archived) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        Group target = new("Target", [db.Second.Id, db.First.Id]);
        target.IsArchived = archived;
        Game other = new("second-game", "second-game", "second-game", 1, 8);
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            seed.AddRange(target, other);
            seed.GroupGames.Add(GroupGame.Create(target, other));
            seed.GroupGamePlayerColors.Add(new(target.Id, other.Id, db.Second.Id, PlayerColor.Blue));
            await seed.SaveChangesAsync(Token);
        }
        EditorNavigationFake navigation = new();
        CreateGroupViewModel vm = Draft(db, navigation: navigation);
        await vm.LoadAsync(Token);
        vm.GroupName = "Discarded name";
        AddExisting(vm, db.First.Id);
        AddExisting(vm, db.Second.Id);
        vm.Games.Single(game => game.Id == db.GameId).IsSelected = true;
        await vm.SaveCommand.ExecuteAsync(null);
        int saved = 0;
        navigation.OnGroupCreationCompleted = duplicate => {
            Assert.True(duplicate.FromDuplicates);
            saved++;
            return Task.CompletedTask;
        };
        await vm.ReuseDuplicateCommand.ExecuteAsync(vm.Duplicates.Single(row => row.Id == target.Id));
        Assert.False(vm.HasError);
        Assert.Equal(1, saved);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Group group = await verify.Groups.Include(group => group.Players).SingleAsync(group => group.Id == target.Id, Token);
        Assert.False(group.IsArchived);
        Assert.Equal("Target", group.Name);
        Assert.Equal(db.Second.Id, group.Players.Single(player => player.DefaultOrder == 1).PlayerId);
        Assert.Equal(2, await verify.GroupGames.CountAsync(game => game.GroupId == target.Id, Token));
        Assert.Equal(PlayerColor.Blue, (await verify.GroupGamePlayerColors.SingleAsync(color =>
            color.GroupId == target.Id && color.GameId == other.Id && color.PlayerId == db.Second.Id, Token)).DefaultColor);
        Assert.Equal(2, await verify.Groups.CountAsync(Token));
        Assert.Equal(2, await verify.Players.CountAsync(Token));
    }

    [Fact(DisplayName = "Duplicate actions allow a new group and keep alternatives after failure")]
    public async Task DuplicateActionsAllowNewGroupKeepAlternativesAfterFailureAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        EditorNavigationFake navigation = new();
        CreateGroupViewModel vm = Draft(db, navigation: navigation);
        await vm.LoadAsync(Token);
        vm.GroupName = "Additional";
        AddExisting(vm, db.First.Id);
        AddExisting(vm, db.Second.Id);
        await vm.SaveCommand.ExecuteAsync(null);
        await vm.CreateAdditionalGroupCommand.ExecuteAsync(null);
        Assert.False(vm.HasError);
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext())
            Assert.Equal(2, await verify.Groups.CountAsync(Token));
        vm = Draft(db);
        await vm.LoadAsync(Token);
        AddExisting(vm, db.First.Id);
        AddExisting(vm, db.Second.Id);
        vm.GroupName = "Another draft";
        await vm.SaveCommand.ExecuteAsync(null);
        DuplicateGroupRow target = vm.Duplicates.Single(row => row.Name == "Additional");
        await using (BoardgameTrackerDbContext change = db.CreateDbContext())
            await change.Groups.Where(group => group.Id == target.Id).ExecuteDeleteAsync(Token);
        await vm.ReuseDuplicateCommand.ExecuteAsync(target);
        Assert.True(vm.HasError);
        Assert.Equal(2, vm.Duplicates.Count);
        await using BoardgameTrackerDbContext final = db.CreateDbContext();
        Assert.Equal(db.Group.Id, (await final.Groups.SingleAsync(Token)).Id);
    }

    [Theory(DisplayName = "Group editing shows open game locks and rechecks them on save")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GroupEditingShowsOpenGameLocksRechecksThemOnSaveAsync(bool scoring) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, db.GameId, Token);
        await db.AddSessionAsync(scoring);
        EditGroupViewModel vm = new(new(db), new(db), new(db, new GameEnabledStoreFake()), new EditorNavigationFake(), NullLogger<EditGroupViewModel>.Instance);
        await vm.LoadAsync(db.Group.Id, Token);
        Assert.False(vm.CanArchiveGroup);
        Assert.True(Assert.IsType<bool>(new BoardgameTracker.App.Presentation.Converters.BoolNegationConverter()
            .Convert(vm.CanArchiveGroup, typeof(bool), null, System.Globalization.CultureInfo.InvariantCulture)));
        vm.RemoveGameCommand.Execute(Assert.Single(vm.SelectedEnabledGames));
        Assert.Single(vm.SelectedEnabledGames);
        GroupGameSelection game = Assert.Single(vm.GameSelections);
        Assert.False(game.CanChange);
        Assert.NotEmpty(game.LockReason);
        game.IsSelected = false;
        Assert.True(game.IsSelected);
        vm.GroupName = "Must not persist";
        vm.IsGroupArchived = true;
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.True(vm.HasError);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Equal(db.Group.Name, (await verify.Groups.SingleAsync(Token)).Name);
    }

    [Fact(DisplayName = "Group selection and order changes commit together")]
    public async Task GroupSelectionOrderChangesCommitTogetherAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, db.GameId, Token);
        EditGroupViewModel vm = new(new(db), new(db), new(db, new GameEnabledStoreFake()), new EditorNavigationFake(), NullLogger<EditGroupViewModel>.Instance);
        await vm.LoadAsync(db.Group.Id, Token);
        vm.GroupName = "Edited";
        vm.RemoveGameCommand.Execute(vm.GameSelections[0]);
        vm.MovePlayerDownCommand.Execute(vm.Players[0]);
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.False(vm.HasError);
        await using BoardgameTrackerDbContext verify = db.CreateDbContext();
        Assert.Empty(await verify.GroupGames.ToArrayAsync(Token));
        Assert.Equal("Edited", (await verify.Groups.SingleAsync(Token)).Name);
        Assert.Equal(db.Second.Id, (await verify.GroupPlayers.SingleAsync(player => player.DefaultOrder == 1, Token)).PlayerId);
    }

    [Fact(DisplayName = "Editor rejects foreign game and player instances")]
    public async Task EditorRejectsForeignGameAndPlayerInstancesAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await new AddGroupGameUseCase(db).AddGroupGameAsync(db.Group.Id, db.GameId, Token);
        EditGroupViewModel editor = new(new(db), new(db), new(db, new GameEnabledStoreFake()), new EditorNavigationFake(), NullLogger<EditGroupViewModel>.Instance);
        await editor.LoadAsync(db.Group.Id, Token);
        GroupGameSelection ownedGame = Assert.Single(editor.GameSelections);
        GroupGameSelection foreignSelected = new(ownedGame.Id, ownedGame.Name, true);
        GroupGameSelection foreignAvailable = new(ownedGame.Id, ownedGame.Name, false);
        GroupMemberDraft firstPlayer = editor.Players[0];
        GroupMemberDraft foreignPlayer = new(firstPlayer.PlayerId, firstPlayer.Name, firstPlayer.IsGuest);

        editor.ChooseGameCommand.Execute(null);
        editor.AddGameCommand.Execute(foreignAvailable);
        editor.RemoveGameCommand.Execute(foreignSelected);
        editor.MovePlayerDownCommand.Execute(foreignPlayer);

        Assert.False(foreignAvailable.IsSelected);
        Assert.True(foreignSelected.IsSelected);
        Assert.True(ownedGame.IsSelected);
        Assert.Equal(EditGroupSubdialog.SelectGame, editor.ActiveSubdialog);
        Assert.Same(firstPlayer, editor.Players[0]);
        Assert.Equal(new[] { 1, 2 }, editor.Players.Select(player => player.Position));
    }

    [Fact(DisplayName = "Only current management rows can open player and group editors")]
    public async Task RejectForeignManagementRowsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        EditorNavigationFake navigation = new();
        PlayerListViewModel list = new(new(db), new(db), navigation, NullLogger<PlayerListViewModel>.Instance);
        await list.LoadAsync(Token);
        PlayerListRow player = list.Players.Single(row => row.Player.Id == db.First.Id);
        GroupManagementRow group = Assert.Single(list.Groups);

        await list.EditPlayerCommand.ExecuteAsync(null);
        await list.EditPlayerCommand.ExecuteAsync(player with { });
        await list.EditGroupCommand.ExecuteAsync(group with { });
        await list.EditGroupCommand.ExecuteAsync(null);
        Assert.Empty(navigation.Calls);

        await list.EditPlayerCommand.ExecuteAsync(player);
        list.SelectGroupsCommand.Execute(null);
        await list.EditGroupCommand.ExecuteAsync(group);
        Assert.Equal(new[] { "edit-player:" + db.First.Id, "edit-group:" + db.Group.Id }, navigation.Calls.Select(call => call.Route));
    }

    [Fact(DisplayName = "Management blocks competing navigation and allows retry after failure")]
    public async Task RetryOpeningPlayerEditorAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        EditorNavigationFake navigation = new() { NavigationGate = gate.Task, FailNavigation = true };
        PlayerListViewModel list = new(new(db), new(db), navigation, NullLogger<PlayerListViewModel>.Instance);
        await list.LoadAsync(Token);
        List<bool> availability = [];
        list.CreateGroupCommand.CanExecuteChanged += (_, _) => availability.Add(list.CreateGroupCommand.CanExecute(null));

        Task opening = list.CreatePlayerCommand.ExecuteAsync(null);
        await navigation.NavigationStarted.Task.WaitAsync(Token);
        Assert.True(list.IsBusy);
        Assert.False(list.CreateGroupCommand.CanExecute(null));
        await list.CreateGroupCommand.ExecuteAsync(null);
        Assert.Single(navigation.Calls);
        gate.SetResult();
        await opening;

        Assert.False(list.IsBusy);
        Assert.Equal(AppResources.PlayerNavigationFailed, list.ErrorMessage);
        Assert.Contains(false, availability);
        Assert.True(availability.Last());
        navigation.FailNavigation = false;
        await list.CreatePlayerCommand.ExecuteAsync(null);
        Assert.Null(list.ErrorMessage);
        Assert.Equal(new[] { "create-player", "create-player" }, navigation.Calls.Select(call => call.Route));
    }

    [Fact(DisplayName = "Player creation and management switching do not write before save")]
    public async Task PlayerCreationAndManagementSwitchingDoNotWriteBeforeSaveAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        EditPlayerViewModel editor = new(new(db), new(db), new(db), new EditorNavigationFake(), NullLogger<EditPlayerViewModel>.Instance);
        editor.InitializeNew();
        editor.PlayerName = "Guest";
        editor.IsPlayerGuest = true;
        PlayerListViewModel list = new(new(db), new(db), new EditorNavigationFake(), NullLogger<PlayerListViewModel>.Instance);
        await list.LoadAsync(Token);
        list.SelectGroups();
        Assert.True(list.ShowGroups);
        Assert.Single(list.Groups);
        list.SelectPlayers();
        Assert.False(list.ShowGroups);
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext())
            Assert.Equal(2, await verify.Players.CountAsync(Token));
        Assert.True(await editor.SaveAsync(Token));
        await using BoardgameTrackerDbContext final = db.CreateDbContext();
        Assert.True((await final.Players.SingleAsync(player => player.Name == "Guest", Token)).IsGuest);
        Assert.Null(typeof(PlayerListViewModel).GetMethod("OpenLastGameSessionAsync"));
        Assert.Null(typeof(GroupManagementRow).GetProperty("LastStartedAt"));
    }

    [Fact(DisplayName = "Overlay cancellation preserves the form without persisting players")]
    public async Task OverlayCancellationPreservesFormWithoutPersistingPlayersAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        var vm = Draft(db);
        await vm.LoadAsync(Token);
        vm.GroupName = "Kept group";
        AddExisting(vm, db.First.Id);
        vm.BeginNewPlayer();
        vm.NewPlayerName = "Discarded";
        vm.NewPlayerIsGuest = true;
        vm.CloseSubdialog();
        Assert.Equal(GroupCreationSubdialog.None, vm.ActiveSubdialog);
        Assert.Single(vm.Players);
        Assert.Equal("Kept group", vm.GroupName);
        vm.BeginNewPlayer();
        Assert.Empty(vm.NewPlayerName);
        Assert.False(vm.NewPlayerIsGuest);
        vm.NewPlayerName = "Draft guest";
        vm.AddNewPlayerCommand.Execute(null);
        Assert.Equal(GroupCreationSubdialog.None, vm.ActiveSubdialog);
        Assert.Equal(new[] { 1, 2 }, vm.Players.Select(player => player.Position));
        Assert.False(vm.Players[0].CanMoveUp);
        Assert.False(vm.Players[1].CanMoveDown);
        vm.MovePlayerUpCommand.Execute(vm.Players[1]);
        Assert.Equal("Draft guest", vm.Players[0].Name);
        Assert.Equal(new[] { 1, 2 }, vm.Players.Select(player => player.Position));
        vm.RemovePlayerCommand.Execute(vm.Players[1]);
        Assert.Single(vm.Players);
        Assert.Contains(vm.AvailablePlayers, player => player.Id == db.First.Id);
        Assert.Empty(vm.SelectedGames);
        var game = Assert.Single(vm.AvailableGames);
        vm.AddGameCommand.Execute(game);
        Assert.Same(game, Assert.Single(vm.SelectedGames));
        Assert.False(vm.HasAvailableGames);
        vm.RemoveGameCommand.Execute(game);
        Assert.Empty(vm.SelectedGames);
        Assert.True(vm.HasAvailableGames);
        await using var verify = db.CreateDbContext();
        Assert.Equal(2, await verify.Players.CountAsync(Token));
        Assert.Single(await verify.Groups.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Standalone player add another resets only after successful save")]
    public async Task StandalonePlayerAddAnotherResetsOnlyAfterSuccessfulSaveAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        EditPlayerViewModel vm = new(new(db), new(db), new(db), new EditorNavigationFake(), NullLogger<EditPlayerViewModel>.Instance);
        vm.InitializeNew();
        vm.PlayerName = "First new";
        vm.IsPlayerGuest = true;
        Assert.True(await vm.SaveAndAddAnotherAsync(Token));
        Assert.Empty(vm.PlayerName);
        Assert.False(vm.IsPlayerGuest);
        Assert.False(vm.IsSaveCompleted);
        Assert.True(vm.CanEdit);
        vm.PlayerName = "Second new";
        Assert.True(await vm.SaveAndAddAnotherAsync(Token));
        await using (var failing = db.CreateDbContext())
            await failing.Database.ExecuteSqlRawAsync("CREATE TRIGGER reject_player BEFORE INSERT ON Players BEGIN SELECT RAISE(ABORT, 'test player failure'); END", Token);
        vm.PlayerName = "Kept input";
        vm.IsPlayerGuest = true;
        Assert.False(await vm.SaveAndAddAnotherAsync(Token));
        Assert.Equal("Kept input", vm.PlayerName);
        Assert.True(vm.IsPlayerGuest);
        Assert.True(vm.HasError);
        await using (var restore = db.CreateDbContext())
            await restore.Database.ExecuteSqlRawAsync("DROP TRIGGER reject_player", Token);
        Assert.True(await vm.SaveAsync(Token));
        Assert.True(await vm.SaveAsync(Token)); // A navigation retry must not create another player.
        await using var verify = db.CreateDbContext();
        Assert.Equal(5, await verify.Players.CountAsync(Token));
        Assert.True((await verify.Players.SingleAsync(player => player.Name == "First new", Token)).IsGuest);
        Assert.False((await verify.Players.SingleAsync(player => player.Name == "Second new", Token)).IsGuest);
    }

    [Theory(DisplayName = "The group form shows selections first and respects membership rules")]
    [InlineData("Create")]
    [InlineData("Edit")]
    public void TheGroupFormShowsSelectionsFirstRespectsMembershipRules(string kind) {
        var assembly = typeof(GroupManagementViewModelTests).Assembly;
        using StreamReader reader = new(assembly.GetManifestResourceStream("GeneralGroupFeature." + kind + "GroupPage.xaml")!);
        var document = System.Xml.Linq.XDocument.Parse(reader.ReadToEnd());
        var elements = document.Descendants().ToArray();
        int members = Array.FindIndex(elements, element => (string?)element.Attribute("BindableLayout.ItemsSource") == "{Binding Players}");
        int games = Array.FindIndex(elements, element => (string?)element.Attribute("BindableLayout.ItemsSource") == (kind == "Edit" ? "{Binding SelectedEnabledGames}" : "{Binding SelectedGames}"));
        int addGame = Array.FindIndex(elements, element => ((string?)element.Attribute("Clicked") == "OnChooseGameClicked" || (string?)element.Attribute("Command") == "{Binding ChooseGameCommand}"));
        Assert.True(members >= 0 && games > members && addGame > games);
        Assert.DoesNotContain(elements, element => element.Name.LocalName == "CheckBox");
        Assert.Contains(elements, element => (string?)element.Attribute("IsEnabled") == "{Binding CanMoveUp}");
        Assert.Contains(elements, element => (string?)element.Attribute("IsEnabled") == "{Binding CanMoveDown}");
        if (kind == "Create") {
            int addPlayer = Array.FindIndex(elements, element => (string?)element.Attribute("Command") == "{Binding ChooseExistingPlayerCommand}");
            Assert.True(addPlayer > members && addPlayer < games);
            var entry = Assert.Single(elements, element => (string?)element.Attribute("Text") == "{Binding NewPlayerName}");
            Assert.Contains(entry.Ancestors(), element => (string?)element.Attribute("IsVisible") == "{Binding ActiveSubdialog, Converter={StaticResource EnumEquals}, ConverterParameter={x:Static local:GroupCreationSubdialog.CreatePlayer}}");
        } else {
            Assert.DoesNotContain(elements, element => ((string?)element.Attribute("Command"))?.Contains("RemovePlayerCommand", StringComparison.Ordinal) == true);
            Assert.DoesNotContain(elements, element => (string?)element.Attribute("Clicked") == "OnChooseExistingPlayerClicked");
            Assert.Contains(elements, element => (string?)element.Attribute("IsEnabled") == "{Binding CanArchiveGroup}");
        }
    }

    [Fact(DisplayName = "Player creation actions are separate from existing player save")]
    public void PlayerCreationActionsAreSeparateFromExistingPlayerSave() {
        using StreamReader reader = new(typeof(GroupManagementViewModelTests).Assembly.GetManifestResourceStream("UxContract.EditPlayerPage.xaml")!);
        var document = System.Xml.Linq.XDocument.Parse(reader.ReadToEnd());
        var add = Assert.Single(document.Descendants(), element => (string?)element.Attribute("Command") == "{Binding SaveAndAddAnotherCommand}");
        Assert.Contains(add.Ancestors(), element => (string?)element.Attribute("IsVisible") == "{Binding IsCreateMode}");
        var editorSave = Assert.Single(document.Descendants(), element => (string?)element.Attribute("IsVisible") == "{Binding IsCreateMode, Converter={StaticResource NegateBool}}" && element.Name.LocalName == "Button");
        Assert.Equal("{Binding SaveText}", (string?)editorSave.Attribute("Text"));
    }
}
