using BoardgameTracker.Application.Games.ArkNova.GameSessions;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Results;
using BoardgameTracker.App.Persistence.SQLite;
using BoardgameTracker.Application.Tests.Persistence;
using BoardgameTracker.Application.History.Transfer;
using BoardgameTracker.Application.History;

using BoardgameTracker.Application.Games.ArkNova.Persistence.Seeding;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.History;
using BoardgameTracker.Application.Games.ArkNova.GameSessions.Scoring;
using BoardgameTracker.Core.Games;
using BoardgameTracker.Core.Games.ArkNova;
using BoardgameTracker.Core.Games.ArkNova.GameSessions;
using BoardgameTracker.Core.Players;
using BoardgameTracker.Core.GameSessions;
using BoardgameTracker.Core.Groups;
using BoardgameTracker.Application.Persistence;
using BoardgameTracker.Application.GameSessions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace BoardgameTracker.Application.Tests.Games.ArkNova.GameSessions.History;

public sealed class HistoryTests {
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact(DisplayName = "History orders completed games and shows current player names")]
    public async Task HistoryOrdersCompletedGamesShowsCurrentPlayerNamesAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(Token);
        GameSession newer = await fixture.AddAsync(GameSessionStatus.Completed, 2, Token);
        await fixture.AddAsync(GameSessionStatus.Running, 3, Token);
        await fixture.AddAsync(GameSessionStatus.Scoring, 4, Token);
        IReadOnlyList<HistoryGameSession> rows = await new CompletedGameSessionsQuery(fixture).ListAsync(cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, rows.Count);
        Assert.Equal(newer.Id, rows[0].GameSessionId);
        Assert.Equal(fixture.B.Id, rows[0].Players[0].PlayerId);
        Assert.Empty(await new CompletedGameSessionsQuery(fixture).ListAsync("other", cancellationToken: Token));
        Assert.Empty(await new CompletedGameSessionsQuery(fixture).ListAsync(groupId: Guid.NewGuid(), cancellationToken: Token));
        Assert.Equal(2, (await new CompletedGameSessionsQuery(fixture).ListAsync(ArkNovaGame.Key, fixture.Group.Id, Token)).Count);
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        Player player = await db.Players.AsTracking().SingleAsync(participant => participant.Id == fixture.B.Id, Token);
        player.Name = "Renamed";
        Group group = await db.Groups.AsTracking().SingleAsync(Token);
        group.Name = "Current group";
        await db.SaveChangesAsync(Token);
        rows = await new CompletedGameSessionsQuery(fixture).ListAsync(cancellationToken: Token);
        Assert.Equal("Renamed", rows[0].Players[0].Name);
        Assert.Equal("Current group", rows[0].GroupName);
    }

    [Fact(DisplayName = "Correction recalculates ties and preserves setup atomically")]
    public async Task CorrectionRecalculatesTiesPreservesSetupAtomicallyAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(Token);
        ArkNovaHistoryCorrectionUseCase useCase = new(fixture);
        ArkNovaHistoryCorrectionDraft draft = new((await new ArkNovaSessionQuery(fixture, TestGameContent.Create()).GetResultAsync(fixture.Completed.Id, Token))!);
        Assert.Equal(fixture.B.Id, draft.PlayersByPlacement().ElementAt(0).PlayerId);
        draft.SetScore(fixture.A.Id, 80, 7, 10);
        draft.SetCard(fixture.B.Id, ArkNovaSpecialCardDefaults.SunBear, true);
        draft.SetCard(fixture.A.Id, ArkNovaSpecialCardDefaults.AfricanElephant, false);
        ArkNovaHistoryCorrectionDraft before = new((await new ArkNovaSessionQuery(fixture, TestGameContent.Create()).GetResultAsync(fixture.Completed.Id, Token))!);
        Assert.Equal(70, before.Data.Players.Single(participant => participant.PlayerId == fixture.A.Id).Attractiveness);
        Assert.Contains(before.Data.SpecialCards, assignment => assignment.SpecialCardId == ArkNovaSpecialCardDefaults.AfricanElephant);
        ArkNovaGameSessionCompletionPlan plan = useCase.CreateCorrectionCompletionPlan(draft);
        Assert.True(plan.HasTies);
        await Assert.ThrowsAsync<ArgumentException>(() => useCase.SaveCorrectionAsync(draft, new Dictionary<Guid, int> { [fixture.A.Id] = 4, [fixture.B.Id] = 1 }, Token));
        await useCase.SaveCorrectionAsync(draft, new Dictionary<Guid, int> { [fixture.A.Id] = 1, [fixture.B.Id] = 2 }, Token);
        ArkNovaHistoryCorrectionDraft saved = new((await new ArkNovaSessionQuery(fixture, TestGameContent.Create()).GetResultAsync(fixture.Completed.Id, Token))!);
        Assert.Equal(fixture.A.Id, saved.PlayersByPlacement().ElementAt(0).PlayerId);
        Assert.Equal(GameSessionStatus.Completed, saved.Data.Session.Status);
        Assert.Equal(fixture.Completed.StartedAt, saved.Data.Session.GetTiming().StartedAt);
        Assert.Equal(fixture.Completed.EndedAt, saved.Data.Session.GetTiming().EndedAt);
        Assert.Equal(fixture.Completed.PausedDuration, saved.Data.Session.GetTiming().PausedDuration);
        Assert.Null(saved.Data.Session.GetTiming().PausedAt);
        Assert.Contains(saved.Data.SpecialCards, assignment => assignment.PlayerId == fixture.B.Id && assignment.SpecialCardId == ArkNovaSpecialCardDefaults.SunBear);
        Assert.DoesNotContain(saved.Data.SpecialCards, assignment => assignment.SpecialCardId == ArkNovaSpecialCardDefaults.AfricanElephant);
        Assert.Equal(PlayerColor.Blue, saved.Data.Session.Players.Single(participant => participant.PlayerId == fixture.A.Id).Color!.Value);
        Assert.Equal(1, saved.Data.Players.Single(participant => participant.PlayerId == fixture.A.Id).SelectedZooPlanNumber);
        Assert.False(useCase.CreateCorrectionCompletionPlan(saved).HasTies); // Existing resolved tie preserved.
        saved.SetScore(fixture.A.Id, 90, 7, null);
        ArkNovaGameSessionCompletionPlan noTie = useCase.CreateCorrectionCompletionPlan(saved);
        Assert.False(noTie.HasTies);
        Assert.Equal(1, noTie.DefaultPlacementsByPlayerId[fixture.A.Id]);
        await useCase.SaveCorrectionAsync(saved, noTie.DefaultPlacementsByPlayerId, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new ArkNovaScoringUseCase(fixture).SavePlayerScoreAsync(fixture.Completed.Id, fixture.A.Id, 1, 1, null, Token));
    }

    [Fact(DisplayName = "Deleting history removes dependents and protects running games")]
    public async Task DeletingHistoryRemovesDependentsProtectsRunningGamesAsync() {
        await using Fixture fixture = await Fixture.CreateAsync(Token);
        DeleteCompletedGameSessionUseCase useCase = new(fixture);
        GameSession running = await fixture.AddAsync(GameSessionStatus.Running, 3, Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => useCase.DeleteAsync(running.Id, ArkNovaGame.Key, Token));
        ArkNovaSessionQuery query = new(fixture, TestGameContent.Create());
        ArkNovaGameSessionResultData result = Assert.IsType<ArkNovaGameSessionResultData>(await query.GetResultAsync(running.Id, Token));
        Assert.Throws<InvalidOperationException>(() => new ArkNovaHistoryCorrectionDraft(result));
        await useCase.DeleteAsync(fixture.Completed.Id, ArkNovaGame.Key, Token);
        await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
        Assert.False(await db.GameSessionPlayers.AnyAsync(participant => participant.GameSessionId == fixture.Completed.Id, Token));
        Assert.False(await db.ArkNovaGameSessionPlayers.AnyAsync(participant => participant.GameSessionId == fixture.Completed.Id, Token));
        Assert.False(await db.ArkNovaGameSessionSpecialCardAssignments.AnyAsync(participant => participant.GameSessionId == fixture.Completed.Id, Token));
        Assert.Equal(2, await db.Players.CountAsync(Token));
        Assert.Equal(1, await db.Groups.CountAsync(Token));
    }

    [Theory(DisplayName = "Navigation, live play and results resolve the same session according to status")]
    [InlineData(GameSessionStatus.Running)]
    [InlineData(GameSessionStatus.Scoring)]
    [InlineData(GameSessionStatus.Completed)]
    public async Task ReadsSessionByStatusAsync(GameSessionStatus status) {
        await using Fixture fixture = await Fixture.CreateAsync(Token);
        GameSession session = await fixture.AddAsync(status, 2, Token);
        ServiceCollection services = new();
        services.AddSingleton<IDbContextFactory<BoardgameTrackerDbContext>>(fixture);
        services.AddSingleton(TestGameContent.Create());
        await using ServiceProvider provider = services.BuildServiceProvider();
        ArkNovaSessionQuery query = ActivatorUtilities.CreateInstance<ArkNovaSessionQuery>(provider);
        GameSessionsQuery shared = ActivatorUtilities.CreateInstance<GameSessionsQuery>(provider);

        Assert.Equal(status, await query.GetStatusAsync(session.Id, Token));
        Assert.Equal(status != GameSessionStatus.Completed, await shared.GetOpenAsync(session.Id, Token) != null);
        Assert.Equal(status == GameSessionStatus.Running, await shared.GetRunningAsync(session.Id, Token) != null);
        Assert.Equal(status == GameSessionStatus.Running, await query.GetRunningAsync(session.Id, Token) != null);
        ArkNovaGameSessionResultData result = Assert.IsType<ArkNovaGameSessionResultData>(await query.GetResultAsync(session.Id, Token));
        Assert.Equal(status, result.Session.Status);
        Assert.Single(result.SpecialCards);
        Assert.Equal(2, result.Players.Count);
        Assert.All(result.Players, player => Assert.Same(player.SessionPlayer,
            result.Session.Players.Single(participant => participant.PlayerId == player.PlayerId)));
        ArkNovaScoringQuery scoring = new(fixture);
        Assert.Equal(fixture.A.Id, (await scoring.FindParticipantAsync(session.Id, fixture.A.Id, Token))!.PlayerId);
    }

    private sealed class Fixture : IDbContextFactory<BoardgameTrackerDbContext>, IAsyncDisposable {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        public Player A { get; } = new("Anna"); public Player B { get; } = new("Ben");
        public Group Group { get; private set; } = null!;

        private Game game = new(ArkNovaGame.Key, ArkNovaGame.Name, ArkNovaGame.BadgeText, ArkNovaGame.MinPlayers, ArkNovaGame.MaxPlayers);
        public GameSession Completed { get; private set; } = null!;

        public BoardgameTrackerDbContext CreateDbContext()
            => new(new DbContextOptionsBuilder<BoardgameTrackerDbContext>().UseTestSqlite(connection).Options);

        public static async Task<Fixture> CreateAsync(CancellationToken cancellationToken) {
            Fixture fixture = new();
            await fixture.connection.OpenAsync(cancellationToken);
            await using BoardgameTrackerDbContext db = fixture.CreateDbContext();
            await db.Database.EnsureCreatedAsync(cancellationToken);
            db.AddRange(ArkNovaSpecialCardDefaults.Create());
            fixture.Group = new("Group", [fixture.A.Id, fixture.B.Id]);
            db.AddRange(fixture.A, fixture.B, fixture.Group, fixture.game, new ArkNovaZooPlan(1), new ArkNovaZooPlan(2), new ArkNovaZooPlan(3), new ArkNovaZooPlan(4));
            await db.SaveChangesAsync(cancellationToken);
            fixture.Completed = await fixture.AddAsync(GameSessionStatus.Completed, 1, cancellationToken);
            return fixture;
        }

        public async Task<GameSession> AddAsync(GameSessionStatus status, int day, CancellationToken cancellationToken) {
            DateTimeOffset start = new(2026, 10, day, 12, 0, 0, TimeSpan.Zero);
            GameSession session = new(game.Id, Group.Id, start, [A.Id, B.Id]);
            if (status != GameSessionStatus.Running) {
                session.SetPaused(true, start.AddMinutes(50));
                session.BeginScoring(start.AddHours(1));
            }
            if (status == GameSessionStatus.Completed) {
                session.Players.Single(participant => participant.PlayerId == A.Id).Placement = 2;
                session.Players.Single(participant => participant.PlayerId == B.Id).Placement = 1;
                session.Complete(start.AddHours(2));
            }
            await using BoardgameTrackerDbContext db = CreateDbContext();
            db.Add(session);
            ArkNovaGameSessionPlayer a = new(session.Id, A.Id, 1);
            session.Players.Single(row => row.PlayerId == A.Id).CaptureColor(PlayerColor.Blue);
            a.SetScoreValues(70, 7, null);
            ArkNovaGameSessionPlayer b = new(session.Id, B.Id, 3);
            session.Players.Single(row => row.PlayerId == B.Id).CaptureColor(PlayerColor.Red);
            b.SetScoreValues(80, 7, null);
            db.AddRange(a, b, new ArkNovaGameSessionSpecialCardAssignment(session.Id, A.Id, ArkNovaSpecialCardDefaults.AfricanElephant));
            await db.SaveChangesAsync(cancellationToken);
            return session;
        }

        public ValueTask DisposeAsync()
            => connection.DisposeAsync();
    }
}
