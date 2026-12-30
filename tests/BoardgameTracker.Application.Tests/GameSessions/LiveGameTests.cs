using BoardgameTracker.App;
using BoardgameTracker.App.LiveGames;
using BoardgameTracker.App.Navigation;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Settings.Navigation;
using BoardgameTracker.Application.Tests.Presentation;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Groups;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.GameSessions;

public sealed class LiveGameTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly TestPreferences _store = new();
    private readonly Adapter _adapter = new();
    private readonly MainSectionNavigationTests.SettingsStore _navigation = new();

    private LiveGameCoordinator Create(SliceDatabase db)
        => new(new(_store), _adapter, new(db), new(db),
        new(db, []), _navigation, [], NullLogger<LiveGameCoordinator>.Instance);

    [Fact(DisplayName = "Durations show whole minutes and omit nonpositive administration time")]
    public void DurationsShowWholeMinutesOmitNonpositiveAdministrationTime() {
        Assert.Equal("0:00 h", GameSessionDurationText.Format(TimeSpan.FromSeconds(59)));
        Assert.Equal("27:03 h", GameSessionDurationText.Format(TimeSpan.FromMinutes(1624) - TimeSpan.FromTicks(1)));
        Assert.Empty(GameSessionDurationText.Administration(null));
        Assert.Empty(GameSessionDurationText.Administration(TimeSpan.Zero));
        Assert.EndsWith("0:00 h", GameSessionDurationText.Administration(TimeSpan.FromTicks(1)));
    }

    [Theory(DisplayName = "Failed deactivation cannot revive actions")]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    public async Task FailedDeactivationCannotReviveActionsAsync(int level, bool inspection) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        LiveGameCoordinator host = Create(db);

        Task SetEnabledAsync(bool enabled)
            => level switch {
                0 => host.SetGlobalAsync(enabled),
                1 => host.SetGameAsync(ArkNovaGame.Key, enabled),
                _ => host.SetSessionAsync(gameSession.Id, enabled)
            };

        await host.SelectAsync(gameSession.Id);
        LiveGameReference old = _adapter.Current!.Reference;
        _adapter.FailInspection = inspection;
        _adapter.FailEnd = !inspection;
        await SetEnabledAsync(false);
        Assert.Equal(old, _adapter.Current!.Reference);
        host = Create(db);
        _adapter.FailInspection = _adapter.FailEnd = false;
        await SetEnabledAsync(true);
        Assert.NotEqual(old.DisplayId, _adapter.Current!.Reference.DisplayId);
        Assert.False(await host.HandleAsync(old, LiveGameAction.Pause));
    }

    [Fact(DisplayName = "A standard display exposes no module action and rejects unregistered callbacks")]
    public async Task RejectUnregisteredModuleActionAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        GameSession gameSession = await database.AddSessionAsync();
        LiveGameCoordinator host = Create(database);
        await host.SelectAsync(gameSession.Id);
        LiveGameDisplay display = Assert.IsType<LiveGameDisplay>(_adapter.Current);
        Assert.Null(display.Content);
        using System.Text.Json.JsonDocument payload = System.Text.Json.JsonDocument.Parse(LiveGamePayload.Encode(display));
        Assert.False(payload.RootElement.GetProperty("Colors").TryGetProperty("Status", out _));
        Assert.False(await host.HandleAsync(display.Reference with { Revision = 1 }, LiveGameAction.Module));
        Assert.Equal(display.Reference, _adapter.Current?.Reference);
    }

    [Fact(DisplayName = "Native reference round trips every tick")]
    public async Task NativeReferenceRoundTripsEveryTickAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        await Create(db).SelectAsync(gameSession.Id);
        LiveGameDisplay display = _adapter.Current!;
        DateTimeOffset instant = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.FromHours(1)).AddTicks(1234567);
        LiveGameReference expected = display.Reference with {
            ModifiedAt = instant, Timing = new(instant.AddHours(-2), null, instant.AddTicks(-1), TimeSpan.FromTicks(123456789))
        };
        using var json = System.Text.Json.JsonDocument.Parse(LiveGamePayload.Encode(display with { Reference = expected }));
        LiveGameReference actual = LiveGamePayload.Decode(json.RootElement.GetProperty("Reference").GetString()!);
        Assert.Equal(expected, actual);
        Assert.True(expected.ModifiedAt.EqualsExact(actual.ModifiedAt));
    }

    [Fact(DisplayName = "Settings survive restart and do not follow navigation")]
    public async Task SettingsSurviveRestartAndDoNotFollowNavigationAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession first = await db.AddSessionAsync();
        Group other = new("Samstag", [db.First.Id, db.Second.Id]);
        GameSession second = new(db.GameId, other.Id, first.StartedAt, [db.First.Id, db.Second.Id]);
        await using (var context = db.CreateDbContext()) {
            context.AddRange(other, second);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        LiveGameCoordinator host = Create(db);
        LiveGamePreferences preferences = new(_store);
        Assert.True(preferences.Get(ArkNovaGame.Key, first.Id).Enabled);
        await host.SelectAsync(first.Id);
        LiveGameReference old = _adapter.Current!.Reference;
        await host.SetSessionAsync(second.Id, false);
        await host.SelectAsync(second.Id);
        Assert.Null(_adapter.Current);
        await host.SetGameAsync(ArkNovaGame.Key, false);
        await host.SetGlobalAsync(false);
        await host.SetGameAsync(ArkNovaGame.Key, true);
        await host.SetSessionAsync(second.Id, true);
        Assert.Equal(new LiveGameSettings(false, false, false), preferences.Get(ArkNovaGame.Key, second.Id));
        _navigation.Value = _navigation.Value with { LastGameSessionId = first.Id, Theme = AppTheme.DeepForest };
        host = Create(db);
        await host.RestoreAsync();
        await host.SetGlobalAsync(true);
        await host.SetGameAsync(ArkNovaGame.Key, true);
        Assert.Null(_adapter.Current);
        await host.SetSessionAsync(second.Id, true);
        Assert.Equal("Samstag", _adapter.Current!.GroupName);
        Assert.Equal(AppTheme.DeepForest, _adapter.Current.Theme);
        Assert.Equal(first.Id, _navigation.Value.LastGameSessionId);
        await host.SelectAsync(first.Id);
        Assert.False(await host.HandleAsync(old, LiveGameAction.Pause));
        await host.SetGlobalAsync(false);
        Assert.Null(_adapter.Current);
        await host.SetGlobalAsync(true);
        Assert.Equal(first.Id, _adapter.Current!.Reference.SessionId);
        _navigation.Value = _navigation.Value with { Theme = AppTheme.Dark };
        await host.RefreshAsync();
        Assert.Equal(AppTheme.Dark, _adapter.Current.Theme);
        Assert.Equal(second.GetTiming(), (await new GameSessionsQuery(db).GetRunningAsync(second.Id, Token))!.Timing);
    }

    [Fact(DisplayName = "Only one pause commits and resume invalidates old actions")]
    public async Task OnlyOnePauseCommitsResumeInvalidatesOldActionsAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        LiveGameCoordinator host = Create(db);
        await host.SelectAsync(gameSession.Id);
        LiveGameDisplay first = _adapter.Current!;
        Assert.Equal(gameSession.StartedAt, first.NetStart);
        Assert.Equal(ArkNovaGame.Key, first.GameKey);
        Assert.Equal(db.Group.Name, first.GroupName);
        Assert.False(await host.HandleAsync(first.Reference with { SessionId = Guid.NewGuid() }, first.Action));
        Assert.False(await host.HandleAsync(first.Reference with { ModifiedAt = DateTimeOffset.MinValue }, first.Action));
        Assert.False(await host.HandleAsync(first.Reference, LiveGameAction.Resume));
        int changes = 0;
        host.TimingChanged += _ => changes++;
        _adapter.BlockNextInspection();
        Task<bool> pause = host.HandleAsync(first.Reference, first.Action);
        Task<bool> duplicate;
        try {
            await _adapter.WaitForInspectionAsync(pause);
            duplicate = host.HandleAsync(first.Reference, first.Action);
        } finally {
            _adapter.Release();
        }
        Assert.True(await pause);
        Assert.False(await duplicate);
        LiveGameDisplay paused = _adapter.Current!;
        Assert.Null(paused.NetStart);
        Assert.Equal(LiveGameAction.Resume, paused.Action);
        GameSessionTiming timing = paused.Reference.Timing;
        Assert.NotNull(timing.PausedAt);
        TimeSpan expectedDuration = timing.PausedAt.Value - gameSession.StartedAt;
        Assert.Equal(expectedDuration, paused.FrozenDuration);
        Assert.Equal($"{(long)expectedDuration.TotalHours}:{expectedDuration.Minutes:00} h", paused.DurationText);
        Assert.True(await host.HandleAsync(paused.Reference, paused.Action));
        Assert.False(await host.HandleAsync(first.Reference, first.Action));
        Assert.Equal(2, changes);
        Assert.False((await new GameSessionsQuery(db).GetRunningAsync(gameSession.Id, Token))!.Timing.IsPaused);
    }

    [Theory(DisplayName = "End during action cannot revive session")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EndDuringActionCannotReviveSessionAsync(bool scoring) {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        LiveGameCoordinator host = Create(db);
        await host.SelectAsync(gameSession.Id);
        LiveGameDisplay display = _adapter.Current!;
        _adapter.BlockNextInspection();
        Task<bool> action = host.HandleAsync(display.Reference, display.Action);
        try {
            await _adapter.WaitForInspectionAsync(action);
            RunningGameSessionUseCase running = new(db);
            if (scoring)
                await running.BeginScoringAsync(gameSession.Id, DateTimeOffset.UtcNow, Token);
            else
                await running.DiscardAsync(gameSession.Id, Token);
        } finally {
            _adapter.Release();
        }
        Assert.False(await action);
        Assert.Null(_adapter.Current);
        Assert.Null(new LiveGamePreferences(_store).Selection);
    }

    [Fact(DisplayName = "System removal requires explicit reactivation after restart")]
    public async Task SystemRemovalRequiresExplicitReactivationAfterRestartAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        LiveGameCoordinator host = Create(db);
        _adapter.Available = false;
        await host.SelectAsync(gameSession.Id);
        Assert.Null(_adapter.Current);
        _adapter.Available = true;
        await host.RefreshAsync();
        LiveGameDisplay previous = _adapter.Current!;
        await _adapter.EndAsync();
        await Create(db).RestoreAsync();
        await host.SelectAsync(gameSession.Id);
        Assert.Null(_adapter.Current);
        await host.SetSessionAsync(gameSession.Id, true);
        await host.RemovedAsync(previous.Reference.DisplayId);
        Assert.NotNull(_adapter.Current);
        await host.RemovedAsync(_adapter.Current.Reference.DisplayId);
        Assert.Null(_adapter.Current);
        await new RunningGameSessionUseCase(db).DiscardAsync(gameSession.Id, Token);
        await Create(db).RestoreAsync();
        Assert.Empty(new LiveGamePreferences(_store).Disabled);
    }

    [Fact(DisplayName = "Invalid session entries do not hide valid opt outs")]
    public void InvalidSessionEntriesDoNotHideValidOptOuts() {
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        _store.Set("LiveGames.DisabledSessions", $"{first},broken,,{Guid.Empty},{second}");
        LiveGamePreferences preferences = new(_store);
        Assert.Equal([first, second], preferences.Disabled);
        preferences.SetSession(first, true);
        Assert.True(preferences.Get(ArkNovaGame.Key, first).Enabled);
        Assert.False(preferences.Get(ArkNovaGame.Key, second).Session);
        _store.Set("LiveGames.Selection", $"{Guid.Empty}/{Guid.NewGuid()}/True");
        Assert.Null(preferences.Selection);
    }

    [Fact(DisplayName = "A late reply cannot complete a timed out refresh")]
    public async Task ALateReplyCannotCompleteTimedOutRefreshAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        LiveGameCoordinator host = Create(db);
        await host.SelectAsync(gameSession.Id);
        LiveGameDisplay first = _adapter.Current!;
        LiveGameCallback callback = new(TimeSpan.Zero);
        long expired = 0;
        _adapter.UpdateReply = () => callback.SendAsync(id => expired = id);
        Assert.True(await host.HandleAsync(first.Reference, first.Action));
        Assert.NotEqual(0, expired);
        Assert.False(callback.IsPending(expired));
        Assert.True((await new GameSessionsQuery(db).GetRunningAsync(gameSession.Id, Token))!.Timing.IsPaused);
        Assert.Equal(first, _adapter.Current);

        _adapter.UpdateReply = () => callback.SendAsync(id => {
            callback.Complete(expired, -1, null, null);
            callback.Complete(id, 1, null, null);
            callback.Complete(id, -1, null, null);
        });
        await host.RefreshAsync();
        LiveGameDisplay paused = _adapter.Current!;
        Assert.Equal(LiveGameAction.Resume, paused.Action);
        Assert.False(await host.HandleAsync(first.Reference, first.Action));
        Assert.True(await host.HandleAsync(paused.Reference, paused.Action));
        Assert.False((await new GameSessionsQuery(db).GetRunningAsync(gameSession.Id, Token))!.Timing.IsPaused);
    }

    [Fact(DisplayName = "Unconfirmed start cannot revive old action after deactivation")]
    public async Task UnconfirmedStartCannotReviveOldActionAfterDeactivationAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        LiveGameCoordinator host = Create(db);
        _adapter.LoseStartReply = true;
        await host.SelectAsync(gameSession.Id);
        LiveGameReference old = _adapter.Current!.Reference;
        Assert.False(new LiveGamePreferences(_store).Selection!.Value.Started);
        _adapter.FailEnd = true;
        await host.SetGlobalAsync(false);
        _adapter.LoseStartReply = _adapter.FailEnd = false;
        await host.SetGlobalAsync(true);
        Assert.NotEqual(old.DisplayId, _adapter.Current!.Reference.DisplayId);
        Assert.False(await host.HandleAsync(old, LiveGameAction.Pause));
    }

    [Fact(DisplayName = "Adapter failure preserves the commit and stale taps are rejected")]
    public async Task AdapterFailurePreservesCommitStaleTapsAreRejectedAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        LiveGameCoordinator host = Create(db);
        await host.SelectAsync(gameSession.Id);
        LiveGameDisplay display = _adapter.Current!;
        _adapter.FailUpdates = true;
        Assert.True(await host.HandleAsync(display.Reference, display.Action));
        PauseResult stale = await new RunningGameSessionUseCase(db).TrySetPausedAsync(gameSession.Id, true, gameSession.GetTiming(), cancellationToken: Token);
        Assert.False(stale.Changed);
        Assert.True(stale.Timing.IsPaused);
        _adapter.FailUpdates = false;
        await host.RefreshAsync();
        Assert.Equal(stale.Timing, _adapter.Current!.Reference.Timing);
    }

    [Fact(DisplayName = "Native entry opens only the requested running game")]
    public async Task NativeEntryOpensOnlyRequestedRunningGameAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        LiveGameCoordinator host = Create(db);
        ResumeHandler handler = new();
        LiveGameNavigation entry = new(new(db), [handler], host);
        AppShell shell = MainSectionNavigationTests.CreateShell(_navigation, db);
        await host.RestoreAsync();
        Assert.Null(_adapter.Current);
        Assert.False(await entry.OpenAsync(shell, Guid.NewGuid()));
        Assert.True(await entry.OpenAsync(shell, gameSession.Id));
        Assert.Equal(gameSession.Id, handler.Opened);
        Assert.Equal(gameSession.Id, _adapter.Current!.Reference.SessionId);
        await new RunningGameSessionUseCase(db).BeginScoringAsync(gameSession.Id, DateTimeOffset.UtcNow, Token);
        await host.EndedAsync(gameSession.Id);
        Assert.False(await entry.OpenAsync(shell, gameSession.Id));
        Assert.Null(_adapter.Current);
    }

    [Fact(DisplayName = "Initialization failure or an intervening pause rejects the command")]
    public async Task InitializationFailureOrInterveningPauseRejectsCommandAsync() {
        await using SliceDatabase db = await SliceDatabase.CreateAsync();
        GameSession gameSession = await db.AddSessionAsync();
        LiveGameCoordinator host = Create(db);
        await host.SelectAsync(gameSession.Id);
        LiveGameDisplay first = _adapter.Current!;
        LiveGameCoordinator failing = new(new(_store), _adapter, new(db), new(db),
            new(db, [new FailedInitializationStub()]), _navigation, [], NullLogger<LiveGameCoordinator>.Instance);
        Assert.False(await failing.HandleAsync(first.Reference, first.Action));
        _adapter.BlockNextInspection();
        Task<bool> pending = host.HandleAsync(first.Reference, first.Action);
        PauseResult app;
        try {
            await _adapter.WaitForInspectionAsync(pending);
            app = await new RunningGameSessionUseCase(db).TrySetPausedAsync(
                gameSession.Id, true, gameSession.GetTiming(), cancellationToken: Token);
        } finally {
            _adapter.Release();
        }
        Assert.True(app.Changed);
        Assert.False(await pending);
        Assert.Equal(app.Timing, _adapter.Current!.Reference.Timing);
    }

    private sealed class FailedInitializationStub : IDatabaseInitializationStep {
        public Task ExecuteAsync(BoardgameTrackerDbContext dbContext, CancellationToken cancellationToken = default)
            => throw new IOException();
    }

    private sealed class ResumeHandler : IGameSessionResumeHandler {
        public Guid? Opened { get; private set; }

        public bool CanHandle(string gameKey)
            => gameKey == ArkNovaGame.Key;

        public Task ResumeAsync(AppShell shell, OpenGameSession gameSession) {
            Opened = gameSession.GameSessionId;
            return Task.CompletedTask;
        }
    }

    internal sealed class Adapter : ILiveGameAdapter {
        private TaskCompletionSource? _inspectionStarted;
        private TaskCompletionSource? _block;
        public LiveGameDisplay? Current { get; private set; }

        public bool Available { get; set; } = true;

        public bool FailInspection { get; set; }

        public bool FailEnd { get; set; }

        public bool LoseStartReply { get; set; }

        public Func<Task>? UpdateReply { get; set; }

        public bool FailUpdates { get; set; }

        public void BlockNextInspection() {
            _inspectionStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _block = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        /// <summary>Waits for the first operation to reach the adapter before starting the competing action.</summary>
        /// <remarks>If the operation exits early, fail instead of waiting for an inspection that will never occur.</remarks>
        public async Task WaitForInspectionAsync(Task operation) {
            Task entered = _inspectionStarted!.Task;
            Task first = await Task.WhenAny(entered, operation).WaitAsync(Token);
            Assert.Same(entered, first);
        }

        public void Release() {
            _block!.SetResult();
            _block = null;
        }

        public async Task<LiveGameStatus> InspectAsync() {
            if (_block is TaskCompletionSource block) {
                _inspectionStarted!.TrySetResult();
                await block.Task.WaitAsync(Token);
            }
            if (FailInspection)
                throw new IOException();
            return new(Available, Current?.Reference.DisplayId, Current?.Reference.SessionId);
        }

        public Task StartAsync(LiveGameDisplay display) {
            Current = display;
            return LoseStartReply ? new LiveGameCallback(TimeSpan.Zero).SendAsync(_ => { }) : Task.CompletedTask;
        }

        public async Task UpdateAsync(LiveGameDisplay display) {
            if (FailUpdates)
                throw new IOException();
            if (UpdateReply != null)
                await UpdateReply();
            Current = display;
        }

        public Task EndAsync() {
            if (FailEnd)
                throw new IOException();
            Current = null;
            return Task.CompletedTask;
        }
    }
}
