using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.History;

using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.GameSessions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Presentation;

public sealed class TieResolutionTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "Ark Nova entry retains the context actually reached")]
    [InlineData(NavigationFailurePoint.Before, false)]
    [InlineData(NavigationFailurePoint.Before, true)]
    [InlineData(NavigationFailurePoint.After, false)]
    [InlineData(NavigationFailurePoint.After, true)]
    public async Task ArkNovaEntryRetainsContextActuallyReachedAsync(NavigationFailurePoint point, bool fromGroup) {
        await using TieDatabase database = await TieDatabase.CreateAsync(running: true);
        var store = new MainSectionNavigationTests.SettingsStore();
        var shell = MainSectionNavigationTests.CreateShell(store, database);
        Shell.Current = shell;
        await shell.NavigateToMainSectionAsync(BoardgameTracker.Application.Settings.Navigation.AppMainSection.History);
        Page history = shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1];
        shell.CaptureGameSessionCaller();
        shell.RememberGameSession(Guid.NewGuid(), "previous-game");
        await shell.GoToAsync("PreviousSession");
        Page previousSession = shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1];
        var before = store.Value;
        var handler = new BoardgameTracker.App.Games.ArkNova.Navigation.ArkNovaGameSessionNavigationHandler(database.Scoring);
        Func<Task> open = fromGroup
            ? () => handler.OpenGroupAsync(ArkNovaGame.Key, database.Session.GroupId, new(database.Session.Id, ArkNovaGame.Key, GameSessionStatus.Running, database.Session.ModifiedAt))
            : () => handler.OpenGameSessionAsync(database.Session.Id);
        shell.FailNextNavigation = point;
        await Assert.ThrowsAsync<InvalidOperationException>(open);
        if (point == NavigationFailurePoint.Before) {
            Assert.Equal(before, store.Value);
            Assert.Same(previousSession, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
            await shell.ReturnToGameSessionCallerAsync();
            Assert.Same(history, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
            await open();
            Assert.Equal(database.Session.Id, store.Value.LastGameSessionId);
            await shell.ReturnToGameSessionCallerAsync();
            Assert.Same(history, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        } else {
            Assert.Equal(database.Session.Id, store.Value.LastGameSessionId);
            Assert.Equal(ArkNovaGame.Key, store.Value.SelectedGameKey);
            await shell.ReturnToGameSessionCallerAsync();
            Assert.Same(previousSession, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        }
    }

    [Theory(DisplayName = "Ark Nova startup retry resumes the same open game")]
    [InlineData(NavigationFailurePoint.Before)]
    [InlineData(NavigationFailurePoint.AfterRoot)]
    [InlineData(NavigationFailurePoint.AfterGroups)]
    [InlineData(NavigationFailurePoint.After)]
    public async Task ArkNovaStartupRetryResumesSameOpenGameAsync(NavigationFailurePoint point) {
        await using TieDatabase database = await TieDatabase.CreateAsync(running: true);
        var store = new MainSectionNavigationTests.SettingsStore();
        store.Value = store.Value with { LastGameSessionId = database.Session.Id,
            LastMainSection = BoardgameTracker.Application.Settings.Navigation.AppMainSection.History };
        // Startup has not enabled navigation memory yet.
        BoardgameTracker.App.AppShell shell = new(new(), new(), new(), new(), store, new(database, new GameEnabledStoreFake()));
        Shell.Current = shell;
        var startup = new BoardgameTracker.Application.Settings.Navigation.StartupNavigationQuery(database);
        var handler = new BoardgameTracker.App.Games.ArkNova.Navigation.ArkNovaGameSessionNavigationHandler(database.Scoring);
        var first = await startup.ResolveAsync(store.Value, Token);
        shell.FailNextNavigation = point;
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.ResumeAsync(shell, first.Resume!));
        Assert.Equal(database.Session.Id, store.Value.LastGameSessionId);
        var retry = await startup.ResolveAsync(store.Value, Token);
        Assert.Equal(database.Session.Id, retry.Resume!.GameSessionId);
        await handler.ResumeAsync(shell, retry.Resume);
        Assert.Equal(database.Session.Id, store.Value.LastGameSessionId);
        Assert.Equal(BoardgameTracker.Application.Settings.Navigation.AppMainSection.History, store.Value.LastMainSection);
        Assert.All(shell.Calls, call => Assert.Equal(database.Session.Id,
            call.Parameters[BoardgameTracker.App.Navigation.NavigationParameters.GameSessionId]));
        await shell.ReturnToGameSessionCallerAsync();
        Assert.IsType<BoardgameTracker.App.Features.Groups.ListGroups.GroupListPage>(shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        Assert.Null(store.Value.LastGameSessionId);
    }

    [Theory(DisplayName = "Session uses status route and preserves caller")]
    [InlineData(GameSessionStatus.Running, "ArkNovaRunningPage", false, BoardgameTracker.Application.Settings.Navigation.AppMainSection.Settings)]
    [InlineData(GameSessionStatus.Scoring, "ArkNovaScoringPage", false, BoardgameTracker.Application.Settings.Navigation.AppMainSection.Settings)]
    [InlineData(GameSessionStatus.Completed, "ArkNovaResultPage", false, BoardgameTracker.Application.Settings.Navigation.AppMainSection.Settings)]
    [InlineData(GameSessionStatus.Completed, "ArkNovaResultPage", true, BoardgameTracker.Application.Settings.Navigation.AppMainSection.History)]
    public async Task SessionUsesStatusRouteAndPreservesCallerAsync(GameSessionStatus status, string route, bool fromHistory,
        BoardgameTracker.Application.Settings.Navigation.AppMainSection expectedSection) {
        await using TieDatabase database = await TieDatabase.CreateAsync(running: status == GameSessionStatus.Running);
        if (status == GameSessionStatus.Completed) {
            var completion = database.CreateViewModel();
            await completion.LoadAsync(database.Session.Id, Token);
            await completion.CompleteAsync(Token);
        }
        MainSectionNavigationTests.SettingsStore store = new();
        var shell = MainSectionNavigationTests.CreateShell(store, database);
        Shell.Current = shell;
        await shell.NavigateToMainSectionAsync(fromHistory
            ? BoardgameTracker.Application.Settings.Navigation.AppMainSection.History
            : BoardgameTracker.Application.Settings.Navigation.AppMainSection.Settings);
        if (!fromHistory)
            await shell.GoToAsync("PlayerListPage");
        Page caller = shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1];
        int callsBeforeOpen = shell.Calls.Count;
        var handler = new BoardgameTracker.App.Games.ArkNova.Navigation.ArkNovaGameSessionNavigationHandler(database.Scoring);

        await handler.OpenGameSessionAsync(database.Session.Id);

        Assert.Equal(route, shell.Calls[^1].Route);
        Assert.Equal(expectedSection, store.Value.LastMainSection);
        Assert.Equal(database.Session.Id, shell.Calls[^1].Parameters[BoardgameTracker.App.Navigation.NavigationParameters.GameSessionId]);
        Assert.Equal(status == GameSessionStatus.Completed,
            shell.Calls[^1].Parameters[BoardgameTracker.App.Navigation.NavigationParameters.ResultIsHistorical]);
        Assert.Equal(status == GameSessionStatus.Completed ? null : (Guid?)database.Session.Id, store.Value.LastGameSessionId);
        Assert.Equal(!fromHistory ? 3 : 2,
            shell.CurrentItem.CurrentItem.Navigation.NavigationStack.Count);
        Assert.Equal(callsBeforeOpen + 1, shell.Calls.Count);
        await shell.GoToAsync("InternalSessionTransition");
        await shell.ReturnToGameSessionCallerAsync();
        Assert.Same(caller, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        Assert.Equal(expectedSection, store.Value.LastMainSection);
    }

    [Fact(DisplayName = "Unknown session status is rejected instead of opening scoring")]
    public async Task UnknownSessionStatusIsRejectedInsteadOfOpeningScoringAsync() {
        var handler = new BoardgameTracker.App.Games.ArkNova.Navigation.ArkNovaGameSessionNavigationHandler(null!);
        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.OpenGroupAsync("ark-nova", Guid.NewGuid(), new(Guid.NewGuid(), "ark-nova", (GameSessionStatus)999, DateTimeOffset.UtcNow)));
    }

    [Fact(DisplayName = "Moving a tied player preserves empty targets and player colors on reload")]
    public async Task MovingTiedPlayerPreservesEmptyTargetsPlayerColorsOnReloadAsync() {
        await using TieDatabase database = await TieDatabase.CreateAsync();
        ArkNovaTieResolutionViewModel viewModel = database.CreateViewModel();
        await viewModel.LoadAsync(database.Session.Id, Token);
        Assert.Equal([1, 2, 3, 4], viewModel.PlacementGroups.Select(group => group.Placement));
        Assert.Equal(2, viewModel.PlacementGroups[1].Players.Count);
        Assert.Empty(viewModel.PlacementGroups[2].Players);

        viewModel.SelectPlacement(database.Players[1].Id, 3);
        Assert.Equal(database.Players[2].Id, Assert.Single(viewModel.PlacementGroups[1].Players).PlayerId);
        PlacementPlayerViewModel moved = Assert.Single(viewModel.PlacementGroups[2].Players);
        Assert.Equal(database.Players[1].Id, moved.PlayerId);
        Assert.Equal(PlayerColor.Yellow, moved.Color);
        Assert.Equal([2, 3], moved.PlacementOptions.Select(option => option.Placement));
        viewModel.SelectPlacement(database.Players[2].Id, 3);
        Assert.Empty(viewModel.PlacementGroups[1].Players);
        Assert.Equal(2, viewModel.PlacementGroups[2].Players.Count);
        Assert.True(viewModel.CanFinish);
        await viewModel.CompleteAsync(Token);

        ArkNovaTieResolutionViewModel reopened = database.CreateViewModel();
        await reopened.LoadAsync(database.Session.Id, Token);
        Assert.Empty(reopened.PlacementGroups[1].Players);
        Assert.Equal(2, reopened.PlacementGroups[2].Players.Count);
        Assert.Equal([PlayerColor.Yellow, PlayerColor.Red], reopened.PlacementGroups[2].Players.OrderBy(player => player.Name).Select(player => player.Color!.Value));
        Assert.All(reopened.PlacementGroups[2].Players, player => Assert.True(player.HasColor));
        Assert.Empty(Assert.Single(reopened.PlacementGroups[0].Players).PlacementOptions);
        Assert.Empty(Assert.Single(reopened.PlacementGroups[3].Players).PlacementOptions);
    }

    [Fact(DisplayName = "Player without color leaves neutral theme style in effect")]
    public void PlayerWithoutColorLeavesNeutralThemeStyleInEffect() {
        PlacementPlayerViewModel player = new(Guid.NewGuid(), "Player", 100, 1, [], null);
        Assert.False(player.HasColor);
        Assert.Null(player.ColorStyle);
    }

    [Fact(DisplayName = "Shared ranks can be restored and saved to history")]
    public async Task SharedRanksCanBeRestoredSavedHistoryAsync() {
        await using TieDatabase database = await TieDatabase.CreateAsync();
        ArkNovaTieResolutionViewModel viewModel = database.CreateViewModel();
        await viewModel.LoadAsync(database.Session.Id, Token);
        Assert.Equal(new int?[] { 1, 2, 2, 4 }, viewModel.Players.Select(player => player.Placement));
        Assert.True(viewModel.CanFinish);
        Assert.Null(viewModel.ValidationMessage);

        viewModel.SelectPlacement(database.Players[1].Id, 3);
        Assert.True(viewModel.CanFinish);
        viewModel.SelectPlacement(database.Players[2].Id, 3);
        Assert.True(viewModel.CanFinish);
        Assert.Null(viewModel.ValidationMessage);
        viewModel.SelectPlacement(database.Players[1].Id, 2);
        viewModel.SelectPlacement(database.Players[2].Id, 2);
        Assert.True(viewModel.CanFinish);
        Assert.Null(viewModel.ValidationMessage);

        await viewModel.CompleteAsync(Token);
        ArkNovaGameSessionResultData saved = (await database.Scoring.GetResultAsync(database.Session.Id, Token))!;
        Assert.Equal(new int?[] { 1, 2, 2, 4 }, saved.GameSession.Players.OrderBy(sessionPlayer => sessionPlayer.Order).Select(sessionPlayer => sessionPlayer.Placement));
        IReadOnlyList<HistoryGameSession> history = await new CompletedGameSessionsQuery(database).ListAsync(cancellationToken: Token);
        Assert.Equal(new int?[] { 1, 2, 2, 4 }, Assert.Single(history).Players.Select(player => player.Placement));
    }

    [Fact(DisplayName = "Separate tie blocks retain independent choices on reload")]
    public async Task SeparateTieBlocksRetainIndependentChoicesOnReloadAsync() {
        await using TieDatabase database = await TieDatabase.CreateAsync([100, 100, 80, 80]);
        ArkNovaTieResolutionViewModel viewModel = database.CreateViewModel();
        await viewModel.LoadAsync(database.Session.Id, Token);
        Assert.All(viewModel.Players.Take(2), player => Assert.Equal([1, 2], player.PlacementOptions.Select(option => option.Placement)));
        Assert.All(viewModel.Players.Skip(2), player => Assert.Equal([3, 4], player.PlacementOptions.Select(option => option.Placement)));

        viewModel.SelectPlacement(database.Players[0].Id, 2);
        Assert.Equal(new int?[] { 2, 1, 3, 3 }, viewModel.Players.Select(player => player.Placement));
        Assert.Equal(2, viewModel.PlacementGroups[2].Players.Count);
        viewModel.SelectPlacement(database.Players[2].Id, 4);
        viewModel.SelectPlacement(database.Players[0].Id, 4); // Foreign block is rejected.
        await viewModel.LoadAsync(database.Session.Id, Token);
        Assert.Equal(new int?[] { 2, 1, 4, 3 }, viewModel.Players.Select(player => player.Placement));
        Assert.Equal(database.Players[1].Id, Assert.Single(viewModel.PlacementGroups[0].Players).PlayerId);
        Assert.Equal(database.Players[3].Id, Assert.Single(viewModel.PlacementGroups[2].Players).PlayerId);

        await viewModel.CompleteAsync(Token);
        ArkNovaGameSessionResultData reopened = (await database.Scoring.GetResultAsync(database.Session.Id, Token))!;
        Assert.Equal(new int?[] { 2, 1, 4, 3 }, reopened.GameSession.Players.OrderBy(sessionPlayer => sessionPlayer.Order).Select(sessionPlayer => sessionPlayer.Placement));
        IReadOnlyList<HistoryGameSession> history = await new CompletedGameSessionsQuery(database).ListAsync(cancellationToken: Token);
        Assert.Equal(new[] { database.Players[1].Id, database.Players[0].Id, database.Players[3].Id, database.Players[2].Id },
            Assert.Single(history).Players.Select(player => player.PlayerId));
    }

    [Fact(DisplayName = "Pending completion blocks parallel saves")]
    public async Task PendingCompletionBlocksParallelSavesAsync() {
        await using TieDatabase database = await TieDatabase.CreateAsync();
        SaveProbe data = new() { BlockFirstSave = true };
        database.SaveInterceptor = data;
        ArkNovaTieResolutionViewModel viewModel = new(new(database, TimeProvider.System), database.Scoring, database.Correction);
        await viewModel.LoadAsync(database.Session.Id, Token);
        Task completion = viewModel.CompleteAsync(Token);
        await data.FirstSaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
        try {
            Assert.True(viewModel.IsBusy);
            Assert.False(viewModel.CanFinish);
            await viewModel.CompleteAsync(Token);
            Assert.Equal(1, data.SaveCount);
        } finally {
            data.ReleaseFirstSave.TrySetResult();
        }
        await completion;
        Assert.False(viewModel.IsBusy);
        Assert.False(viewModel.CanFinish);
    }

    [Theory(DisplayName = "Direct rank selection affects only tied players and survives reload")]
    [InlineData(1)]
    [InlineData(2)]
    public async Task DirectRankSelectionAffectsOnlyTiedPlayersSurvivesReloadAsync(int playerIndex) {
        await using TieDatabase database = await TieDatabase.CreateAsync();
        ArkNovaTieResolutionViewModel viewModel = database.CreateViewModel();
        await viewModel.LoadAsync(database.Session.Id, Token);
        Assert.True(viewModel.CanFinish);
        Assert.Empty(viewModel.Players.Single(player => player.PlayerId == database.Players[0].Id).PlacementOptions);
        Assert.Empty(viewModel.Players.Single(player => player.PlayerId == database.Players[3].Id).PlacementOptions);
        foreach (PlacementPlayerViewModel player in viewModel.Players.Skip(1).Take(2)) {
            Assert.Equal([2, 3], player.PlacementOptions.Select(option => option.Placement));
            Assert.Equal(2, player.Placement);
            Assert.Equal(2, Assert.Single(player.PlacementOptions, option => option.IsSelected).Placement);
        }

        int?[] expected = playerIndex == 1 ? [1, 3, 2, 4] : [1, 2, 3, 4];
        viewModel.SelectPlacement(database.Players[playerIndex].Id, 3);
        Assert.True(viewModel.CanFinish);
        viewModel.SelectPlacement(database.Players[2].Id, 1);
        viewModel.SelectPlacement(database.Players[2].Id, 4);
        viewModel.SelectPlacement(database.Players[0].Id, 2);
        Assert.Equal(expected, viewModel.Players.Select(player => player.Placement));

        await viewModel.CompleteAsync(Token);
        await viewModel.CompleteAsync(Token); // Repeated completion cannot write again.
        Assert.False(viewModel.CanFinish);
        ArkNovaGameSessionResultData saved = (await database.Scoring.GetResultAsync(database.Session.Id, Token))!;
        Assert.Equal(GameSessionStatus.Completed, saved.GameSession.Status);
        Assert.Equal(expected, saved.GameSession.Players.OrderBy(sessionPlayer => sessionPlayer.Order).Select(sessionPlayer => sessionPlayer.Placement));
        Assert.Equal(new int?[] { 100, 90, 90, 80 }, saved.Players.OrderBy(arkNovaSessionPlayer => arkNovaSessionPlayer.SessionPlayer.Order).Select(arkNovaSessionPlayer => arkNovaSessionPlayer.Attractiveness));
        IReadOnlyList<HistoryGameSession> history = await new CompletedGameSessionsQuery(database).ListAsync(cancellationToken: Token);
        Assert.Equal(database.Players[3 - playerIndex].Id, Assert.Single(history).Players[1].PlayerId);
    }

    [Fact(DisplayName = "Historical tie correction preserves unrelated placements")]
    public async Task HistoricalTieCorrectionPreservesUnrelatedPlacementsAsync() {
        await using TieDatabase database = await TieDatabase.CreateAsync();
        ArkNovaTieResolutionViewModel initial = database.CreateViewModel();
        await initial.LoadAsync(database.Session.Id, Token);
        await initial.CompleteAsync(Token);

        ArkNovaHistoryCorrectionDraft draft = new((await database.Scoring.GetResultAsync(database.Session.Id, Token))!);
        draft.SetScore(database.Players[0].Id, 90, 7, null);
        ArkNovaTieResolutionViewModel correction = database.CreateViewModel();
        correction.Draft = draft;
        await correction.LoadAsync(database.Session.Id, Token);
        correction.SelectPlacement(database.Players[2].Id, 2);
        correction.SelectPlacement(database.Players[1].Id, 3);
        Assert.True(correction.CanFinish);
        await correction.CompleteAsync(Token);

        ArkNovaHistoryCorrectionDraft reopened = new((await database.Scoring.GetResultAsync(database.Session.Id, Token))!);
        Assert.True(draft.Saved);
        Assert.Equal(GameSessionStatus.Completed, reopened.Data.GameSession.Status);
        Assert.Equal(new int?[] { 1, 2, 3, 4 }, reopened.PlayersByPlacement().Select(arkNovaSessionPlayer => arkNovaSessionPlayer.SessionPlayer.Placement));
        Assert.Equal(database.Players[2].Id, reopened.PlayersByPlacement().ElementAt(1).PlayerId);
        Assert.Equal(database.Players[3].Id, reopened.PlayersByPlacement().ElementAt(3).PlayerId);
    }

    [Theory(DisplayName = "Resume opens one final destination with groups as caller")]
    [InlineData(GameSessionStatus.Running, "ArkNovaRunningPage")]
    [InlineData(GameSessionStatus.Scoring, "ArkNovaScoringPage")]
    public async Task ResumeOpensOneFinalDestinationWithGroupsAsCallerAsync(GameSessionStatus status, string route) {
        await using TieDatabase database = await TieDatabase.CreateAsync(running: status == GameSessionStatus.Running);
        var shell = MainSectionNavigationTests.CreateShell(new(), database);
        Shell.Current = shell;
        var handler = new BoardgameTracker.App.Games.ArkNova.Navigation.ArkNovaGameSessionNavigationHandler(database.Scoring);
        await handler.ResumeAsync(shell, new(database.Session.Id, "ark-nova", status, DateTimeOffset.UtcNow));
        Assert.Equal("//GamesPage/GroupListPage/" + route, Assert.Single(shell.Calls).Route);
        Assert.False(Assert.Single(shell.Animations));
        Assert.Equal(3, shell.CurrentItem.CurrentItem.Navigation.NavigationStack.Count);
        await shell.ReturnToGameSessionCallerAsync();
        Assert.IsType<BoardgameTracker.App.Features.Groups.ListGroups.GroupListPage>(shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        await shell.GoToAsync("..");
        Assert.Single(shell.CurrentItem.CurrentItem.Navigation.NavigationStack);
    }

    [Fact(DisplayName = "Ark Nova results show the saved administration and play bars after scoring")]
    public async Task ShowAdministrationAndPlayAsync() {
        await using TieDatabase database = await TieDatabase.CreateAsync(scores: [80, 90, 100, 110], preparationMinutes: 10);
        var completion = database.CreateViewModel();
        await completion.LoadAsync(database.Session.Id, Token);
        await completion.CompleteAsync(Token);
        var result = new BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Result.ArkNovaResultViewModel(database.Scoring, new ResultSettings());
        await result.LoadAsync(database.Session.Id, Token);

        SessionTimeBreakdown breakdown = Assert.IsType<SessionTimeBreakdown>(result.TimeBreakdown);
        Assert.Equal("Dauer: 1 Stunde 10 Minuten", breakdown.Heading);
        Assert.Equal(SessionTimeBreakdownLayout.FullWidthBars, breakdown.Layout);
        Assert.Collection(breakdown.Sections,
            section => Assert.Equal(("Verwaltungszeit", TimeSpan.FromMinutes(10)), (section.Label, section.Duration)),
            section => Assert.Equal(("Spielzeit", TimeSpan.FromHours(1)), (section.Label, section.Duration)));
    }

    [Fact(DisplayName = "Results show historical start order independently of rank")]
    public async Task ResultsShowHistoricalStartOrderIndependentlyRankAsync() {
        await using TieDatabase database = await TieDatabase.CreateAsync(scores: [80, 90, 100, 110]);
        var completion = database.CreateViewModel();
        await completion.LoadAsync(database.Session.Id, Token);
        await completion.CompleteAsync(Token);
        var result = new BoardgameTracker.App.Games.ArkNova.Features.GameSessions.Result.ArkNovaResultViewModel(database.Scoring, new ResultSettings());
        await result.LoadAsync(database.Session.Id, Token);
        Assert.Equal("Start: Anna → Bernd → Clara → Dirk", result.Order.StartingOrderText);
        Assert.Equal(new[] { "Anna", "Bernd", "Clara", "Dirk" }, result.Order.StartingOrderPlayers.Select(player => player.Name));
        Assert.Equal(new[] { false, true, true, true }, result.Order.StartingOrderPlayers.Select(player => player.HasPrevious));
        Assert.Equal(new[] { "Start:", "", "", "" }, result.Order.StartingOrderPlayers.Select(player => player.LeadingText));
        Assert.Equal(new[] { "Dirk", "Clara", "Bernd", "Anna" }, result.Players.Select(player => player.Name));
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            await db.GroupPlayers.ExecuteUpdateAsync(setters => setters.SetProperty(groupPlayer => groupPlayer.DefaultOrder, groupPlayer => groupPlayer.DefaultOrder + 100), Token);
            for (int index = 0; index < database.Players.Length; index++) {
                Guid id = database.Players[index].Id;
                int order = database.Players.Length - index;
                await db.GroupPlayers.Where(groupPlayer => groupPlayer.PlayerId == id).ExecuteUpdateAsync(setters => setters.SetProperty(groupPlayer => groupPlayer.DefaultOrder, order), Token);
            }
        }
        await result.LoadAsync(database.Session.Id, Token);
        Assert.Equal("Start: Anna → Bernd → Clara → Dirk", result.Order.StartingOrderText);
        Assert.Equal(new[] { 1, 2, 3, 4 }, result.Players.Select(player => player.Placement));
        Assert.Equal(new[] { "Anna", "Bernd", "Clara", "Dirk" }, result.Order.StartingOrderPlayers.Select(player => player.Name));
    }

    private sealed class ResultSettings : BoardgameTracker.Application.Games.ArkNova.Settings.IArkNovaSettingsStore {
        public BoardgameTracker.Application.Games.ArkNova.Settings.ArkNovaSettings Get()
            => BoardgameTracker.Application.Games.ArkNova.Settings.ArkNovaSettings.Default;

        public void Save(BoardgameTracker.Application.Games.ArkNova.Settings.ArkNovaSettings settings) { }
    }

    private sealed class TieDatabase : IDbContextFactory<BoardgameTrackerDbContext>, IAsyncDisposable {
        public SaveProbe SaveInterceptor { get; set; } = new();

        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        public Player[] Players { get; } = [new("Anna"), new("Bernd"), new("Clara"), new("Dirk")];
        public GameSession Session { get; private set; } = null!;

        public ArkNovaSessionQuery Scoring => new(this, TestGameContent.Create());
        public ArkNovaHistoryCorrectionUseCase Correction => new(this, TimeProvider.System);
        public ArkNovaTieResolutionViewModel CreateViewModel()
            => new(new(this, TimeProvider.System), Scoring, Correction);

        public BoardgameTrackerDbContext CreateDbContext()
            => new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>().UseTestSqlite(_connection).AddInterceptors(SaveInterceptor).Options);

        public static async Task<TieDatabase> CreateAsync(int[]? scores = null, bool running = false, int preparationMinutes = 0) {
            TieDatabase database = new();
            await database._connection.OpenAsync(Token);
            await new DatabaseInitializer(database, [new ArkNovaReferenceDataSeeder()]).InitializeAsync(Token);
            await using BoardgameTrackerDbContext context = database.CreateDbContext();
            Guid gameId = await context.Games.Select(game => game.Id).SingleAsync(Token);
            Group group = new("Group", database.Players.Select(player => player.Id).ToArray());
            DateTimeOffset start = DateTimeOffset.UtcNow.AddHours(-2);
            PreparationTiming? preparation = preparationMinutes > 0 ? new(start.AddMinutes(-preparationMinutes)) : null;
            database.Session = new(gameId, group.Id, start, database.Players.Select(player => player.Id).ToArray(), preparation: preparation);
            if (!running)
                database.Session.BeginScoring(start.AddHours(1));
            context.AddRange(database.Players);
            context.AddRange(group, database.Session);
            scores ??= [100, 90, 90, 80];
            for (int index = 0; index < database.Players.Length; index++) {
                ArkNovaGameSessionPlayer arkNovaSessionPlayer = new(database.Session.Id, database.Players[index].Id, index * 2 + 1);
                database.Session.Players.Single(sessionPlayer => sessionPlayer.PlayerId == database.Players[index].Id).CaptureColor((PlayerColor)(index + 1));
                arkNovaSessionPlayer.SetScoreValues(scores[index], 7, null);
                context.Add(arkNovaSessionPlayer);
            }
            await context.SaveChangesAsync(Token);
            return database;
        }

        public ValueTask DisposeAsync()
            => _connection.DisposeAsync();
    }
}
