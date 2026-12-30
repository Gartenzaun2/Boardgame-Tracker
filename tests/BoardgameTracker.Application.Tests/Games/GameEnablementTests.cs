using BoardgameTracker.App.Features.Games;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.App;
using BoardgameTracker.App.Features.Games.ListGames;
using BoardgameTracker.App.Features.Settings;
using BoardgameTracker.App.Features.Settings.MyGames;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games;
using BoardgameTracker.Application.History;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Settings;
using BoardgameTracker.Application.Settings.Navigation;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Games;

public sealed class GameEnablementTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "Enabling a game removes its stored opt-out")]
    public void EnablingGameRemovesStoredOptOut() {
        TestPreferences preferences = new();
        preferences.Set("Games.Disabled.ark-nova", true);
        preferences.Set("Games.Disabled.manual:existing", true);
        MauiGameEnabledStore store = new(preferences);
        Assert.False(store.IsEnabled("ark-nova"));
        Assert.False(store.IsEnabled("manual:existing"));
        Assert.True(store.IsEnabled("new-game"));

        store.SetEnabled("ark-nova", true);

        Assert.False(preferences.Get("Games.Disabled.ark-nova", false));
        Assert.True(preferences.Get("Games.Disabled.manual:existing", false));
        Assert.Single(preferences.Values);
    }

    [Theory(DisplayName = "Effective game availability preserves stored opt-outs")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EffectiveGameAvailabilityPreservesStoredOptOutsAsync(bool scoring) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        MauiGameEnabledStore store = new(new TestPreferences());
        store.SetEnabled("ark-nova", false);
        GamesQuery query = new(db, store);
        GameEnablement hidden = await query.GetByKeyAsync("ark-nova", Token);
        Assert.Equal(db.GameId, hidden.Game.Id);
        Assert.Equal(BoardgameTracker.Core.Games.ArkNova.ArkNovaGame.Name, hidden.Game.Name);
        Assert.False(hidden.IsEnabled);
        Assert.False(hidden.HasOpenGameSessions);
        Assert.Equal(hidden, Assert.Single(await query.ListAsync(Token)));
        Assert.Empty(await query.ListEnabledAsync(Token));

        await db.AddSessionAsync(scoring);

        GameEnablement enabled = Assert.Single(await query.ListEnabledAsync(Token));
        Assert.True(enabled.IsEnabled);
        Assert.True(enabled.HasOpenGameSessions);
        Assert.Equal(hidden.Game.Id, enabled.Game.Id);
        Assert.Equal(hidden.Game.BadgeText, enabled.Game.BadgeText);
        Assert.Equal(hidden.Game.MinPlayers, enabled.Game.MinPlayers);
        Assert.Equal(hidden.Game.MaxPlayers, enabled.Game.MaxPlayers);
        Assert.Equal(enabled, await query.GetByKeyAsync("ark-nova", Token));
        Assert.False(store.IsEnabled("ark-nova"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => query.GetByKeyAsync("missing", Token));
    }

    private sealed class Handler(string key, string name) : IGameSessionNavigationHandler {
        public string GameKey => key;
        public bool CanHandle(string gameKey)
            => gameKey == key;

        public string DisplayName => name;
        public string BadgeText => name;
        public Task OpenGameSessionAsync(Guid gameSessionId, bool fromPreparation = false)
            => Task.CompletedTask;

        public Task OpenGroupAsync(string gameKey, Guid groupId, OpenGameSession? openGameSession)
            => Task.CompletedTask;
    }

    [Fact(DisplayName = "Game opt-outs persist independently across store instances")]
    public void GameOptOutsPersistIndependentlyAcrossStoreInstances() {
        TestPreferences preferences = new();
        preferences.Set("UnrelatedSetting", "kept");
        MauiGameEnabledStore first = new(preferences);
        Assert.True(first.IsEnabled("first"));
        Assert.True(first.IsEnabled("second"));
        first.SetEnabled("first", false);
        MauiGameEnabledStore reopened = new(preferences);
        Assert.False(reopened.IsEnabled("first"));
        Assert.True(reopened.IsEnabled("second"));
        reopened.SetEnabled("second", false);
        reopened.SetEnabled("first", true);
        Assert.True(first.IsEnabled("first"));
        Assert.False(first.IsEnabled("second"));
        Assert.True(first.IsEnabled("later-registered"));
        Assert.Equal("kept", preferences.Get("UnrelatedSetting", ""));
        reopened.SetEnabled("second", true);
        Assert.Single(preferences.Values); // Reactivation removes opt-outs rather than saving an enabled list.
    }

    [Fact(DisplayName = "Games start enabled by default")]
    public async Task GamesStartEnabledByDefaultAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        TestPreferences preferences = new();
        MauiGameEnabledStore store = new(preferences);
        SetGameEnabledUseCase useCase = new(db, store);
        Assert.True(Assert.Single(await new GamesQuery(db, store).ListAsync(Token)).IsEnabled);
        await useCase.SetEnabledAsync("ark-nova", false, Token);
        Game other = new("new-game", "new-game", "new-game", 1, 8);
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            seed.Games.Add(other);
            await seed.SaveChangesAsync(Token);
        }
        IReadOnlyList<GameEnablement> states = await new GamesQuery(db, new MauiGameEnabledStore(preferences)).ListAsync(Token);
        Assert.False(states.Single(game => game.Game.Key == "ark-nova").IsEnabled);
        Assert.True(states.Single(game => game.Game.Key == other.Key).IsEnabled);
        await useCase.SetEnabledAsync("ark-nova", true, Token);
        Assert.All(await new GamesQuery(db, store).ListAsync(Token), game => Assert.True(game.IsEnabled));
    }

    [Theory(DisplayName = "Only open games block deactivation")]
    [InlineData(GameSessionStatus.Running)]
    [InlineData(GameSessionStatus.Scoring)]
    [InlineData(GameSessionStatus.Completed)]
    public async Task OnlyOpenGamesBlockDeactivationAsync(GameSessionStatus status) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await AddSessionAsync(db, status);
        TestPreferences preferences = new();
        MauiGameEnabledStore store = new(preferences);
        SetGameEnabledUseCase useCase = new(db, store);
        if (status == GameSessionStatus.Completed) {
            Assert.False((await useCase.SetEnabledAsync("ark-nova", false, Token)).IsEnabled);
            Assert.False(store.IsEnabled("ark-nova"));
        } else {
            await Assert.ThrowsAsync<GameEnablementBlockedException>(() => useCase.SetEnabledAsync("ark-nova", false, Token));
            Assert.True(store.IsEnabled("ark-nova"));
            Assert.Empty(preferences.Values);
        }
    }

    [Theory(DisplayName = "Stale switches revert when a game is already open")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StaleSwitchesRevertWhenGameIsAlreadyOpenAsync(bool scoring) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        TestPreferences preferences = new();
        MauiGameEnabledStore store = new(preferences);
        MyGamesViewModel vm = CreateViewModel(db, store);
        await vm.LoadAsync(Token);
        GameSettingsRow row = Assert.Single(vm.Games);
        Assert.Equal(BoardgameTracker.Core.Games.ArkNova.ArkNovaGame.Name, row.Name);
        Assert.True(row.IsEnabled);
        Assert.True(row.CanToggle);
        await db.AddSessionAsync(scoring);
        await vm.SetEnabledAsync(row, false, Token);
        Assert.True(vm.HasError);
        Assert.True(row.IsEnabled);
        Assert.True(row.IsLocked);
        Assert.False(row.CanToggle);
        Assert.True(store.IsEnabled("ark-nova"));
        Assert.Empty(preferences.Values);
    }

    [Theory(DisplayName = "Preference failure preserves the displayed and stored state")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PreferenceFailurePreservesDisplayedStoredStateAsync(bool initiallyDisabled) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        TestPreferences preferences = new();
        MauiGameEnabledStore store = new(preferences);
        if (initiallyDisabled)
            store.SetEnabled("ark-nova", false);
        MyGamesViewModel vm = CreateViewModel(db, store);
        await vm.LoadAsync(Token);
        GameSettingsRow row = Assert.Single(vm.Games);
        preferences.FailWrites = true;
        await vm.SetEnabledAsync(row, initiallyDisabled, Token);
        Assert.True(vm.HasError);
        Assert.Equal(!initiallyDisabled, row.IsEnabled);
        Assert.Equal(!initiallyDisabled, store.IsEnabled("ark-nova"));
        Assert.False(vm.IsBusy);
    }

    [Fact(DisplayName = "Reactivated games return to their sorted position")]
    public async Task ReactivatedGamesReturnTheirSortedPositionAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        await AddSessionAsync(db, GameSessionStatus.Completed);
        Game other = new("second-game", "second-game", "second-game", 1, 8);
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            seed.Games.Add(other);
            await seed.SaveChangesAsync(Token);
        }
        TestPreferences preferences = new();
        MauiGameEnabledStore store = new(preferences);
        GamesQuery query = new(db, store);
        string[] expectedKeys = ["ark-nova", "second-game"];
        IReadOnlyList<GameSelectionOverview> games = await query.ListEnabledForSelectionAsync(Token);
        Assert.Equal(expectedKeys, games.Select(game => game.Game.Key));
        Assert.Null(games[1].LastStartedAt);
        SetGameEnabledUseCase useCase = new(db, store);
        await useCase.SetEnabledAsync("ark-nova", false, Token);
        Assert.Equal(other.Key, Assert.Single(await query.ListEnabledForSelectionAsync(Token)).Game.Key);
        GamesViewModel vm = new(query, [new Handler("ark-nova", "Game one"), new Handler(other.Key, "Game two")], NullLogger<GamesViewModel>.Instance);
        await vm.LoadAsync(Token);
        Assert.Equal(other.Key, Assert.Single(vm.Games).Key);
        await useCase.SetEnabledAsync("ark-nova", true, Token);
        Assert.Equal(expectedKeys, (await query.ListEnabledForSelectionAsync(Token)).Select(game => game.Game.Key));
        await vm.LoadAsync(Token);
        Assert.Equal(expectedKeys, vm.Games.Select(game => game.Key));
    }

    [Fact(DisplayName = "Deactivation preserves history, assignments, players and defaults")]
    public async Task DeactivationPreservesHistoryAssignmentsPlayersDefaultsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await AddSessionAsync(db, GameSessionStatus.Completed);
        await using (BoardgameTrackerDbContext seed = db.CreateDbContext()) {
            var game = await seed.Games.SingleAsync(game => game.Id == db.GameId, Token);
            seed.GroupGames.Add(GroupGame.Create(db.Group, game));
            seed.GroupGamePlayerDefaults.Add(new(db.Group.Id, db.GameId, db.First.Id, PlayerColor.Blue));
            await seed.SaveChangesAsync(Token);
        }
        CompletedGameSessionsQuery history = new(db);
        HistoryGameSession before = Assert.Single(await history.ListAsync(cancellationToken: Token));
        MauiGameEnabledStore store = new(new TestPreferences());
        SetGameEnabledUseCase useCase = new(db, store);
        await useCase.SetEnabledAsync("ark-nova", false, Token);
        HistoryGameSession after = Assert.Single(await history.ListAsync(cancellationToken: Token));
        Assert.Equal(before.GameSessionId, after.GameSessionId);
        Assert.Equal(before.Players, after.Players);
        Assert.Equal(before.Timing.StartedAt, after.Timing.StartedAt);
        await using (BoardgameTrackerDbContext verify = db.CreateDbContext()) {
            Assert.Equal(2, await verify.Players.CountAsync(Token));
            Assert.Equal(db.Group.Id, (await verify.Groups.SingleAsync(Token)).Id);
            Assert.Equal(db.GameId, (await verify.Games.SingleAsync(Token)).Id);
            Assert.Equal(db.Group.Id, (await verify.GroupGames.SingleAsync(Token)).GroupId);
            Assert.Equal(PlayerColor.Blue, (await verify.GroupGamePlayerDefaults.SingleAsync(Token)).Color);
            Assert.Equal(1, (await verify.GroupPlayers.SingleAsync(groupPlayer => groupPlayer.PlayerId == db.First.Id, Token)).DefaultOrder);
            GameSession persisted = await verify.GameSessions.Include(candidate => candidate.Players).SingleAsync(Token);
            Assert.Equal(gameSession.Id, persisted.Id);
            Assert.Equal(GameSessionStatus.Completed, persisted.Status);
            Assert.Equal(gameSession.ModifiedAt, persisted.ModifiedAt);
            Assert.Equal(2, persisted.Players.Count);
        }
        await useCase.SetEnabledAsync("ark-nova", true, Token);
        Assert.Equal(db.GameId, Assert.Single(await new GamesQuery(db, store).ListEnabledForSelectionAsync(Token)).Game.Id);
        Assert.Equal(db.Group.Id, Assert.Single(await new BoardgameTracker.Application.Groups.GroupsQuery(db).ListAssignedByGameAsync(db.GameId, Token)).Group.Id);
    }

    [Fact(DisplayName = "Startup skips disabled games but keeps open games reachable")]
    public async Task StartupSkipsDisabledGamesButKeepsOpenGamesReachableAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        MauiGameEnabledStore store = new(new TestPreferences());
        await new SetGameEnabledUseCase(db, store).SetEnabledAsync("ark-nova", false, Token);
        var settings = new Presentation.MainSectionNavigationTests.SettingsStore();
        AppShell shell = new(new(), new(), new(), new(), settings, new(db, store));
        shell.EnableNavigationMemory();
        await shell.NavigateToMainSectionAsync(AppMainSection.Play);
        Assert.Single(shell.CurrentItem.CurrentItem.Navigation.NavigationStack);
        Assert.Empty(await new GamesQuery(db, store).ListEnabledForSelectionAsync(Token));
        // A session started from a preparation already on the stack must never disappear.
        GameSession gameSession = await db.AddSessionAsync(scoring: true);
        await shell.NavigateFromMainTabTapAsync(shell.CurrentItem.Items[0]);
        Assert.Equal("//GamesPage/GroupListPage", shell.Calls[^1].Route);
        Assert.True(Assert.Single(await new GamesQuery(db, store).ListEnabledForSelectionAsync(Token)).HasOpenGameSessions);
        Assert.Equal(gameSession.Id, (await new GameSessionsQuery(db).GetOpenAsync(gameSession.Id, Token))!.GameSessionId);
        GameEnablement state = Assert.Single(await new GamesQuery(db, store).ListAsync(Token));
        Assert.True(state.IsEnabled);
        Assert.True(state.HasOpenGameSessions);
    }

    [Fact(DisplayName = "Game activation can change without repeating registration")]
    public async Task GameActivationCanChangeWithoutRepeatingRegistrationAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        TestPreferences preferences = new();
        MauiGameEnabledStore store = new(preferences);
        MyGamesViewModel vm = CreateViewModel(db, store);
        await vm.LoadAsync(Token);
        GameSettingsRow row = Assert.Single(vm.Games);
        await vm.SetEnabledAsync(row, false, Token);
        Assert.False(vm.HasError);
        Assert.False(row.IsEnabled);
        MyGamesViewModel reopened = CreateViewModel(db, new MauiGameEnabledStore(preferences));
        await reopened.LoadAsync(Token);
        Assert.False(Assert.Single(reopened.Games).IsEnabled);
        await reopened.SetEnabledAsync(reopened.Games[0], true, Token);
        Assert.True(reopened.Games[0].IsEnabled);
        Assert.Empty(preferences.Values);
    }

    private static MyGamesViewModel CreateViewModel(SliceDatabase db, IGameEnabledStore store)
        => new(new(db, store), new(db, store), [], new Presentation.EditorNavigationFake(), NullLogger<MyGamesViewModel>.Instance);

    private static async Task<GameSession> AddSessionAsync(SliceDatabase db, GameSessionStatus status) {
        GameSession gameSession = await db.AddSessionAsync(scoring: status != GameSessionStatus.Running);
        if (status == GameSessionStatus.Completed) {
            await using BoardgameTrackerDbContext context = db.CreateDbContext();
            GameSession tracked = await context.GameSessions.AsTracking().Include(candidate => candidate.Players).SingleAsync(Token);
            foreach (GameSessionPlayer sessionPlayer in tracked.Players)
                sessionPlayer.Placement = 1;
            tracked.Complete(tracked.EndedAt!.Value);
            await context.SaveChangesAsync(Token);
            gameSession = tracked;
        }
        return gameSession;
    }
}
