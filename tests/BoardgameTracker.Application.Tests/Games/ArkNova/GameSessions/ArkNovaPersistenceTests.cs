using BoardgameTracker.Application.Groups;
using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using System.Data.Common;
using System.Text.Json;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Application.Games.ArkNova.History.Transfer;
using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Core.Players;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BoardgameTracker.Application.Tests.Games.ArkNova.GameSessions;

public sealed class ArkNovaPersistenceTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed class ClockFake(DateTimeOffset now) : TimeProvider {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Theory(DisplayName = "The open game timestamp changes only for persisted scoring changes")]
    [InlineData("score")]
    [InlineData("photo")]
    [InlineData("assign")]
    [InlineData("remove")]
    public async Task IncrementalScoringTimestampAsync(string action) {
        await using Fixture fixture = await Fixture.CreateAsync();
        Guid gameSessionId = fixture.Session.Id;
        DateTimeOffset changedAt = fixture.Session.ModifiedAt.AddMinutes(5);
        ClockFake clock = new(changedAt);
        ArkNovaScoringUseCase scoring = new(fixture, timeProvider: clock);
        GameSessionsQuery query = new(fixture);

        Task SaveAsync() => action switch {
            "assign" => scoring.AssignSpecialCardAsync(gameSessionId, fixture.A.Id, ArkNovaSpecialCardDefaults.SunBear, Token),
            "remove" => scoring.RemoveSpecialCardAsync(gameSessionId, fixture.A.Id, ArkNovaSpecialCardDefaults.AfricanElephant, Token),
            _ => WriteAsync(fixture, scoring, action)
        };

        await SaveAsync();
        Assert.Equal(changedAt, (await query.GetOpenAsync(gameSessionId, Token))!.ModifiedAt);

        clock.Now = changedAt.AddMinutes(1);
        await SaveAsync();
        Assert.Equal(changedAt, (await query.GetOpenAsync(gameSessionId, Token))!.ModifiedAt);

        string before = await fixture.SnapshotAsync();
        clock.Now = changedAt.AddMinutes(-1);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            scoring.SavePlayerScoreAsync(gameSessionId, fixture.B.Id, 80, 7, 6, Token));
        Assert.Equal(before, await fixture.SnapshotAsync());
    }

    [Fact(DisplayName = "Saving a score makes that game session the latest open game for its group")]
    public async Task LatestOpenGameAfterScoreAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        GameSession gameSession = fixture.Session;
        DateTimeOffset later = gameSession.ModifiedAt.AddMinutes(1);
        GameSession other = new(gameSession.GameId, gameSession.GroupId, later, [fixture.A.Id, fixture.B.Id]);
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext()) {
            Group group = await db.Groups.Include(group => group.Players).SingleAsync(Token);
            db.GroupGames.Add(GroupGame.Create(group, await db.Games.SingleAsync(Token)));
            db.GameSessions.Add(other);
            await db.SaveChangesAsync(Token);
        }
        GroupsQuery groups = new(fixture);
        OpenGameSession? before = await groups.FindLatestOpenGameSessionForAssignedGroupAsync(ArkNovaGame.Key, gameSession.GroupId, Token);
        Assert.Equal(other.Id, before?.GameSessionId);

        ArkNovaScoringUseCase scoring = new(fixture, timeProvider: new ClockFake(later.AddMinutes(1)));
        await scoring.SavePlayerScoreAsync(gameSession.Id, fixture.A.Id, 91, 7, 5, Token);

        OpenGameSession? after = await groups.FindLatestOpenGameSessionForAssignedGroupAsync(ArkNovaGame.Key, gameSession.GroupId, Token);
        Assert.Equal(gameSession.Id, after?.GameSessionId);
    }

    [Fact(DisplayName = "Historical score corrections use the supplied clock and preserve play time")]
    public async Task CorrectionClockAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(completed: true);
        ClockFake clock = new(fixture.Session.ModifiedAt.AddMinutes(-1));
        ArkNovaHistoryCorrectionUseCase correction = new(fixture, clock);
        ArkNovaSessionQuery query = new(fixture, TestGameContent.Create());
        ArkNovaHistoryCorrectionDraft draft = new((await query.GetResultAsync(fixture.Session.Id, Token))!);
        draft.SetScore(fixture.A.Id, 91, 7, 8);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => correction.SaveCorrectionAsync(draft, fixture.Placements, Token));

        clock.Now = fixture.Session.ModifiedAt.AddMinutes(2);
        await correction.SaveCorrectionAsync(draft, fixture.Placements, Token);
        GameSession saved = (await query.GetResultAsync(fixture.Session.Id, Token))!.GameSession;
        Assert.Equal(clock.Now, saved.ModifiedAt);
        Assert.Equal(fixture.Session.GetTiming(), saved.GetTiming());
    }

    [Fact(DisplayName = "Confirming an unchanged historical result preserves the original timestamp and cards")]
    public async Task UnchangedCorrectionAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(completed: true);
        string before = await fixture.SnapshotAsync();
        ArkNovaSessionQuery query = new(fixture, TestGameContent.Create());
        ArkNovaHistoryCorrectionDraft draft = new((await query.GetResultAsync(fixture.Session.Id, Token))!);

        await fixture.Correction(fixture).SaveCorrectionAsync(draft, fixture.Placements, Token);

        Assert.True(draft.Saved);
        Assert.Equal(before, await fixture.SnapshotAsync());
    }

    [Fact(DisplayName = "Repeated initialization preserves completed games, timing and player results")]
    public async Task ReinitializeCompletedGameAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(completed: true, pauseBeforeScoring: true);
        string before = await fixture.SnapshotAsync();

        await new DatabaseInitializer(fixture, [new ArkNovaReferenceDataSeeder()]).InitializeAsync(Token);

        Assert.Equal(before, await fixture.SnapshotAsync());
        await using BoardgameTrackerDbContext verify = fixture.CreateDbContext();
        GameSession stored = await verify.GameSessions.SingleAsync(Token);
        Assert.Equal(TimeSpan.FromMinutes(10), stored.PausedDuration);
        Assert.Equal(fixture.Session.GetTiming(), stored.GetTiming());
        Assert.Equal(fixture.Session.GroupId, (await verify.Groups.SingleAsync(Token)).Id);
        Assert.Equal(2, await verify.Players.CountAsync(Token));
    }

    [Fact(DisplayName = "History correction updates the export while preserving setup")]
    public async Task HistoryCorrectionUpdatesExportWhilePreservingSetupAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(completed: true);
        ArkNovaHistoryCorrectionUseCase correction = fixture.Correction(fixture);
        ArkNovaHistoryCorrectionDraft draft = new((await new ArkNovaSessionQuery(fixture, TestGameContent.Create()).GetResultAsync(fixture.Session.Id, Token))!);
        draft.SetScore(fixture.A.Id, 91, 7, 8);
        DateTimeOffset before = DateTimeOffset.UtcNow;
        await correction.SaveCorrectionAsync(draft, fixture.Placements, Token);
        DateTimeOffset after = DateTimeOffset.UtcNow;
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        GameSession saved = await db.GameSessions.Include(gameSession => gameSession.Players).SingleAsync(Token);
        Assert.InRange(saved.ModifiedAt, before, after);
        Assert.True(saved.ModifiedAt > fixture.Session.ModifiedAt);
        Assert.Equal(GameSessionStatus.Completed, saved.Status);
        Assert.Equal(fixture.Session.Id, saved.Id);
        Assert.Equal(fixture.Session.GameId, saved.GameId);
        Assert.Equal(fixture.Session.GroupId, saved.GroupId);
        Assert.Equal(fixture.Session.StartedAt, saved.StartedAt);
        Assert.Equal(fixture.Session.EndedAt, saved.EndedAt);
        Assert.Equal(new int?[] { 1, 2 }, saved.Players.OrderBy(sessionPlayer => sessionPlayer.Order).Select(sessionPlayer => sessionPlayer.Order));
        ArkNovaGameSessionPlayer[] anSessionPlayers = await db.ArkNovaGameSessionPlayers.OrderBy(anSessionPlayer => anSessionPlayer.SelectedZooPlanNumber).ToArrayAsync(Token);
        Assert.Equal(new[] { 1, 2 }, anSessionPlayers.Select(anSessionPlayer => anSessionPlayer.SelectedZooPlanNumber));
        Assert.Equal(91, anSessionPlayers.Single(anSessionPlayer => anSessionPlayer.PlayerId == fixture.A.Id).Attractiveness);
        Assert.Equal(new PlayerColor?[] { PlayerColor.Blue, PlayerColor.Red }, await db.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).OrderBy(color => color.Color).Select(color => color.Color).ToArrayAsync(Token));
        HistoryTransferPersistence exporter = new(fixture, [new ArkNovaTransferPersistence()]);
        BgtFile exported = await exporter.ExportAsync([saved.Id], "test", Token);
        Assert.Equal(saved.ModifiedAt, Assert.Single(exported.GameSessions).ModifiedAt);
    }

    [Fact(DisplayName = "A failed correction restores cards, scores and timestamp")]
    public async Task AFailedCorrectionRestoresCardsScoresTimestampAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(completed: true);
        string before = await fixture.SnapshotAsync();
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectCorrectionCard BEFORE INSERT ON ArkNovaGameSessionSpecialCardAssignments BEGIN SELECT RAISE(ABORT, 'test'); END;", Token);
        CommandProbe commands = new();
        ArkNovaHistoryCorrectionUseCase correction = fixture.Correction(fixture.Factory(commands));
        ArkNovaHistoryCorrectionDraft draft = new((await new ArkNovaSessionQuery(fixture, TestGameContent.Create()).GetResultAsync(fixture.Session.Id, Token))!);
        draft.SetScore(fixture.A.Id, 91, 7, 8);
        draft.SetCard(fixture.B.Id, ArkNovaSpecialCardDefaults.SunBear, true);
        await Assert.ThrowsAsync<DbUpdateException>(() => correction.SaveCorrectionAsync(draft, fixture.Placements, Token));
        Assert.Equal(1, commands.CompletedAssignmentDeletes);
        Assert.Equal(before, await fixture.SnapshotAsync());
        Assert.False(draft.Saved);
        await using (BoardgameTrackerDbContext db = fixture.CreateDbContext())
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectCorrectionCard", Token);
        await correction.SaveCorrectionAsync(draft, fixture.Placements, Token);
        Assert.True(draft.Saved);
        Assert.NotEqual(before, await fixture.SnapshotAsync());
    }

    [Theory(DisplayName = "Concurrent scoring cannot overwrite completed history")]
    [InlineData("score")]
    [InlineData("photo")]
    [InlineData("discard")]
    public async Task ConcurrentScoringCannotOverwriteCompletedHistoryAsync(string action) {
        await using Fixture fixture = await Fixture.CreateAsync();
        SaveProbe gate = new() { BlockFirstSave = true };
        Task pending = WriteAsync(fixture, fixture.Scoring(fixture.Factory(gate)), action);
        await gate.FirstSaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
        string? completed = null;
        bool blocked;
        try {
            blocked = await IsBlockedAsync(() => fixture.Scoring(fixture).CompleteAsync(fixture.Session.Id, fixture.Placements, DateTimeOffset.UtcNow, Token));
            if (!blocked)
                completed = await fixture.SnapshotAsync();
        } finally {
            gate.ReleaseFirstSave.TrySetResult();
        }
        Exception? error = await Record.ExceptionAsync(() => pending);
        if (!blocked) {
            Assert.Equal(completed, await fixture.SnapshotAsync());
            Assert.IsType<InvalidOperationException>(error);
        } else {
            Assert.Null(error);
            if (action == "discard") {
                await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Scoring(fixture).CompleteAsync(fixture.Session.Id, fixture.Placements, DateTimeOffset.UtcNow, Token));
                await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
                Assert.Empty(await db.GameSessions.ToArrayAsync(Token));
            } else {
                await fixture.Scoring(fixture).CompleteAsync(fixture.Session.Id, fixture.Placements, DateTimeOffset.UtcNow, Token);
                await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
                Assert.Equal(GameSessionStatus.Completed, (await db.GameSessions.SingleAsync(Token)).Status);
                Assert.Equal(91, (await db.ArkNovaGameSessionPlayers.SingleAsync(anSessionPlayer => anSessionPlayer.PlayerId == fixture.A.Id, Token)).Attractiveness);
            }
        }
    }

    [Fact(DisplayName = "Completion rejects placements based on outdated scores")]
    public async Task CompletionRejectsPlacementsBasedOnOutdatedScoresAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        SaveProbe gate = new() { BlockFirstSave = true };
        Task pending = fixture.Scoring(fixture.Factory(gate)).CompleteAsync(fixture.Session.Id, fixture.Placements, DateTimeOffset.UtcNow, Token);
        await gate.FirstSaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
        bool blocked;
        try {
            blocked = await IsBlockedAsync(() => fixture.Scoring(fixture).SavePlayerScoreAsync(fixture.Session.Id, fixture.B.Id, 100, 7, 6, Token));
        } finally {
            gate.ReleaseFirstSave.TrySetResult();
        }
        await pending;
        if (blocked)
            await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Scoring(fixture).SavePlayerScoreAsync(fixture.Session.Id, fixture.B.Id, 100, 7, 6, Token));
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        Assert.Equal(GameSessionStatus.Completed, (await db.GameSessions.SingleAsync(Token)).Status);
        Assert.Equal(70, (await db.ArkNovaGameSessionPlayers.SingleAsync(anSessionPlayer => anSessionPlayer.PlayerId == fixture.B.Id, Token)).Attractiveness);
        Assert.Equal(2, (await db.GameSessionPlayers.SingleAsync(sessionPlayer => sessionPlayer.PlayerId == fixture.B.Id, Token)).Placement);
    }

    [Fact(DisplayName = "Completion rechecks a provisional ranking against current scores")]
    public async Task CompletionRechecksProvisionalRankingAgainstCurrentScoresAsync() {
        await using Fixture fixture = await Fixture.CreateAsync();
        ArkNovaScoringUseCase scoring = fixture.Scoring(fixture);
        ArkNovaGameSessionCompletionPlan plan = await new ArkNovaScoringQuery(fixture).PrepareCompletionAsync(fixture.Session.Id, Token);
        await scoring.SavePlayerScoreAsync(fixture.Session.Id, fixture.B.Id, 100, 7, 6, Token);
        string before = await fixture.SnapshotAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => scoring.CompleteAsync(fixture.Session.Id, plan.DefaultPlacementsByPlayerId, DateTimeOffset.UtcNow, Token));
        Assert.Equal(before, await fixture.SnapshotAsync());
        ArkNovaGameSessionCompletionPlan current = await new ArkNovaScoringQuery(fixture).PrepareCompletionAsync(fixture.Session.Id, Token);
        await scoring.CompleteAsync(fixture.Session.Id, current.DefaultPlacementsByPlayerId, DateTimeOffset.UtcNow, Token);
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        Assert.Equal(1, (await db.GameSessionPlayers.SingleAsync(sessionPlayer => sessionPlayer.PlayerId == fixture.B.Id, Token)).Placement);
    }

    [Theory(DisplayName = "A concurrent running game action cannot delete or reopen history")]
    [InlineData("discard")]
    [InlineData("begin-scoring")]
    public async Task AConcurrentRunningGameActionCannotDeleteOrReopenHistoryAsync(string action) {
        await using Fixture fixture = await Fixture.CreateAsync(running: true);
        SaveProbe gate = new() { BlockFirstSave = true };
        RunningGameSessionUseCase running = new(fixture.Factory(gate));
        Task pending = action == "discard" ? running.DiscardAsync(fixture.Session.Id, Token)
            : running.BeginScoringAsync(fixture.Session.Id, fixture.Session.StartedAt.AddHours(1), Token);
        await gate.FirstSaveStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), Token);
        bool blocked;
        string? completed = null;
        try {
            blocked = await IsBlockedAsync(async () => {
                await new RunningGameSessionUseCase(fixture).BeginScoringAsync(fixture.Session.Id, fixture.Session.StartedAt.AddHours(1), Token);
                await fixture.Scoring(fixture).CompleteAsync(fixture.Session.Id, fixture.Placements, DateTimeOffset.UtcNow, Token);
            });
            if (!blocked)
                completed = await fixture.SnapshotAsync();
        } finally {
            gate.ReleaseFirstSave.TrySetResult();
        }
        Exception? error = await Record.ExceptionAsync(() => pending);
        if (!blocked) {
            Assert.Equal(completed, await fixture.SnapshotAsync());
            Assert.IsType<InvalidOperationException>(error);
        } else {
            Assert.Null(error);
            await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
            if (action == "discard")
                Assert.Empty(await db.GameSessions.ToArrayAsync(Token));
            else {
                await fixture.Scoring(fixture).CompleteAsync(fixture.Session.Id, fixture.Placements, DateTimeOffset.UtcNow, Token);
                Assert.Equal(GameSessionStatus.Completed, (await db.GameSessions.SingleAsync(Token)).Status);
            }
        }
    }

    [Theory(DisplayName = "Card changes recheck status after concurrent completion")]
    [InlineData("assign")]
    [InlineData("remove")]
    public async Task CardChangesRecheckStatusAfterConcurrentCompletionAsync(string action) {
        await using Fixture fixture = await Fixture.CreateAsync();
        string? completed = null;
        ContextFactory factory = fixture.Factory();
        factory.BeforeCreateAsync = async count => {
            if (count != 2)
                return;
            await fixture.Scoring(fixture).CompleteAsync(fixture.Session.Id, fixture.Placements, DateTimeOffset.UtcNow, Token);
            completed = await fixture.SnapshotAsync();
        };
        ArkNovaScoringUseCase scoring = fixture.Scoring(factory);
        Exception? error = await Record.ExceptionAsync(() => action == "assign"
            ? scoring.AssignSpecialCardAsync(fixture.Session.Id, fixture.B.Id, ArkNovaSpecialCardDefaults.SunBear, Token)
            : scoring.RemoveSpecialCardAsync(fixture.Session.Id, fixture.A.Id, ArkNovaSpecialCardDefaults.AfricanElephant, Token));
        factory.BeforeCreateAsync = null;
        if (completed != null) {
            Assert.Equal(completed, await fixture.SnapshotAsync());
            Assert.IsType<InvalidOperationException>(error);
        } else {
            Assert.Null(error);
            await fixture.Scoring(fixture).CompleteAsync(fixture.Session.Id, fixture.Placements, DateTimeOffset.UtcNow, Token);
            await Assert.ThrowsAsync<InvalidOperationException>(() => scoring.AssignSpecialCardAsync(fixture.Session.Id, fixture.B.Id, ArkNovaSpecialCardDefaults.SunBear, Token));
        }
    }

    [Theory(DisplayName = "Status updates read only required data and preserve results")]
    [InlineData("score", 2)]
    [InlineData("photo", 2)]
    [InlineData("discard", 1)]
    public async Task StatusUpdatesReadOnlyRequiredDataPreserveResultsAsync(string action, int expectedReads) {
        await using Fixture fixture = await Fixture.CreateAsync();
        CommandProbe commands = new();
        await WriteAsync(fixture, fixture.Scoring(fixture.Factory(commands)), action);
        Assert.Equal(expectedReads, commands.Selects.Count);
        Assert.DoesNotContain(commands.Selects, sql => sql.Contains("ArkNovaUserContent", StringComparison.Ordinal)
            || sql.Contains("ArkNovaSpecialCards", StringComparison.Ordinal));
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        if (action == "discard")
            Assert.Empty(await db.GameSessions.ToArrayAsync(Token));
        else
            Assert.Equal(91, (await db.ArkNovaGameSessionPlayers.SingleAsync(anSessionPlayer => anSessionPlayer.PlayerId == fixture.A.Id, Token)).Attractiveness);
    }

    [Fact(DisplayName = "Card validation query count stays constant as assignments grow")]
    public async Task CardValidationQueryCountStaysConstantAsAssignmentsGrowAsync() {
        int one = await CorrectionReadsAsync(false);
        int four = await CorrectionReadsAsync(true);
        Assert.Equal(one, four);
    }

    private static async Task<int> CorrectionReadsAsync(bool multiple) {
        await using Fixture fixture = await Fixture.CreateAsync(completed: true);
        CommandProbe commands = new();
        ArkNovaHistoryCorrectionUseCase correction = fixture.Correction(fixture.Factory(commands));
        ArkNovaHistoryCorrectionDraft draft = new((await new ArkNovaSessionQuery(fixture, TestGameContent.Create()).GetResultAsync(fixture.Session.Id, Token))!);
        if (multiple) {
            draft.SetCard(fixture.B.Id, ArkNovaSpecialCardDefaults.SunBear, true);
            draft.SetCard(fixture.A.Id, ArkNovaSpecialCardDefaults.BaldEagle, true);
            draft.SetCard(fixture.B.Id, ArkNovaSpecialCardDefaults.GoldenEagle, true);
        }
        commands.Selects.Clear();
        await correction.SaveCorrectionAsync(draft, fixture.Placements, Token);
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        Assert.Equal(multiple ? 4 : 1, await db.ArkNovaGameSessionSpecialCardAssignments.CountAsync(Token));
        return commands.Selects.Count;
    }

    private static Task WriteAsync(Fixture fixture, ArkNovaScoringUseCase scoring, string action)
        => action switch {
        "score" => scoring.SavePlayerScoreAsync(fixture.Session.Id, fixture.A.Id, 91, 7, 8, Token),
        "photo" => scoring.SaveConfirmedPhotoScoresAsync(fixture.Session.Id, [new(fixture.A.Id, 91, 7, 8)], Token),
        "discard" => scoring.DiscardAsync(fixture.Session.Id, Token),
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };

    private static async Task<bool> IsBlockedAsync(Func<Task> operation) {
        try {
            await operation();
            return false;
        } catch (SqliteException error) when (error.SqliteErrorCode is 5 or 6) {
            return true;
        }
    }

    private sealed class ContextFactory(string connectionString, params IInterceptor[] interceptors) : IDbContextFactory<BoardgameTrackerDbContext> {
        private int _created;
        public Func<int, Task>? BeforeCreateAsync { get; set; }

        public BoardgameTrackerDbContext CreateDbContext() {
            DbContextOptionsBuilder<BoardgameTrackerDbContext> options = new();
            SqliteServiceCollectionExtensions.Configure(options, connectionString);
            options.AddInterceptors(interceptors);
            return new(options.Options);
        }

        public async Task<BoardgameTrackerDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) {
            if (BeforeCreateAsync != null)
                await BeforeCreateAsync(++_created);
            return CreateDbContext();
        }
    }

    private sealed class Fixture(string connectionString) : IDbContextFactory<BoardgameTrackerDbContext>, IAsyncDisposable {
        private readonly SqliteConnection _anchor = new(connectionString);
        public Player A { get; } = new("A");
        public Player B { get; } = new("B");
        public GameSession Session { get; private set; } = null!;

        public Dictionary<Guid, int> Placements => new() { [A.Id] = 1, [B.Id] = 2 };
        public ContextFactory Factory(params IInterceptor[] interceptors)
            => new(connectionString, interceptors);

        public BoardgameTrackerDbContext CreateDbContext()
            => Factory().CreateDbContext();

        public ArkNovaScoringUseCase Scoring(IDbContextFactory<BoardgameTrackerDbContext> factory)
            => new(factory, TimeProvider.System);

        public ArkNovaHistoryCorrectionUseCase Correction(IDbContextFactory<BoardgameTrackerDbContext> factory)
            => new(factory, TimeProvider.System);

        public static async Task<Fixture> CreateAsync(bool running = false, bool completed = false, bool pauseBeforeScoring = false) {
            Fixture fixture = new(new SqliteConnectionStringBuilder { DataSource = Guid.NewGuid().ToString(), Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared, DefaultTimeout = 1 }.ConnectionString);
            await fixture._anchor.OpenAsync(Token);
            await new DatabaseInitializer(fixture, [new ArkNovaReferenceDataSeeder()]).InitializeAsync(Token);
            await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
            Guid gameId = await db.Games.Select(game => game.Id).SingleAsync(Token);
            Group group = new("Group", [fixture.A.Id, fixture.B.Id]);
            fixture.Session = new(gameId, group.Id, new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero), [fixture.A.Id, fixture.B.Id]);
            if (pauseBeforeScoring)
                fixture.Session.SetPaused(true, fixture.Session.StartedAt.AddMinutes(50));
            if (!running)
                fixture.Session.BeginScoring(fixture.Session.StartedAt.AddHours(1));
            if (completed) {
                foreach (GameSessionPlayer sessionPlayer in fixture.Session.Players)
                    sessionPlayer.Placement = fixture.Placements[sessionPlayer.PlayerId];
                fixture.Session.Complete(fixture.Session.StartedAt.AddHours(2));
            }
            ArkNovaGameSessionPlayer firstAnSessionPlayer = new(fixture.Session.Id, fixture.A.Id, 1);
            ArkNovaGameSessionPlayer secondAnSessionPlayer = new(fixture.Session.Id, fixture.B.Id, 2);
            firstAnSessionPlayer.SetScoreValues(90, 7, 5);
            secondAnSessionPlayer.SetScoreValues(70, 7, 6);
            db.AddRange(fixture.A, fixture.B, group, fixture.Session, firstAnSessionPlayer, secondAnSessionPlayer);
            fixture.Session.CaptureColors(new Dictionary<Guid, PlayerColor> { [fixture.A.Id] = PlayerColor.Blue, [fixture.B.Id] = PlayerColor.Red });
            db.ArkNovaGameSessionSpecialCardAssignments.Add(new(fixture.Session.Id, fixture.A.Id, ArkNovaSpecialCardDefaults.AfricanElephant));
            await db.SaveChangesAsync(Token);
            return fixture;
        }

        public async Task<string> SnapshotAsync() {
            await using BoardgameTrackerDbContext db = CreateDbContext();
            var sessions = await db.GameSessions.Select(gameSession => new { gameSession.Id, gameSession.GameId, gameSession.GroupId, gameSession.Status, gameSession.StartedAt, gameSession.EndedAt, gameSession.ModifiedAt }).ToArrayAsync(Token);
            var sessionPlayers = await db.GameSessionPlayers.OrderBy(sessionPlayer => sessionPlayer.PlayerId).Select(sessionPlayer => new { sessionPlayer.PlayerId, sessionPlayer.Order, sessionPlayer.Placement }).ToArrayAsync(Token);
            var scores = await db.ArkNovaGameSessionPlayers.OrderBy(anSessionPlayer => anSessionPlayer.PlayerId).Select(anSessionPlayer => new { anSessionPlayer.PlayerId, anSessionPlayer.SelectedZooPlanNumber, anSessionPlayer.Attractiveness, anSessionPlayer.Conservation, anSessionPlayer.Reputation }).ToArrayAsync(Token);
            var colors = await db.GameSessionPlayers.Where(sessionPlayer => sessionPlayer.Color != null).OrderBy(sessionPlayer => sessionPlayer.PlayerId).Select(sessionPlayer => new { sessionPlayer.PlayerId, sessionPlayer.Color }).ToArrayAsync(Token);
            var cards = await db.ArkNovaGameSessionSpecialCardAssignments.OrderBy(assignment => assignment.PlayerId).ThenBy(assignment => assignment.SpecialCardId).Select(assignment => new { assignment.PlayerId, assignment.SpecialCardId }).ToArrayAsync(Token);
            return JsonSerializer.Serialize(new { sessions, sessionPlayers, scores, colors, cards });
        }

        public ValueTask DisposeAsync()
            => _anchor.DisposeAsync();
    }

    private sealed class CommandProbe : DbCommandInterceptor {
        public List<string> Selects { get; } = [];
        public int CompletedAssignmentDeletes { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default) {
            if (command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase))
                Selects.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result,
            CancellationToken cancellationToken = default) {
            if (command.CommandText.StartsWith("DELETE", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains("ArkNovaGameSessionSpecialCardAssignments", StringComparison.Ordinal)) CompletedAssignmentDeletes++;
            return ValueTask.FromResult(result);
        }
    }
}
