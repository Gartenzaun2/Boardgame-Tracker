using Microsoft.Extensions.DependencyInjection;
using BoardgameTracker.App.Presentation.GameSessions;
using CommunityToolkit.Mvvm.Input;
using BoardgameTracker.App;
using BoardgameTracker.App.Games.ManualGames;
using BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Scoring;
using BoardgameTracker.App.Games.ManualGames.Features.GameSessions.Result;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.App.Resources.Localization;
using BoardgameTracker.Application.Games.ManualGames;
using BoardgameTracker.Application.Games.ManualGames.GameSessions;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.Presentation;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ManualGames;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Games.ManualGames;

// These tests use the platform Shell double shared with existing navigation tests.
[CollectionDefinition("Manual scoring navigation", DisableParallelization = true)]
public sealed class ManualScoringNavigationCollection;

[Collection("Manual scoring navigation")]
public sealed class ManualScoringTests {
    private sealed class ClockFake(DateTimeOffset now) : TimeProvider {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact(DisplayName = "Manual scoring uses the injected clock for drafts, completion and corrections")]
    public async Task ScoringClockAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Cooperative, ManualPointsMode.Shared));
        ManualGameSession before = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        DateTimeOffset saved = before.GameSession.ModifiedAt.AddMinutes(1);
        ManualScoringViewModel resumed = fixture.ViewModel();
        await resumed.LoadAsync(fixture.Id, false, Token);
        Assert.Equal("Dauer: 1:00 h", resumed.DurationText);
        ClockFake clock = new(saved);
        using ServiceProvider services = new ServiceCollection().AddSingleton<TimeProvider>(clock)
            .AddSingleton<IDbContextFactory<BoardgameTrackerDbContext>>(fixture.Database)
            .AddTransient<ManualScoringUseCase>().AddTransient<CompleteManualGameSessionUseCase>()
            .AddTransient<ManualHistoryCorrectionUseCase>().BuildServiceProvider();
        ManualScoringUseCase draft = services.GetRequiredService<ManualScoringUseCase>();
        ManualScoreInput[] values = before.GetScoreInputs();
        await draft.SaveDraftAsync(fixture.Id, values, Token, true, 0);
        Assert.Equal(saved, (await fixture.Query.GetAsync(fixture.Id, Token))!.GameSession.ModifiedAt);
        clock.Now = saved.AddMinutes(1);
        await draft.SaveDraftAsync(fixture.Id, values, Token, true, 0);
        Assert.Equal(saved, (await fixture.Query.GetAsync(fixture.Id, Token))!.GameSession.ModifiedAt);

        clock.Now = saved;
        await services.GetRequiredService<CompleteManualGameSessionUseCase>().CompleteAsync(fixture.Id, values, Token, true, 0);
        Assert.Equal(saved, (await fixture.Query.GetAsync(fixture.Id, Token))!.GameSession.ModifiedAt);
        ManualHistoryCorrectionUseCase correction = services.GetRequiredService<ManualHistoryCorrectionUseCase>();
        clock.Now = saved.AddSeconds(-1);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => correction.SaveCorrectionAsync(fixture.Id, values, Token, false, 1));
        clock.Now = saved.AddHours(1);
        await correction.SaveCorrectionAsync(fixture.Id, values, Token, false, 1);
        ManualGameSession corrected = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        ManualScoringViewModel historical = fixture.ViewModel();
        await historical.LoadCorrectionAsync(fixture.Id, Token);
        Assert.True(historical.IsCorrection);
        Assert.Equal("Dauer: 1:00 h", historical.DurationText);
        Assert.Equal(clock.Now, corrected.GameSession.ModifiedAt);
        Assert.Equal(before.GameSession.GetTiming(), corrected.GameSession.GetTiming());
    }

    [Fact(DisplayName = "Saving an empty manual draft preserves the start of scoring")]
    public async Task UnchangedDraftAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Cooperative, ManualPointsMode.Shared));
        ManualGameSession before = (await fixture.Query.GetAsync(fixture.Id, Token))!;

        await fixture.Draft.SaveDraftAsync(fixture.Id, before.GetScoreInputs(), Token);

        ManualGameSession after = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        Assert.Equal(before.GameSession.ModifiedAt, after.GameSession.ModifiedAt);
        Assert.Equal(before.GetScoreInputs(), after.GetScoreInputs());
    }

    [Theory(DisplayName = "Cooperative results survive resume and correction after removing the assignment")]
    [InlineData(ManualPointsMode.None, false)]
    [InlineData(ManualPointsMode.None, true)]
    [InlineData(ManualPointsMode.Shared, false)]
    [InlineData(ManualPointsMode.Shared, true)]
    [InlineData(ManualPointsMode.PerPlayer, false)]
    [InlineData(ManualPointsMode.PerPlayer, true)]
    public async Task CooperativeResultsSurviveResumeCorrectionAsync(ManualPointsMode mode, bool won) {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Cooperative, mode));
        ManualScoreInput[] values = fixture.Values(mode == ManualPointsMode.PerPlayer ? [-2, 0] : [null, null]);
        int? shared = mode == ManualPointsMode.Shared ? -2 : null;
        await fixture.Draft.SaveDraftAsync(fixture.Id, values, Token, won, shared);
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            (await db.ManualGames.AsTracking().SingleAsync(Token)).SetConfiguration(new());
            await db.SaveChangesAsync(Token);
        }
        ManualScoringViewModel model = fixture.ViewModel();
        await model.LoadAsync(fixture.Id, true, Token);
        Assert.True(model.IsCooperative);
        Assert.Equal(won, model.CooperativeWon);
        Assert.Equal(mode == ManualPointsMode.Shared ? "-2" : string.Empty, model.SharedPointsText);
        Assert.Equal(mode == ManualPointsMode.PerPlayer, model.ShowPlayerPoints);
        Assert.Equal(mode == ManualPointsMode.Shared, model.ShowSharedPoints);
        Assert.True(model.CanSubmit);
        Assert.Equal(AppResources.CompleteScoring, model.PrimaryText);
        Assert.Equal(ManualSubmitResult.Completed, await model.SubmitAsync(Token));
        // Historical correction must not depend on the current group assignment.
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext())
            Assert.Equal(1, await db.GroupGames.ExecuteDeleteAsync(Token));
        ManualGameSession completed = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        Assert.Equal(GameSessionStatus.Completed, completed.GameSession.Status);
        Assert.Equal(ManualResultMode.Cooperative, completed.ScoringRulesSnapshot.ResultMode);
        Assert.Equal(mode, completed.ScoringRulesSnapshot.PointsMode);
        Assert.Equal(won, completed.CooperativeWon);
        Assert.Equal(shared, completed.SharedPoints);
        Assert.All(completed.GetScoreInputs(), value => Assert.Null(value.Placement));
        Assert.Equal(values, completed.GetScoreInputs());
        ManualScoringViewModel correction = fixture.ViewModel();
        await correction.LoadCorrectionAsync(fixture.Id, Token);
        Assert.True(correction.IsPointsPage);
        correction.CooperativeWon = !won;
        if (mode == ManualPointsMode.Shared)
            correction.SharedPointsText = "0";
        if (mode == ManualPointsMode.PerPlayer)
            foreach (ManualScoringPlayerViewModel player in correction.Players)
                player.PointsText = "0";
        Assert.Equal(ManualSubmitResult.Completed, await correction.SubmitAsync(Token));
        ManualGameSession corrected = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        Assert.Equal(!won, corrected.CooperativeWon);
        Assert.Equal(mode == ManualPointsMode.Shared ? 0 : (int?)null, corrected.SharedPoints);
        Assert.Equal(completed.GameSessionId, corrected.GameSessionId);
        Assert.Equal(completed.GameSession.Game, corrected.GameSession.Game);
        Assert.Equal(completed.GameSession.Group, corrected.GameSession.Group);
        Assert.Equal(completed.GameSession.Status, corrected.GameSession.Status);
        Assert.Equal(completed.GameSession.GetTiming(), corrected.GameSession.GetTiming());
        Assert.Equal(completed.ScoringRulesSnapshot, corrected.ScoringRulesSnapshot);
        Assert.All(corrected.GetScoreInputs(), value => {
            Assert.Null(value.Placement);
            Assert.Equal(mode == ManualPointsMode.PerPlayer ? 0 : (int?)null, value.Points);
        });
        ManualResultViewModel result = new(fixture.Query, NullLogger<ManualResultViewModel>.Instance);
        await result.LoadAsync(fixture.Id, Token);
        Assert.True(result.CanCorrect);
        Assert.Equal(!won ? AppResources.ManualTogetherWon : AppResources.ManualTogetherLost, result.CooperativeResultText);
        Assert.Equal(mode == ManualPointsMode.Shared, result.HasSharedPoints);
        Assert.All(result.Players, player => {
            Assert.False(player.IsWinner);
            Assert.False(player.HasPlacement);
        });
        await using BoardgameTrackerDbContext verify = fixture.Database.CreateDbContext();
        Assert.Equal(mode == ManualPointsMode.PerPlayer ? 2 : 0, await verify.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Points != null).CountAsync(Token));
    }

    [Theory(DisplayName = "Shared cooperative points distinguish missing values from zero")]
    [InlineData("", false)]
    [InlineData("1.5", false)]
    [InlineData("2147483648", false)]
    [InlineData("-1", false)]
    [InlineData("0", true)]
    [InlineData("42", true)]
    public async Task SharedCooperativePointsDistinguishMissingValuesFromZeroAsync(string text, bool valid) {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Cooperative, ManualPointsMode.Shared, false));
        ManualScoringViewModel model = fixture.ViewModel();
        await model.LoadAsync(fixture.Id, true, Token);
        Assert.False(model.CanSubmit);
        model.SharedPointsText = text;
        await model.PointsChangedAsync();
        Assert.Equal(valid, model.CanSubmit);
        if (valid) {
            Assert.Equal(ManualSubmitResult.Completed, await model.SubmitAsync(Token));
            Assert.Equal(int.Parse(text), (await fixture.Query.GetAsync(fixture.Id, Token))!.SharedPoints);
        } else {
            Assert.Null(await model.SubmitAsync(Token));
            Assert.Equal(GameSessionStatus.Scoring, (await fixture.Query.GetAsync(fixture.Id, Token))!.GameSession.Status);
        }
    }

    [Fact(DisplayName = "Shared lower ranks survive automatic scoring and reload")]
    public async Task SharedLowerRanksSurviveAutomaticScoringReloadAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, true, ManualPointsResultMode.Highest, false, false), 4);
        await fixture.Draft.SaveDraftAsync(fixture.Id, fixture.Values([100, 80, 80, 60]), Token);
        ManualScoringViewModel model = fixture.ViewModel();
        await model.LoadAsync(fixture.Id, false, Token);
        foreach (var player in model.DecisionPlayers.ToArray())
            await model.SelectRankAsync(player, 3);
        Assert.True(model.CanSubmit);
        Assert.Equal(ManualSubmitResult.Completed, await model.SubmitAsync(Token));
        ManualGameSession saved = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        Assert.Equal(GameSessionStatus.Completed, saved.GameSession.Status);
        Assert.Equal(new int?[] { 1, 3, 3, 4 }, fixture.Players.Select(id => saved.GetScoreInputs().Single(player => player.PlayerId == id).Placement));
        Assert.Equal(new int?[] { 100, 80, 80, 60 }, fixture.Players.Select(id => saved.GetScoreInputs().Single(player => player.PlayerId == id).Points));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory(DisplayName = "Manual game entry retains the context actually reached")]
    [InlineData(NavigationFailurePoint.Before)]
    [InlineData(NavigationFailurePoint.After)]
    public async Task ManualGameEntryRetainsContextActuallyReachedAsync(NavigationFailurePoint point) {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.None, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Manual));
        var store = new MainSectionNavigationTests.SettingsStore();
        AppShell shell = MainSectionNavigationTests.CreateShell(store, fixture.Database);
        Shell.Current = shell;
        await shell.NavigateToGroupsForGameAsync(fixture.Key);
        Page groups = shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1];
        shell.CaptureGameSessionCaller();
        shell.RememberGameSession(Guid.NewGuid(), "previous-game");
        await shell.GoToAsync("PreviousSession");
        Page previousSession = shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1];
        var before = store.Value;
        shell.FailNextNavigation = point;
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Handler.OpenGameSessionAsync(fixture.Id));
        if (point == NavigationFailurePoint.Before) {
            Assert.Equal(before, store.Value);
            Assert.Same(previousSession, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
            await shell.ReturnToGameSessionCallerAsync();
            Assert.Same(groups, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
            await fixture.Handler.OpenGameSessionAsync(fixture.Id);
            Assert.Equal(fixture.Id, store.Value.LastGameSessionId);
            await shell.ReturnToGameSessionCallerAsync();
            Assert.Same(groups, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        } else {
            Assert.Equal(fixture.Id, store.Value.LastGameSessionId);
            Assert.Equal(fixture.Key, store.Value.SelectedGameKey);
            await shell.ReturnToGameSessionCallerAsync();
            Assert.Same(previousSession, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        }
    }

    [Theory(DisplayName = "Manual startup retry resumes the same open game")]
    [InlineData(NavigationFailurePoint.Before)]
    [InlineData(NavigationFailurePoint.AfterRoot)]
    [InlineData(NavigationFailurePoint.AfterGroups)]
    [InlineData(NavigationFailurePoint.After)]
    public async Task ManualStartupRetryResumesSameOpenGameAsync(NavigationFailurePoint point) {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.None, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Manual));
        var store = new MainSectionNavigationTests.SettingsStore();
        store.Value = store.Value with { SelectedGameKey = fixture.Key, LastGameSessionId = fixture.Id,
            LastMainSection = BoardgameTracker.Application.Settings.Navigation.AppMainSection.History };
        AppShell shell = new(new(), new(), new(), new(), store, new(fixture.Database, new GameEnabledStoreFake()));
        Shell.Current = shell;
        var startup = new BoardgameTracker.Application.Settings.Navigation.StartupNavigationQuery(fixture.Database);
        var first = await startup.ResolveAsync(store.Value, Token);
        shell.FailNextNavigation = point;
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Handler.ResumeAsync(shell, first.Resume!));
        Assert.Equal(fixture.Id, store.Value.LastGameSessionId);
        var retry = await startup.ResolveAsync(store.Value, Token);
        Assert.Equal(fixture.Id, retry.Resume!.GameSessionId);
        await fixture.Handler.ResumeAsync(shell, retry.Resume);
        Assert.Equal(fixture.Id, store.Value.LastGameSessionId);
        Assert.Equal(fixture.Key, store.Value.SelectedGameKey);
        Assert.Equal(BoardgameTracker.Application.Settings.Navigation.AppMainSection.History, store.Value.LastMainSection);
        Assert.All(shell.Calls, call => Assert.Equal(fixture.Id, call.Parameters[NavigationParameters.GameSessionId]));
        await shell.ReturnToGameSessionCallerAsync();
        Assert.IsType<BoardgameTracker.App.Features.Groups.ListGroups.GroupListPage>(shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
        Assert.Null(store.Value.LastGameSessionId);
    }

    private sealed record Fixture(SliceDatabase Database, Guid GameId, string Key, Guid Id, Guid[] Players) : IAsyncDisposable {
        public ManualSessionQuery Query => new(Database);
        public ManualScoringUseCase Draft => new(Database, TimeProvider.System);
        public CompleteManualGameSessionUseCase Complete => new(Database, TimeProvider.System);
        public ManualGameSessionNavigationHandler Handler => new(Query, Complete);
        public ManualScoringViewModel ViewModel()
            => new(Query, Draft, Complete, new(Database), NullLogger<ManualScoringViewModel>.Instance, new(Database, TimeProvider.System));

        public ManualScoreInput[] Values(int?[] points, int?[]? ranks = null)
            => Players.Select((id, index) => new ManualScoreInput(id, points[index], ranks?[index])).ToArray();

        public static async Task<Fixture> CreateAsync(ManualGameOptions options, int count = 2, int preparationMinutes = 0) {
            SliceDatabase db = await SliceDatabase.CreateAsync();
            Guid game = await new ManualGameUseCase(db, new GameEnabledStoreFake()).SaveAsync(new(null, "Manual", "TAG", 1, 12, options), Token);
            Guid group = await new CreateGroupUseCase(db).CreateGroupAsync(new("Scoring", Enumerable.Range(1, count)
                .Select(index => new CreateGroupPlayerInput(null, "P" + index, false)).ToArray(), [game]), Token);
            await using BoardgameTrackerDbContext context = db.CreateDbContext();
            string key = (await context.Games.SingleAsync(value => value.Id == game, Token)).Key;
            ManualPreparationData prep = await new ManualPreparationQuery(db).GetAsync(key, group, Token);
            ManualStartingPlayer[] players = prep.Group.Players.Select((groupPlayer, index) => new ManualStartingPlayer(groupPlayer.PlayerId,
                options.CapturePlayerOrder ? index + 1 : null, options.CapturePlayerColors ? (PlayerColor)(index + 1) : null)).ToArray();
            DateTimeOffset start = DateTimeOffset.UtcNow.AddHours(-2);
            PreparationTiming? preparation = preparationMinutes > 0 ? new(start.AddMinutes(-preparationMinutes)) : null;
            Guid id = await new StartManualGameSessionUseCase(db).StartAsync(new(key, group, start, players, preparation), Token);
            await new ManualRunningGameSessionUseCase(db).BeginScoringAsync(id, start.AddHours(1), Token);
            return new(db, game, key, id, players.Select(player => player.PlayerId).ToArray());
        }

        public ValueTask DisposeAsync()
            => Database.DisposeAsync();
    }

    [Fact(DisplayName = "Partial drafts restore zero, missing values and historical rules")]
    public async Task PartialDraftsRestoreZeroMissingValuesHistoricalRulesAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, false, ManualPointsResultMode.Highest, true, true));
        ManualGameSession before = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        await fixture.Draft.SaveDraftAsync(fixture.Id, fixture.Values([0, null]), Token);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Complete.CompleteAsync(fixture.Id, cancellationToken: Token));
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            (await db.ManualGames.AsTracking().SingleAsync(Token)).SetConfiguration(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Lowest, false, false));
            await db.SaveChangesAsync(Token);
        }
        ManualScoringViewModel resumed = fixture.ViewModel();
        await resumed.LoadAsync(fixture.Id, true, Token);
        Assert.Equal(new[] { "0", "" }, resumed.Players.Select(player => player.PointsText));
        Assert.False(resumed.CanSubmit);
        resumed.Players[1].PointsText = "-2";
        await resumed.PointsChangedAsync();
        Assert.True(resumed.CanSubmit);
        Assert.Equal(AppResources.CompleteScoring, resumed.PrimaryText);
        Assert.Equal(ManualSubmitResult.Completed, await resumed.SubmitAsync(Token));
        ManualGameSession after = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        Assert.Equal(before.ScoringRulesSnapshot, after.ScoringRulesSnapshot);
        Assert.Equal(before.OrderedSessionPlayers(), after.OrderedSessionPlayers());
        Assert.Equal(before.GameSession.GetTiming().EndedAt, after.GameSession.GetTiming().EndedAt);
        Assert.Equal(GameSessionStatus.Completed, after.GameSession.Status);
        Assert.Equal(new int?[] { 1, 2 }, after.GetScoreInputs().Select(player => player.Placement));
    }

    [Theory(DisplayName = "Points entry validates integer range and completeness")]
    [InlineData("", false)]
    [InlineData("-1", false)]
    [InlineData("1.5", false)]
    [InlineData("2147483648", false)]
    [InlineData("abc", false)]
    [InlineData("0", true)]
    [InlineData("2147483647", true)]
    public async Task PointsEntryValidatesIntegerRangeAndCompletenessAsync(string text, bool valid) {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.None, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Manual, false, false));
        ManualScoringViewModel model = fixture.ViewModel();
        await model.LoadAsync(fixture.Id, true, Token);
        model.Players[0].PointsText = text;
        model.Players[1].PointsText = "2";
        await model.PointsChangedAsync();
        Assert.Equal(valid, model.CanSubmit);
        if (!valid)
            Assert.Null(await model.SubmitAsync(Token));
        Assert.Equal(GameSessionStatus.Scoring, (await fixture.Query.GetAsync(fixture.Id, Token))!.GameSession.Status);
    }

    [Fact(DisplayName = "Changing points invalidates restored tie decisions")]
    public async Task ChangingPointsInvalidatesRestoredTieDecisionsAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Winner, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Highest, false, false), 3);
        await fixture.Draft.SaveDraftAsync(fixture.Id, fixture.Values([10, 10, 2]), Token);
        ManualScoringViewModel model = fixture.ViewModel();
        await model.LoadAsync(fixture.Id, false, Token);
        Assert.Equal(fixture.Players.Take(2), model.DecisionPlayers.Select(player => player.PlayerId));
        Assert.False(model.CanSubmit);
        PlacementPlayerViewModel candidate = Assert.Single(model.PlacementGroups).Players[1];
        Assert.Equal("10 Punkte", candidate.ScoreText);
        PlacementOptionViewModel choice = Assert.Single(candidate.PlacementOptions);
        Assert.Equal("Sieger", choice.Text);
        await Assert.IsAssignableFrom<IAsyncRelayCommand>(choice.Command).ExecuteAsync(choice);
        Assert.True(model.Players[1].IsWinner);
        Assert.True(model.CanSubmit);
        ManualScoringViewModel resumed = fixture.ViewModel();
        await resumed.LoadAsync(fixture.Id, false, Token);
        Assert.True(resumed.Players[1].IsWinner);
        await resumed.PointsChangedAsync(); // Initial control binding must retain restored decisions.
        Assert.True(resumed.Players[1].IsWinner);
        await fixture.Draft.SaveDraftAsync(fixture.Id, fixture.Values([20, 10, 2], [null, 1, null]), Token);
        Assert.All((await fixture.Query.GetAsync(fixture.Id, Token))!.GetScoreInputs(), player => Assert.Null(player.Placement));
        await fixture.Complete.CompleteAsync(fixture.Id, cancellationToken: Token);
        Assert.Equal(new int?[] { 1, null, null }, (await fixture.Query.GetAsync(fixture.Id, Token))!.GetScoreInputs().Select(player => player.Placement));
    }

    [Fact(DisplayName = "A single decision step handles independent tied ranks")]
    public async Task ASingleDecisionStepHandlesIndependentTiedRanksAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, true, ManualPointsResultMode.Highest, false, false), 6);
        ManualScoringViewModel points = fixture.ViewModel();
        await points.LoadAsync(fixture.Id, true, Token);
        int[] scores = [100, 80, 80, 60, 60, 20];
        for (int index = 0; index < scores.Length; index++)
            points.Players[index].PointsText = scores[index].ToString();
        await points.PointsChangedAsync();
        Assert.Equal(AppResources.ManualContinue, points.PrimaryText);
        Assert.Equal(ManualSubmitResult.Decision, await points.SubmitAsync(Token));
        ManualScoringViewModel decisions = fixture.ViewModel();
        await decisions.LoadAsync(fixture.Id, false, Token);
        Assert.Equal(fixture.Players.Skip(1).Take(4), decisions.DecisionPlayers.Select(player => player.PlayerId));
        Assert.Equal(new int?[] { null, 2, 3, 4, 5 }, decisions.PlacementGroups.Select(group => group.Placement));
        Assert.Equal(new[] { 2, 3 }, decisions.Players[1].Ranks);
        Assert.Equal(new[] { 4, 5 }, decisions.Players[3].Ranks);
        await decisions.SelectRankAsync(decisions.Players[1], 2);
        await decisions.SelectRankAsync(decisions.Players[2], 2);
        await decisions.SelectRankAsync(decisions.Players[3], 4);
        Assert.False(decisions.CanSubmit);
        await decisions.SelectRankAsync(decisions.Players[4], 5);
        Assert.True(decisions.CanSubmit);
        Assert.Equal(ManualSubmitResult.Completed, await decisions.SubmitAsync(Token));
        Assert.Equal(new int?[] { 1, 2, 2, 4, 5, 6 }, (await fixture.Query.GetAsync(fixture.Id, Token))!.GetScoreInputs().Select(player => player.Placement));
    }

    [Theory(DisplayName = "Manual scoring resumes only configured winners or ranks")]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ManualScoringResumesOnlyConfiguredWinnersOrRanksAsync(bool full, bool ties) {
        await using Fixture fixture = await Fixture.CreateAsync(new((full ? ManualResultMode.Placements : ManualResultMode.Winner), ManualPointsMode.None, false, ties, ManualPointsResultMode.Manual, false, false), 3);
        ManualScoringViewModel model = fixture.ViewModel();
        await model.LoadAsync(fixture.Id, false, Token);
        Assert.All(Assert.Single(model.PlacementGroups).Players, player => Assert.False(player.HasScore));
        Assert.Equal(full ? AppResources.ManualAssignPlacements : AppResources.ManualSelectWinners, model.Title);
        Assert.False(model.CanSubmit);
        if (full) {
            await model.SelectRankAsync(model.Players[0], 1);
            await model.SelectRankAsync(model.Players[1], ties ? 1 : 2);
            await model.SelectRankAsync(model.Players[2], 3);
        } else {
            await model.SelectWinnerAsync(model.Players[0], true);
            await model.SelectWinnerAsync(model.Players[1], true);
            Assert.Equal(ties, model.Players[0].IsWinner);
        }
        ManualScoringViewModel resumed = fixture.ViewModel();
        await resumed.LoadAsync(fixture.Id, false, Token);
        Assert.True(resumed.CanSubmit);
        Assert.Equal(model.Players.Select(player => player.Placement), resumed.Players.Select(player => player.Placement));
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), fixture.Database);
        Shell.Current = shell;
        await fixture.Handler.OpenGameSessionAsync(fixture.Id);
        Assert.Equal(ManualGameSessionNavigationHandler.DecisionRoute, shell.Calls.Last().Route);
        Assert.Equal(ManualSubmitResult.Completed, await resumed.SubmitAsync(Token));
        await fixture.Handler.ContinueAsync(fixture.Id);
        Assert.Equal("ManualResultPage", shell.Calls.Last().Route);
        ManualResultViewModel result = new(fixture.Query, NullLogger<ManualResultViewModel>.Instance);
        await result.LoadAsync(fixture.Id, Token);
        Assert.All(result.Players, player => Assert.False(player.HasPoints));
        if (!full)
            Assert.Equal(ties ? 2 : 1, result.Players.Count(player => player.IsWinner));
    }

    [Fact(DisplayName = "Failed completion rolls back and retry protects completed history")]
    public async Task FailedCompletionRollsBackRetryProtectsCompletedHistoryAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Winner, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Manual, false, false));
        await fixture.Draft.SaveDraftAsync(fixture.Id, fixture.Values([0, null], [1, null]), Token);
        ManualGameSession before = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectCompletion BEFORE UPDATE ON GameSessions WHEN NEW.Status = 3 BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        ManualScoreInput[] final = fixture.Values([10, 20], [null, 1]);
        await Assert.ThrowsAsync<DbUpdateException>(() => fixture.Complete.CompleteAsync(fixture.Id, final, Token));
        ManualGameSession failed = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        Assert.Equal(before.GetScoreInputs(), failed.GetScoreInputs());
        Assert.Equal(before.GameSessionId, failed.GameSessionId);
        Assert.Equal(before.GameSession.Game, failed.GameSession.Game);
        Assert.Equal(before.GameSession.Group, failed.GameSession.Group);
        Assert.Equal(before.GameSession.Status, failed.GameSession.Status);
        Assert.Equal(before.GameSession.GetTiming(), failed.GameSession.GetTiming());
        Assert.Equal(before.ScoringRulesSnapshot, failed.ScoringRulesSnapshot);
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectCompletion;", Token);
        await fixture.Complete.CompleteAsync(fixture.Id, final, Token);
        ManualGameSession completed = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        await fixture.Complete.CompleteAsync(fixture.Id, fixture.Values([99, 99], [1, null]), Token);
        ManualGameSession retried = (await fixture.Query.GetAsync(fixture.Id, Token))!;
        Assert.Equal(completed.GetScoreInputs(), retried.GetScoreInputs());
        Assert.Equal(completed.GameSessionId, retried.GameSessionId);
        Assert.Equal(completed.GameSession.Game, retried.GameSession.Game);
        Assert.Equal(completed.GameSession.Group, retried.GameSession.Group);
        Assert.Equal(completed.GameSession.Status, retried.GameSession.Status);
        Assert.Equal(completed.GameSession.GetTiming(), retried.GameSession.GetTiming());
        Assert.Equal(completed.ScoringRulesSnapshot, retried.ScoringRulesSnapshot);
        Assert.Equal(before.GameSession.GetTiming().EndedAt, retried.GameSession.GetTiming().EndedAt);
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Draft.SaveDraftAsync(fixture.Id, final, Token));
    }

    [Fact(DisplayName = "Incomplete or foreign rosters cannot overwrite a draft")]
    public async Task IncompleteOrForeignRostersCannotOverwriteDraftAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Manual, false, false));
        await fixture.Draft.SaveDraftAsync(fixture.Id, fixture.Values([1, null], [1, null]), Token);
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Complete.CompleteAsync(fixture.Id, fixture.Values([2, 3], [1, null]), Token));
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Complete.CompleteAsync(fixture.Id, [new(Guid.NewGuid(), 2, 1), new(fixture.Players[1], 3, 2)], Token));
        Assert.Equal(fixture.Values([1, null], [1, null]), (await fixture.Query.GetAsync(fixture.Id, Token))!.GetScoreInputs());
    }

    [Fact(DisplayName = "Discarding invalid input removes only the selected game")]
    public async Task DiscardingInvalidInputRemovesOnlySelectedGameAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.None, ManualPointsMode.PerPlayer, true, false, ManualPointsResultMode.Manual, false, true));
        ManualScoringViewModel model = fixture.ViewModel();
        await model.LoadAsync(fixture.Id, true, Token);
        model.Players[0].PointsText = "0";
        await model.PointsChangedAsync();
        model.Players[1].PointsText = "invalid";
        Assert.False(await model.DiscardAsync(false, Token));
        Assert.True(await model.DiscardAsync(true, Token));
        Assert.Null(await fixture.Query.GetAsync(fixture.Id, Token));
        await using BoardgameTrackerDbContext db = fixture.Database.CreateDbContext();
        Assert.Empty(await db.GameSessionPlayers.ToArrayAsync(Token));
        Assert.Empty(await db.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).ToArrayAsync(Token));
        Assert.Empty(await db.ManualGameSessions.ToArrayAsync(Token));
        Assert.Empty(await db.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Points != null).ToArrayAsync(Token));
        Assert.Equal(2, await db.GroupGamePlayerDefaults.CountAsync(Token));
        Assert.Single(await db.ManualGames.ToArrayAsync(Token));
        Assert.Equal(2, await db.Groups.CountAsync(Token));
        Assert.Equal(4, await db.Players.CountAsync(Token));
    }

    [Theory(DisplayName = "Scoring transitions retain the original caller")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScoringTransitionsRetainOriginalCallerAsync(bool history) {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Winner, ManualPointsMode.PerPlayer, false, false, ManualPointsResultMode.Highest, false, false));
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), fixture.Database);
        Shell.Current = shell;
        if (history)
            await shell.NavigateToMainSectionAsync(BoardgameTracker.Application.Settings.Navigation.AppMainSection.History);
        else
            await shell.NavigateToGroupsForGameAsync(fixture.Key);
        Page caller = shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1];
        await fixture.Handler.OpenGameSessionAsync(fixture.Id);
        Assert.Equal(ManualGameSessionNavigationHandler.PointsRoute, shell.Calls.Last().Route);
        await fixture.Draft.SaveDraftAsync(fixture.Id, fixture.Values([10, 10]), Token);
        await fixture.Handler.ContinueAsync(fixture.Id);
        Assert.Equal(ManualGameSessionNavigationHandler.DecisionRoute, shell.Calls.Last().Route);
        await fixture.Complete.CompleteAsync(fixture.Id, fixture.Values([10, 10], [1, null]), Token);
        await fixture.Handler.ContinueAsync(fixture.Id);
        Assert.Equal("ManualResultPage", shell.Calls.Last().Route);
        await shell.ReturnToGameSessionCallerAsync();
        Assert.Same(caller, shell.CurrentItem.CurrentItem.Navigation.NavigationStack[^1]);
    }

    [Fact(DisplayName = "Manual results split the saved total into administration and play")]
    public async Task ShowPreparationAndPlayAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(
            new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual), preparationMinutes: 10);
        await fixture.Complete.CompleteAsync(fixture.Id, cancellationToken: Token);
        ManualResultViewModel result = new(fixture.Query, NullLogger<ManualResultViewModel>.Instance);
        await result.LoadAsync(fixture.Id, Token);

        SessionTimeBreakdown breakdown = Assert.IsType<SessionTimeBreakdown>(result.TimeBreakdown);
        Assert.Equal("Dauer: 1 Stunde 10 Minuten", breakdown.Heading);
        Assert.Collection(breakdown.Sections,
            section => Assert.Equal(("Verwaltungszeit", TimeSpan.FromMinutes(10)), (section.Label, section.Duration)),
            section => Assert.Equal(("Spielzeit", TimeSpan.FromHours(1)), (section.Label, section.Duration)));
    }

    [Fact(DisplayName = "An older manual result with unknown administration keeps only the paused-adjusted total")]
    public async Task ShowHistoricalTotalAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        ManualGameOptions options = new(ManualResultMode.None, ManualPointsMode.None);
        Guid gameId = await new ManualGameUseCase(database, new GameEnabledStoreFake())
            .SaveAsync(new(null, "Old game", "OLD", 1, 2, options), Token);
        DateTimeOffset start = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);
        GameSession gameSession = GameSession.CreateFromCompletedHistory(gameId, database.Group.Id, start,
            [database.First.Id, database.Second.Id], Guid.NewGuid(), false, start.AddMinutes(90), start.AddDays(1), TimeSpan.FromMinutes(10));
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            ManualGame manual = await db.ManualGames.SingleAsync(Token);
            db.AddRange(gameSession, new ManualGameSession(gameSession, manual));
            await db.SaveChangesAsync(Token);
        }

        ManualResultViewModel result = new(new(database), NullLogger<ManualResultViewModel>.Instance);
        await result.LoadAsync(gameSession.Id, Token);
        Assert.Null(result.ErrorMessage);
        Assert.EndsWith(" · 1:20 h", result.Metadata);
        Assert.Null(result.TimeBreakdown);
    }

    [Fact(DisplayName = "Empty results finish directly and expose only recorded values")]
    public async Task EmptyResultsFinishDirectlyExposeOnlyRecordedValuesAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual));
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), fixture.Database);
        Shell.Current = shell;
        await fixture.Handler.ContinueAsync(fixture.Id);
        Assert.Equal("ManualResultPage", shell.Calls.Last().Route);
        await fixture.Handler.OpenGameSessionAsync(fixture.Id);
        Assert.Equal("ManualResultPage", shell.Calls.Last().Route);
        ManualResultViewModel result = new(fixture.Query, NullLogger<ManualResultViewModel>.Instance);
        await result.LoadAsync(fixture.Id, Token);
        Assert.Null(result.ErrorMessage);
        Assert.False(result.Order.HasPlayers);
        Assert.EndsWith(" · 1:00 h", result.Metadata);
        Assert.Equal(SessionTimeBreakdownLayout.Hidden, result.TimeBreakdown?.Layout);
        Assert.All(result.Players, player => {
            Assert.False(player.HasPoints);
            Assert.False(player.HasPlacement);
            Assert.Null(player.Color);
        });
        await using BoardgameTrackerDbContext db = fixture.Database.CreateDbContext();
        Assert.Empty(await db.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Points != null).ToArrayAsync(Token));
        Assert.Single(await new BoardgameTracker.Application.History.CompletedGameSessionsQuery(fixture.Database).ListAsync(cancellationToken: Token));
    }

    [Fact(DisplayName = "Results use recorded values after configuration changes")]
    public async Task ResultsUseRecordedValuesAfterConfigurationChangesAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(new(ManualResultMode.Placements, ManualPointsMode.PerPlayer, true, false, ManualPointsResultMode.Manual, true, true));
        await fixture.Complete.CompleteAsync(fixture.Id, fixture.Values([0, -5], [2, 1]), Token);
        await using (BoardgameTrackerDbContext db = fixture.Database.CreateDbContext()) {
            (await db.ManualGames.AsTracking().SingleAsync(Token)).SetConfiguration(new(ManualResultMode.None, ManualPointsMode.None, false, false, ManualPointsResultMode.Manual));
            await db.SaveChangesAsync(Token);
        }
        ManualResultViewModel result = new(fixture.Query, NullLogger<ManualResultViewModel>.Instance);
        await result.LoadAsync(fixture.Id, Token);
        Assert.Null(result.ErrorMessage);
        Assert.True(result.Order.HasPlayers);
        Assert.Contains("P1 → P2", result.Order.StartingOrderText);
        Assert.Equal(fixture.Players.Reverse(), result.Players.Select(player => player.PlayerId));
        Assert.Equal(new int?[] { -5, 0 }, result.Players.Select(player => player.Points));
        Assert.All(result.Players, player => Assert.True(player.HasPoints));
        Assert.Contains("0", result.Players[1].PointsText);
        Assert.Equal(new[] { "1.", "2." }, result.Players.Select(player => player.PlacementText));
        Assert.Equal(new PlayerColor?[] { PlayerColor.Yellow, PlayerColor.Blue }, result.Players.Select(player => player.Color));
        AppShell shell = MainSectionNavigationTests.CreateShell(new(), fixture.Database);
        Shell.Current = shell;
        await fixture.Handler.OpenGameSessionAsync(fixture.Id);
        Assert.Equal("ManualResultPage", shell.Calls.Last().Route);
        Assert.Equal(fixture.Id, shell.Calls.Last().Parameters![NavigationParameters.GameSessionId]);
    }
}
