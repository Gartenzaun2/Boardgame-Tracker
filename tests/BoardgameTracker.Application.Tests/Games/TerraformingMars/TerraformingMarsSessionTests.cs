using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Running;
using BoardgameTracker.App.Presentation.Controls;
using BoardgameTracker.App.Presentation.GameSessions;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Preparation;
using BoardgameTracker.App.Games.TerraformingMars.Features.GameSessions.Scoring;
using BoardgameTracker.App.Persistence.SQLite;
using Microsoft.Data.Sqlite;
using System.Text.Json;
using BoardgameTracker.App.Games.TerraformingMars;
using BoardgameTracker.App.LiveGames;
using BoardgameTracker.Application.Games.TerraformingMars.Content;
using BoardgameTracker.Application.Games.TerraformingMars.GameSessions;
using BoardgameTracker.Application.Games.TerraformingMars.History.Transfer;
using BoardgameTracker.Application.Games.TerraformingMars.Persistence;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.History;
using BoardgameTracker.Application.Games.TerraformingMars.History;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.Tests.GameSessions;
using BoardgameTracker.Application.Tests.Presentation;
using BoardgameTracker.Core.Games.TerraformingMars;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Players;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace BoardgameTracker.Application.Tests.Games.TerraformingMars;

public sealed class TerraformingMarsSessionTests {
    [Fact(DisplayName = "Preparation forwards player identity and notifies changes to the draft position")]
    public void PreparationPlayerBinding() {
        Player player = new("Anna");
        TerraformingMarsPreparationPlayerViewModel row = new(player);
        List<string?> changes = [];
        row.PropertyChanged += (_, change) => changes.Add(change.PropertyName);

        row.Position = 2;
        row.Color = PlayerColor.Blue;

        Assert.Equal(player.Id, row.PlayerId);
        Assert.Equal("Anna", player.Name);
        Assert.Equal("2", row.PositionText);
        Assert.Contains(nameof(row.PositionText), changes);
        Assert.Contains(nameof(row.ColorName), changes);
        player.Name = "Anne";
        Assert.Equal("Anne", row.Name);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly TerraformingMarsCatalog _catalog = TerraformingMarsCatalog.LoadBuiltIn();
    private readonly SettingsFake _settings = new();
    private readonly ClockFake _clock = new();

    private sealed class ClockFake : TimeProvider {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 21, 14, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
            => Now;
    }

    private sealed class SettingsFake : ITerraformingMarsSettings {
        public bool CaptureCorporations { get; set; } = true;
        public bool CaptureGenerations { get; set; } = true;
        public bool Drafting { get; set; } = true;

        public bool IsActive(TerraformingMarsPlanId planId)
            => planId.Value != "amazonis-planitia";

        public void SetActive(TerraformingMarsPlanId planId, bool active)
            => throw new NotSupportedException();
    }

    [Fact(DisplayName = "Running discard checks the clock and generation revision before deleting")]
    public async Task DiscardRunningAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid id = await StartAsync(database);
        TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
        await Assert.ThrowsAsync<InvalidOperationException>(() => running.DiscardRunningAsync(id, 1, _clock.Now, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => running.DiscardRunningAsync(id, 0, _clock.Now.AddSeconds(-1), Token));

        TerraformingMarsSessionQuery query = new(database);
        Assert.Equal(GameSessionStatus.Running, await query.GetStatusAsync(id, Token));
        await running.DiscardRunningAsync(id, 0, _clock.Now, Token);
        Assert.Null(await query.GetStatusAsync(id, Token));
    }

    [Theory(DisplayName = "Only the current scoring editor may discard at the same clock tick")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DiscardScoringAsync(bool saveDraft) {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid id = await StartAsync(database);
        TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
        await running.BeginScoringAsync(id, 0, _clock.Now, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => running.DiscardRunningAsync(id, 0, _clock.Now, Token));

        TerraformingMarsScoringViewModel CreateEditor()
            => new(new(database), new(database, _clock), running, NullLogger<TerraformingMarsScoringViewModel>.Instance);
        TerraformingMarsScoringViewModel current = CreateEditor();
        await current.LoadAsync(id, false);
        TerraformingMarsSessionQuery query = new(database);
        if (saveDraft) {
            TerraformingMarsScoringViewModel stale = CreateEditor();
            await stale.LoadAsync(id, false);
            current.Players[0].PointsText = "0";
            Assert.True(await current.SaveDraftAsync());
            Assert.False(await stale.DiscardAsync());

            TerraformingMarsGameSession saved = (await query.GetAsync(id, Token))!;
            Assert.Equal(_clock.Now, saved.GameSession.ModifiedAt);
            Assert.Equal(GameSessionStatus.Scoring, saved.GameSession.Status);
            Assert.Equal(0, saved.GameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == current.Players[0].PlayerId).Points);
        }

        Assert.True(await current.DiscardAsync());
        Assert.Null(await query.GetStatusAsync(id, Token));
    }

    private async Task<Guid> StartAsync(SliceDatabase database, string corporation = "beginner-corporation") {
        await ConfigureGameAsync(database);
        return await StartConfiguredGameAsync(database, corporation);
    }

    private async Task ConfigureGameAsync(SliceDatabase database) {
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        await new TerraformingMarsReferenceDataSeeder(_catalog).ExecuteAsync(db, Token);
        Guid gameId = await db.Games.Where(game => game.Key == TerraformingMarsGame.Key).Select(game => game.Id).SingleAsync(Token);
        await new AddGroupGameUseCase(database).AddGroupGameAsync(database.Group.Id, gameId, Token);
    }

    private async Task<Guid> StartConfiguredGameAsync(SliceDatabase database, string corporation = "beginner-corporation") {
        TerraformingMarsContent content = new(database, _catalog, new(new GameContentLanguageStoreFake()), _settings);
        StartTerraformingMarsGameSessionUseCase start = new(database, _settings, content, _catalog);
        TerraformingMarsCorporationId corporationId = new(corporation);
        return await start.StartAsync(new(TerraformingMarsGame.Key, database.Group.Id, _clock.Now,
            [new(database.First.Id, 1, PlayerColor.Green, corporationId), new(database.Second.Id, 2, PlayerColor.Black, corporationId)],
            new("hellas"), new(_clock.Now.AddMinutes(-3))), Token);
    }

    [Fact(DisplayName = "Preparation handles empty history and selects the latest completed start, breaking ties by ascending ID")]
    public async Task SelectsLastCompletedSessionAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        TerraformingMarsPreparationQuery query = new(database);
        await ConfigureGameAsync(database);
        TerraformingMarsPreparationData empty = await query.GetAsync(TerraformingMarsGame.Key, database.Group.Id, Token);
        Assert.Null(empty.LastGameSession);

        TerraformingMarsContent content = new(database, _catalog, new(new GameContentLanguageStoreFake()), _settings);
        TerraformingMarsPreparationViewModel draft = new(content, _catalog, _settings, query,
            new(database, _settings, content, _catalog), NullLogger<TerraformingMarsPreparationViewModel>.Instance);
        await draft.LoadAsync(TerraformingMarsGame.Key, database.Group.Id, Token);
        Assert.False(draft.HasLastGameSession);

        async Task CompleteAsync(Guid gameSessionId) {
            TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
            await running.BeginScoringAsync(gameSessionId, 0, _clock.Now, Token);
            TerraformingMarsScoringUseCase scoring = new(database, _clock);
            Dictionary<Guid, int> pointsByPlayerId = new() { [database.First.Id] = 8, [database.Second.Id] = 2 };
            Dictionary<Guid, int> placementsByPlayerId = new() { [database.First.Id] = 1, [database.Second.Id] = 2 };
            TerraformingMarsGameSession loaded = (await new TerraformingMarsSessionQuery(database).GetAsync(gameSessionId, Token))!;
            await scoring.CompleteAsync(new(loaded.GameSession), pointsByPlayerId, placementsByPlayerId, Token);
        }

        await CompleteAsync(await StartConfiguredGameAsync(database));
        _clock.Now = _clock.Now.AddDays(1);
        Guid second = await StartConfiguredGameAsync(database);
        await CompleteAsync(second);
        TerraformingMarsPreparationData latest = await query.GetAsync(TerraformingMarsGame.Key, database.Group.Id, Token);
        Assert.Equal(second, latest.LastGameSession?.GameSessionId);

        Guid third = await StartConfiguredGameAsync(database);
        await CompleteAsync(third);
        Guid expected = second.CompareTo(third) < 0 ? second : third;
        TerraformingMarsPreparationData tied = await query.GetAsync(TerraformingMarsGame.Key, database.Group.Id, Token);
        Assert.Equal(expected, tied.LastGameSession?.GameSessionId);

        draft = new(content, _catalog, _settings, query, new(database, _settings, content, _catalog),
            NullLogger<TerraformingMarsPreparationViewModel>.Instance);
        await draft.LoadAsync(TerraformingMarsGame.Key, database.Group.Id, Token);
        Assert.True(draft.HasLastGameSession);
        Assert.Equal(expected, draft.LastGameSessionId);
        draft.Plan = draft.Plans.Single(plan => plan.Id.Value == "hellas");
        TerraformingMarsPreparationPlayerViewModel first = draft.Players[0];
        draft.SelectCorporation(first, draft.GetAvailableCorporations(first).Single(choice => choice.Id.Value == "ecoline"));
        draft.Clock.StartOrResetCommand.Execute(null);
        draft.Clock.TogglePauseCommand.Execute(null);
        TerraformingMarsGameSessionNavigationHandler handler = new(new(database));

        await MainSectionNavigationTests.AssertHistoricalPreviewNavigationAsync(database, handler,
            TerraformingMarsGame.Key, expected, "TerraformingMarsResultPage", draft.Clock);

        await draft.LoadAsync(TerraformingMarsGame.Key, database.Group.Id, Token);
        Assert.Same(first, draft.Players[0]);
        Assert.Equal("hellas", draft.Plan?.Id.Value);
        Assert.Equal("ecoline", first.Corporation?.Id.Value);
        Assert.True(draft.Clock.Timing!.Value.IsPaused);
    }

    [Fact(DisplayName = "The catalog permits only Beginner Corporation twice and rejects duplicate starts atomically")]
    public async Task RejectsDuplicateCorporationsAsync() {
        Assert.Equal(48, _catalog.CorporationIds.Count);
        Assert.Equal(7, _catalog.PlanIds.Count);
        Assert.Equal("beginner-corporation", Assert.Single(_catalog.CorporationIds, _catalog.CanRepeat).Value);
        Assert.Equal("EcoTec", _catalog.ResolveName("Corporation", "ecotec", null, "en", "de"));
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await Assert.ThrowsAsync<InvalidDataException>(() => StartAsync(database, "ecoline"));
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        Assert.Empty(await db.GameSessions.ToArrayAsync(Token));
        Assert.Empty(await db.GroupGamePlayerDefaults.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "Disabled tracking suppresses selections and drafting despite later preference changes")]
    public async Task SnapshotsTrackingOptionsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        _settings.CaptureCorporations = false;
        _settings.CaptureGenerations = false;
        Guid gameSessionId = await StartAsync(database, "ecoline");
        _settings.CaptureCorporations = true;
        _settings.CaptureGenerations = true;
        TerraformingMarsGameSession tfmSession = (await new TerraformingMarsSessionQuery(database).GetAsync(gameSessionId, Token))!;
        Assert.False(tfmSession.Drafting);
        Assert.False(tfmSession.CaptureCorporations);
        Assert.Equal(2, tfmSession.Players.Count);
        Assert.All(tfmSession.Players, player => {
            Assert.Null(player.CorporationId);
            Assert.Same(tfmSession.GameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == player.PlayerId), player.SessionPlayer);
            Assert.Equal(player.PlayerId, player.SessionPlayer.Player.Id);
        });
        Assert.False(await new TerraformingMarsRunningGameSessionUseCase(database, _clock).AdvanceAsync(gameSessionId, 0, _clock.Now, Token));
    }

    [Fact(DisplayName = "A missing corporation row cannot shorten the shared roster")]
    public async Task RejectIncompleteParticipantsAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid id = await StartAsync(database);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        await db.Set<TerraformingMarsGameSessionPlayer>().Where(tfmSessionPlayer => tfmSessionPlayer.PlayerId == database.Second.Id).ExecuteDeleteAsync(Token);
        Assert.Equal(2, await db.GameSessionPlayers.CountAsync(Token));
        TerraformingMarsSessionQuery query = new(database);
        await Assert.ThrowsAsync<InvalidOperationException>(() => query.GetAsync(id, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => query.GetRunningAsync(id, Token));
    }

    [Fact(DisplayName = "App and widget share a durable lock, correction revision and one final boundary")]
    public async Task RejectsStaleActionsAfterCorrectionAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid gameSessionId = await StartAsync(database);
        DateTimeOffset start = _clock.Now;
        LiveGameTests.Adapter adapter = new();
        TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
        LiveGameCoordinator host = new(new(new TestPreferences()), adapter, new(database), new(database),
            new(database, []), new MainSectionNavigationTests.SettingsStore(),
            [new TerraformingMarsLiveGameExtension(new(database), running)], NullLogger<LiveGameCoordinator>.Instance);
        await host.SelectAsync(gameSessionId);
        LiveGameReference initial = adapter.Current!.Reference;
        Assert.Equal(0, initial.Revision);
        Assert.False(await host.HandleAsync(initial with { Revision = null }, LiveGameAction.Module));
        Assert.False(await host.HandleAsync(initial with { DisplayId = Guid.NewGuid() }, LiveGameAction.Module));
        Assert.False(await host.HandleAsync(initial with { Revision = 42 }, LiveGameAction.Module));
        Assert.False(await host.HandleAsync(initial, (LiveGameAction)99));
        Assert.Equal("Start: Anna", adapter.Current.Content?.Detail);
        _clock.Now = start.AddSeconds(12);
        Assert.True(await host.HandleAsync(initial, LiveGameAction.Module));
        using JsonDocument payload = JsonDocument.Parse(LiveGamePayload.Encode(adapter.Current));
        JsonElement state = payload.RootElement;
        Assert.Equal("G2", state.GetProperty("Status").GetString());
        Assert.Equal("Ben → Anna", state.GetProperty("Detail").GetString());
        Assert.Equal("Nächste Generation", state.GetProperty("ActionTitle").GetString());
        Assert.Equal("#FF9A80", state.GetProperty("Colors").GetProperty("Status").GetString());
        Assert.Equal(start.AddSeconds(17).ToUnixTimeMilliseconds(), state.GetProperty("AvailableAt").GetInt64());
        Assert.False(await host.HandleAsync(adapter.Current.Reference, LiveGameAction.Module));
        Assert.False(await running.AdvanceAsync(gameSessionId, 0, start, Token));
        Assert.True(await running.CorrectAsync(gameSessionId, 1, _clock.Now, Token));
        running = new(database, _clock);
        _clock.Now = start.AddSeconds(16);
        Assert.False(await running.AdvanceAsync(gameSessionId, 2, start.AddSeconds(12), Token));
        _clock.Now = start.AddSeconds(17);
        Assert.False(await host.HandleAsync(initial, LiveGameAction.Module));
        Assert.True(await running.AdvanceAsync(gameSessionId, 2, start.AddSeconds(12), Token));
        DateTimeOffset pause = start.AddSeconds(18);
        await new RunningGameSessionUseCase(database).SetPausedAsync(gameSessionId, true, pause, Token);
        _clock.Now = start.AddSeconds(30);
        Assert.True(await running.AdvanceAsync(gameSessionId, 3, pause, Token));
        Assert.True(await running.CorrectAsync(gameSessionId, 4, _clock.Now, Token));
        Assert.True(await running.CorrectAsync(gameSessionId, 5, _clock.Now, Token));
        await running.BeginScoringAsync(gameSessionId, 6, _clock.Now, Token);
        await running.BeginScoringAsync(gameSessionId, 6, _clock.Now, Token);
        TerraformingMarsGameSession tfmSession = (await new TerraformingMarsSessionQuery(database).GetAsync(gameSessionId, Token))!;
        Assert.Equal(TimeSpan.FromSeconds(18), Assert.Single(tfmSession.Generations).Duration);
        Assert.Equal(TimeSpan.FromMinutes(3), tfmSession.GameSession.AdministrationDuration);
        Assert.Equal(TimeSpan.FromSeconds(12), tfmSession.GameSession.PausedDuration);
        Assert.Equal(GameSessionStatus.Scoring, tfmSession.GameSession.Status);
    }

    [Fact(DisplayName = "Reload and undo use the same deadline for countdown and command availability")]
    public async Task ProjectsPersistedDeadlineAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid gameSessionId = await StartAsync(database);
        DateTimeOffset start = _clock.Now;
        _clock.Now = start.AddSeconds(60);
        TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
        Assert.True(await running.AdvanceAsync(gameSessionId, 0, start, Token));
        Assert.True(await running.CorrectAsync(gameSessionId, 1, _clock.Now, Token));

        TerraformingMarsContent content = new(database, _catalog, new(new GameContentLanguageStoreFake()), _settings);
        TerraformingMarsRunningViewModel model = new(content, new(database), running, new(database), _clock, NullLogger<TerraformingMarsRunningViewModel>.Instance);
        await model.LoadAsync(gameSessionId, Token);
        Assert.Equal("G1", model.Generation);
        Assert.All(model.Players, player => Assert.Null(player.Actions));
        Assert.False(model.CorrectCommand.CanExecute(null));
        Assert.Equal("Nächste Generation (5)", model.AdvanceText);
        Assert.False(model.AdvanceCommand.CanExecute(null));
        _clock.Now = start.AddSeconds(61);
        model.RefreshClock();
        Assert.Equal("Nächste Generation (4)", model.AdvanceText);
        await new RunningGameSessionUseCase(database).SetPausedAsync(gameSessionId, true, _clock.Now, Token);
        _clock.Now = start.AddSeconds(65).AddTicks(-1);
        await model.LoadAsync(gameSessionId, Token);
        Assert.True(model.Timing?.IsPaused);
        Assert.Equal("Nächste Generation (1)", model.AdvanceText);
        Assert.False(model.AdvanceCommand.CanExecute(null));
        _clock.Now = start.AddSeconds(65);
        model.RefreshClock();
        Assert.Equal("Nächste Generation", model.AdvanceText);
        Assert.True(model.AdvanceCommand.CanExecute(null));
        Assert.Equal("0:01 h", model.Duration);

        TerraformingMarsGameSession? saved = await new TerraformingMarsSessionQuery(database).GetAsync(gameSessionId, Token);
        Assert.NotNull(saved);
        Assert.Equal(start.AddSeconds(61), saved.GameSession.ModifiedAt);
        Assert.Equal(2, saved.Revision);
        Assert.Equal(start.AddSeconds(65), saved.LockedUntil);
        Assert.Empty(saved.Generations);
    }

    [Fact(DisplayName = "A corrected result round trips through preview and commit with exact generation ticks")]
    public async Task RoundTripsCorrectedHistoryAsync() {
        await using SliceDatabase source = await SliceDatabase.CreateAsync();
        Guid gameSessionId = await StartAsync(source);
        DateTimeOffset start = _clock.Now;
        _clock.Now = start.AddTicks(13);
        await new TerraformingMarsRunningGameSessionUseCase(source, _clock).BeginScoringAsync(gameSessionId, 0, start, Token);
        TerraformingMarsScoringUseCase scoring = new(source, _clock);
        Dictionary<Guid, int> pointsByPlayerId = new() { [source.First.Id] = 0, [source.Second.Id] = 0 };
        Dictionary<Guid, int> placementsByPlayerId = new() { [source.First.Id] = 1, [source.Second.Id] = 1 };
        TerraformingMarsGameSession loaded = (await new TerraformingMarsSessionQuery(source).GetAsync(gameSessionId, Token))!;
        TerraformingMarsScoringSnapshot completed = await scoring.CompleteAsync(new(loaded.GameSession), pointsByPlayerId, placementsByPlayerId, Token);
        Assert.Equal(_clock.Now, completed.ModifiedAt);
        TerraformingMarsRunningGameSessionUseCase discard = new(source, _clock);
        await Assert.ThrowsAsync<InvalidOperationException>(() => discard.DiscardRunningAsync(gameSessionId, 0, _clock.Now, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => discard.DiscardScoringAsync(completed, 0, Token));
        pointsByPlayerId[source.Second.Id] = 5;
        placementsByPlayerId[source.First.Id] = 2;
        await scoring.CorrectAsync(completed, pointsByPlayerId, placementsByPlayerId, Token);

        BgtFormat format = new([new TerraformingMarsTransferSchema(_catalog)]);
        HistoryTransferQuery export = new(new(source, [new TerraformingMarsTransferPersistence()]), format);
        BgtFile file = await export.ExportAsync([gameSessionId], "test", Token);
        await using SliceDatabase target = await SliceDatabase.CreateAsync();
        await using BoardgameTrackerDbContext db = target.CreateDbContext();
        await new TerraformingMarsReferenceDataSeeder(_catalog).ExecuteAsync(db, Token);
        HistoryTransferPersistence store = new(target, [new TerraformingMarsTransferPersistence()]);
        using MemoryStream stream = new(JsonSerializer.SerializeToUtf8Bytes(file, BgtFormat.JsonOptions));
        ImportPlan plan = await new HistoryTransferQuery(store, format).AnalyzeAsync(stream, Token);
        await store.CommitAsync(plan, Token);
        TerraformingMarsGameSession restored = (await new TerraformingMarsSessionQuery(target).GetAsync(gameSessionId, Token))!;
        Assert.Equal(13, Assert.Single(restored.Generations).Duration.Ticks);
        Assert.Equal("hellas", restored.PlanId?.Value);
        TerraformingMarsContent content = new(target, _catalog, new(new GameContentLanguageStoreFake()), _settings);
        CompletedGameSessionsQuery history = new(target, [new TerraformingMarsHistoryDetailsQuery(content, count => count.ToString())]);
        HistoryGameSession card = Assert.Single(await history.ListAsync(cancellationToken: Token));
        Assert.Equal("1", card.Details.PrimaryInformation);
        Assert.Equal("Hellas", card.Details.SecondaryInformation);
        Assert.Equal("1. Ben (5) · 2. Anna (0)", CompactResultText.History(card));
        Assert.Equal(5, restored.GameSession.Players.Single(sessionPlayer => sessionPlayer.Placement == 1).Points);
        Assert.Equal(0, restored.GameSession.Players.Single(sessionPlayer => sessionPlayer.Placement == 2).Points);
    }

    [Fact(DisplayName = "Repeated initialization keeps the game identity, built-in materials and archived user plans")]
    public async Task ReinitializeMaterialCatalogAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        DatabaseInitializer initializer = new(database, [new TerraformingMarsReferenceDataSeeder(_catalog)]);
        await initializer.InitializeAsync(Token);
        Guid gameId;
        Guid planId = Guid.NewGuid();
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            gameId = await db.Games.Where(game => game.Key == TerraformingMarsGame.Key).Select(game => game.Id).SingleAsync(Token);
            db.Add(TerraformingMarsPlan.CreateUserDefined("Custom plan", archived: true, id: planId));
            await db.SaveChangesAsync(Token);
        }

        await initializer.InitializeAsync(Token);

        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(gameId, (await verify.Games.SingleAsync(game => game.Key == TerraformingMarsGame.Key, Token)).Id);
        TerraformingMarsPlan[] plans = await verify.Set<TerraformingMarsPlan>().ToArrayAsync(Token);
        TerraformingMarsPlan plan = Assert.Single(plans, item => item.Id.Value == planId.ToString());
        Assert.Equal("Custom plan", plan.UserName);
        Assert.True(plan.IsArchived);
        Assert.True(_catalog.PlanIds.SetEquals(plans.Where(item => item.UserName == null).Select(item => item.Id)));
        Assert.True(_catalog.CorporationIds.SetEquals(await verify.Set<TerraformingMarsCorporation>().Select(item => item.Id).ToArrayAsync(Token)));
    }

    [Fact(DisplayName = "Start rechecks activation and archival and tracks existing user selections with the same GUID")]
    public async Task RecheckMaterialAvailabilityAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await ConfigureGameAsync(database);
        Guid id = Guid.NewGuid();
        TerraformingMarsPlan plan = TerraformingMarsPlan.CreateUserDefined("Plan", id: id);
        TerraformingMarsCorporation corporation = TerraformingMarsCorporation.CreateUserDefined("Company", id: id);
        await using (BoardgameTrackerDbContext db = database.CreateDbContext()) {
            db.AddRange(plan, corporation);
            await db.SaveChangesAsync(Token);
        }

        TerraformingMarsContent content = new(database, _catalog, new(new GameContentLanguageStoreFake()), _settings);
        StartTerraformingMarsGameSessionUseCase start = new(database, _settings, content, _catalog);
        StartTerraformingMarsGameSessionCommand command = new(TerraformingMarsGame.Key, database.Group.Id, _clock.Now,
            [new(database.First.Id, 1, PlayerColor.Green, corporation.Id), new(database.Second.Id, 2, PlayerColor.Black, new TerraformingMarsCorporationId("ecoline"))],
            plan.Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => start.StartAsync(command with { PlanId = new("amazonis-planitia") }, Token));
        await content.SaveCorporationAsync(corporation.Id, "Archived", true, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => start.StartAsync(command, Token));
        await content.SaveCorporationAsync(corporation.Id, "Restored", false, Token);
        await content.SavePlanAsync(plan.Id, "Updated", false, Token);

        Guid sessionId = await start.StartAsync(command, Token);
        TerraformingMarsGameSession? saved = await new TerraformingMarsSessionQuery(database).GetAsync(sessionId, Token);
        Assert.NotNull(saved);
        Assert.Equal(plan.Id, saved.PlanId);
        Assert.Equal("Updated", saved.Plan?.UserName);
        TerraformingMarsGameSessionPlayer? tfmSessionPlayer = saved.Players.Single(tfmSessionPlayer => tfmSessionPlayer.PlayerId == database.First.Id);
        Assert.NotNull(tfmSessionPlayer);
        Assert.Equal(corporation.Id, tfmSessionPlayer.CorporationId);
        Assert.Equal("Restored", tfmSessionPlayer.Corporation?.UserName);

        await using BoardgameTrackerDbContext verify = database.CreateDbContext();
        Assert.Equal(8, await verify.Set<TerraformingMarsPlan>().CountAsync(Token));
        Assert.Equal(49, await verify.Set<TerraformingMarsCorporation>().CountAsync(Token));
        SqliteException planFailure = await Assert.ThrowsAsync<SqliteException>(() => verify.Set<TerraformingMarsPlan>()
            .Where(item => item.Id == plan.Id).ExecuteDeleteAsync(Token));
        SqliteException corporationFailure = await Assert.ThrowsAsync<SqliteException>(() => verify.Set<TerraformingMarsCorporation>()
            .Where(item => item.Id == corporation.Id).ExecuteDeleteAsync(Token));
        Assert.Equal(19, planFailure.SqliteErrorCode);
        Assert.Equal(19, corporationFailure.SqliteErrorCode);
        await verify.GameSessions.Where(gameSession => gameSession.Id == sessionId).ExecuteDeleteAsync(Token);
        Assert.Empty(await verify.Set<TerraformingMarsGameSessionPlayer>().ToArrayAsync(Token));
        Assert.Empty(await verify.Set<TerraformingMarsGameSession>().ToArrayAsync(Token));
        Assert.True(await verify.Set<TerraformingMarsPlan>().AnyAsync(item => item.Id == plan.Id, Token));
        Assert.True(await verify.Set<TerraformingMarsCorporation>().AnyAsync(item => item.Id == corporation.Id, Token));
    }

    [Fact(DisplayName = "Preparation filters assigned corporations and retains selections and paused time across settings")]
    public async Task RefreshesDraftWithoutRestartingAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        await ConfigureGameAsync(database);
        TerraformingMarsContent content = new(database, _catalog, new(new GameContentLanguageStoreFake()), _settings);
        TerraformingMarsPreparationViewModel draft = new(content, _catalog, _settings, new(database),
            new(database, _settings, content, _catalog), NullLogger<TerraformingMarsPreparationViewModel>.Instance);
        await draft.LoadAsync(TerraformingMarsGame.Key, database.Group.Id, Token);
        Assert.Null(draft.Plan);
        Assert.Equal(6, draft.Plans.Count);
        draft.Plan = draft.Plans.Single(plan => plan.Id.Value == "hellas");
        draft.Clock.StartOrResetCommand.Execute(null);
        draft.Clock.TogglePauseCommand.Execute(null);
        PreparationTiming? timing = draft.Clock.Draft;
        Assert.True(timing!.Timing.IsPaused);
        TerraformingMarsPreparationPlayerViewModel first = draft.Players[0];
        TerraformingMarsPreparationPlayerViewModel second = draft.Players[1];
        Assert.True(first.Actions?.HasActions);
        Assert.True(first.Actions?.HasOrderActions);
        Assert.True(first.Actions?.HasPalette);
        Assert.Equal("Konzern auswählen", first.CorporationText);
        TerraformingMarsCorporationChoice[] choices = draft.GetAvailableCorporations(first);
        string[] names = choices.Select(choice => choice.Name).ToArray();
        int index = SelectionSearch.FindMatches(names, "  eCo  ").First();
        Assert.Equal("ecoline", choices[index].Id.Value);

        draft.SelectCorporation(first, choices[index]);
        draft.SelectCorporation(first, null);
        Assert.Equal("Ecoline", first.CorporationText);
        Assert.DoesNotContain(draft.GetAvailableCorporations(second), item => item.Id.Value == "ecoline");
        draft.SelectCorporation(second, choices[index]);
        Assert.Null(second.Corporation);
        Assert.False(draft.CanStart);

        TerraformingMarsCorporationChoice beginner = choices.Single(choice => choice.Id.Value == "beginner-corporation");
        draft.SelectCorporation(first, beginner);
        draft.SelectCorporation(second, beginner);
        Assert.True(draft.CanStart);
        Assert.Equal("Beginner Corporation", second.CorporationText);
        draft.SelectCorporation(first, choices[index]);

        _settings.CaptureCorporations = false;
        await draft.LoadAsync(TerraformingMarsGame.Key, database.Group.Id, Token);
        Assert.True(draft.CanStart);
        _settings.CaptureCorporations = true;
        await draft.LoadAsync(TerraformingMarsGame.Key, database.Group.Id, Token);
        Assert.Equal("ecoline", draft.Players[0].Corporation!.Id.Value);
        Assert.Same(timing, draft.Clock.Draft);
        draft.SelectCorporation(second, draft.GetAvailableCorporations(second).Single(choice => choice.Id.Value == "ecotec"));
        Assert.Equal("EcoTec", second.CorporationText);
        Guid? gameSessionId = await draft.StartAsync(Token);
        Assert.NotNull(gameSessionId);
        Assert.Equal(gameSessionId, await draft.StartAsync(Token));
        Assert.Single(await db.GameSessions.ToArrayAsync(Token));
    }

    [Fact(DisplayName = "A failed final segment insert rolls back scoring and pause completion")]
    public async Task RollsBackScoringTransitionAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid gameSessionId = await StartAsync(database);
        DateTimeOffset pause = _clock.Now.AddMinutes(1);
        await new RunningGameSessionUseCase(database).SetPausedAsync(gameSessionId, true, pause, Token);
        _clock.Now = pause.AddMinutes(2);
        await using BoardgameTrackerDbContext db = database.CreateDbContext();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER RejectSegment BEFORE INSERT ON TerraformingMarsGenerations
            BEGIN SELECT RAISE(ABORT, 'test'); END;
            """, Token);
        TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
        await Assert.ThrowsAsync<DbUpdateException>(() => running.BeginScoringAsync(gameSessionId, 0, pause, Token));
        TerraformingMarsGameSession restored = (await new TerraformingMarsSessionQuery(database).GetAsync(gameSessionId, Token))!;
        Assert.Empty(restored.Generations);
        Assert.Equal(pause, restored.GameSession.PausedAt);
        Assert.Equal(GameSessionStatus.Running, restored.GameSession.Status);
        Assert.Null(restored.GameSession.EndedAt);
    }

    [Fact(DisplayName = "Mars rejects stale timestamps even when the draft points match again")]
    public async Task RejectsEarlierDraftAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid id = await StartAsync(database);
        TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
        await running.BeginScoringAsync(id, 0, _clock.Now, Token);
        TerraformingMarsSessionQuery query = new(database);
        TerraformingMarsScoringSnapshot original = new((await query.GetAsync(id, Token))!.GameSession);
        TerraformingMarsScoringUseCase scoring = new(database, _clock);
        Dictionary<Guid, int?> draft = new() { [database.First.Id] = 0, [database.Second.Id] = null };
        _clock.Now = _clock.Now.AddMinutes(1);
        TerraformingMarsScoringSnapshot saved = await scoring.SaveDraftAsync(original, draft, Token);
        draft[database.First.Id] = null;
        await scoring.SaveDraftAsync(saved, draft, Token);

        draft[database.Second.Id] = 1;
        await Assert.ThrowsAsync<InvalidOperationException>(() => scoring.SaveDraftAsync(original, draft, Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => running.DiscardScoringAsync(original, 0, Token));
        GameSession current = (await query.GetAsync(id, Token))!.GameSession;
        Assert.Equal(_clock.Now, current.ModifiedAt);
        Assert.All(current.Players, player => Assert.Null(player.Points));
    }

    [Fact(DisplayName = "Incomplete drafts resume, ties are resolved once and unchanged decisions survive correction")]
    public async Task ResumesScoringAndPreservesTiesAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid gameSessionId = await StartAsync(database);
        TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
        await running.BeginScoringAsync(gameSessionId, 0, _clock.Now, Token);
        TerraformingMarsScoringViewModel CreateModel()
            => new(new(database), new(database, _clock), running, NullLogger<TerraformingMarsScoringViewModel>.Instance);
        TerraformingMarsScoringViewModel scoring = CreateModel();
        await scoring.LoadAsync(gameSessionId, false);
        TerraformingMarsScoringViewModel stale = CreateModel();
        await stale.LoadAsync(gameSessionId, false);
        scoring.Players[0].PointsText = "0";
        Assert.False(scoring.CanSubmit);
        Assert.False(await scoring.SubmitAsync());
        Assert.True(await scoring.SaveDraftAsync());
        stale.Players[0].PointsText = "42";
        Assert.False(await stale.SaveDraftAsync());
        scoring = CreateModel();
        await scoring.LoadAsync(gameSessionId, false);
        Assert.Equal("0", scoring.Players[0].PointsText);
        scoring.Players[1].PointsText = "0";
        Assert.False(await scoring.SubmitAsync());
        Assert.True(scoring.Resolving);
        PlacementOptionViewModel secondPlace = scoring.PlacementGroups[0].Players.Single(player => player.PlayerId == database.First.Id).PlacementOptions[1];
        secondPlace.Command.Execute(secondPlace);
        Assert.Equal(database.First.Id, Assert.Single(scoring.PlacementGroups[1].Players).PlayerId);
        Assert.True(await scoring.SubmitAsync());
        Assert.True(await scoring.SubmitAsync());

        TerraformingMarsScoringViewModel correction = CreateModel();
        await correction.LoadAsync(gameSessionId, true);
        Assert.Equal("Partie löschen", correction.SecondaryText);
        Assert.Equal(gameSessionId, correction.HistoricalSession?.Id);
        Assert.Equal("Korrektur speichern", correction.PrimaryText);
        Assert.False(await correction.DiscardAsync());
        Assert.True(await correction.SubmitAsync());
        TerraformingMarsGameSession result = (await new TerraformingMarsSessionQuery(database).GetAsync(gameSessionId, Token))!;
        Assert.Equal(2, result.GameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == database.First.Id).Placement);
        Assert.Equal(1, result.GameSession.Players.Single(sessionPlayer => sessionPlayer.PlayerId == database.Second.Id).Placement);
        Assert.Equal(TimeSpan.Zero, Assert.Single(result.Generations).Duration);

        // Only the earlier tie decision differs. The proposed correction would break the tie.
        result.GameSession.Players.Single(player => player.PlayerId == database.First.Id).Placement = 1;
        TerraformingMarsScoringSnapshot staleRanks = new(result.GameSession);
        TerraformingMarsScoringUseCase writer = new(database, _clock);
        Dictionary<Guid, int> points = new() { [database.First.Id] = 1, [database.Second.Id] = 0 };
        Dictionary<Guid, int> ranks = new() { [database.First.Id] = 1, [database.Second.Id] = 2 };
        await Assert.ThrowsAsync<InvalidOperationException>(() => writer.CorrectAsync(staleRanks, points, ranks, Token));
    }

    [Fact(DisplayName = "Deleted Mars corrections allow back navigation but no further submission")]
    public async Task DeletedCorrectionStaysLockedAsync() {
        await using SliceDatabase database = await SliceDatabase.CreateAsync();
        Guid id = await StartAsync(database);
        TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
        await running.BeginScoringAsync(id, 0, _clock.Now, Token);
        TerraformingMarsScoringViewModel scoring = new(new(database), new(database, _clock), running, NullLogger<TerraformingMarsScoringViewModel>.Instance);
        await scoring.LoadAsync(id, false);
        scoring.Players[0].PointsText = "1";
        scoring.Players[1].PointsText = "2";
        Assert.True(await scoring.SubmitAsync());
        TerraformingMarsScoringViewModel editor = new(new(database), new(database, _clock), running, NullLogger<TerraformingMarsScoringViewModel>.Instance);
        await editor.LoadAsync(id, true);
        Assert.True(editor.CanSubmit);

        editor.MarkDeleted();

        Assert.True(editor.CanInteract);
        Assert.False(editor.CanEdit);
        Assert.False(editor.CanSubmit);
        Assert.False(await editor.SubmitAsync());
    }

    private sealed class FileDatabaseFactory(string connectionString) : IDbContextFactory<BoardgameTrackerDbContext> {
        public BoardgameTrackerDbContext CreateDbContext()
            => new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>().UseSqlite(connectionString)
                .AddInterceptors(new SqliteNameCollationInterceptor()).Options);
    }

    [Fact(DisplayName = "Concurrent app and live advances on separate SQLite connections commit exactly once")]
    public async Task SerializesConcurrentAdvancesAsync() {
        await using SliceDatabase source = await SliceDatabase.CreateAsync();
        Guid gameSessionId = await StartAsync(source);
        DateTimeOffset start = _clock.Now;
        _clock.Now = start.AddMinutes(1);
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".db");
        string connectionString = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ConnectionString;
        try {
            await using (BoardgameTrackerDbContext db = source.CreateDbContext()) {
                await using SqliteConnection destination = new(connectionString);
                await destination.OpenAsync(Token);
                ((SqliteConnection)db.Database.GetDbConnection()).BackupDatabase(destination);
            }
            FileDatabaseFactory database = new(connectionString);
            TerraformingMarsRunningGameSessionUseCase running = new(database, _clock);
            TerraformingMarsLiveGameExtension live = new(new(database), running);
            LiveGameReference reference = new(gameSessionId, Guid.NewGuid(), start, new(start, null, null, TimeSpan.Zero), 0);
            TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task<bool> CompeteAsync(Func<Task<bool>> advance) {
                await release.Task;
                return await advance();
            }
            Task<bool> app = CompeteAsync(() => running.AdvanceAsync(gameSessionId, 0, start, Token));
            Task<bool> widget = CompeteAsync(() => live.HandleActionAsync(reference));
            release.SetResult();
            bool[] accepted = await Task.WhenAll(app, widget);
            Assert.Single(accepted, changed => changed);
            TerraformingMarsGameSession result = (await new TerraformingMarsSessionQuery(database).GetAsync(gameSessionId, Token))!;
            Assert.Equal(1, result.Revision);
            Assert.Equal(TimeSpan.FromMinutes(1), Assert.Single(result.Generations).Duration);
        } finally {
            File.Delete(path);
        }
    }
}
